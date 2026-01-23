using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using Rnd = UnityEngine.Random;

public class SwiftEyeTestScript : MonoBehaviour
{
    public KMBombModule Module;
    public KMBombInfo BombInfo;
    public KMAudio Audio;

    public SpriteRenderer[] SpriteRenderers;
    public Sprite[] ShapeSprites;
    public KMSelectable SwitchSel;
    public GameObject SwitchObj;

    public GameObject TPParentObj;
    public TextMesh TPText;

    private int _moduleId;
    private static int _moduleIdCounter = 1;
    private bool _moduleSolved;

    private int[][] _sequence;
    private int[] _targetPositions;
    private int _currentIndex;

    private Coroutine _switchAnimCoroutine;
    private bool _switchFlipped;
    private bool _interactable = true;
    private bool _sequenceRunning;
    private List<int> _submittedIndexes = new List<int>();

#pragma warning disable 0649
    private bool TwitchPlaysActive;
#pragma warning restore 0649
    private bool _tpActive;
    private string _tpAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWX";
    private const int _timeToInput = 10;
    private IDictionary<string, object> tpAPI;
    private bool _readyForTpInput = false;
    private bool _isAutosolving;

    private void Start()
    {
        _moduleId = _moduleIdCounter++;
        SwitchSel.OnInteract += SwitchPress;
        Module.OnActivate += Activate;
        ResetScreens();
    }

    private bool SwitchPress()
    {
        if (_moduleSolved || !_interactable)
            return false;
        _switchFlipped = !_switchFlipped;
        if (_switchAnimCoroutine != null)
            StopCoroutine(_switchAnimCoroutine);
        SwitchSel.AddInteractionPunch(0.25f);
        Audio.PlaySoundAtTransform(_switchFlipped ? "Switch1" : "Switch2", SwitchSel.transform);
        _switchAnimCoroutine = StartCoroutine(AnimateSwitch(_switchFlipped));
        if (_interactable)
        {
            if (!_sequenceRunning)
            {
                StartCoroutine(Sequence());
                return false;
            }
            if (_sequenceRunning)
            {
                _submittedIndexes.Add(_currentIndex);
                _interactable = false;
                return false;
            }
        }
        return false;
    }

    private void Activate()
    {
        if (TwitchPlaysActive)
        {
            _tpActive = true;
            GameObject tpAPIGameObject = GameObject.Find("TwitchPlays_Info");
            if (tpAPIGameObject != null)
                tpAPI = tpAPIGameObject.GetComponent<IDictionary<string, object>>();
            else
                _tpActive = false;
            TPParentObj.SetActive(_tpActive);
            if (_tpActive)
                Debug.LogFormat("[Swift Eye Test #{0}] Twitch plays detected. Adjusting logging accordingly.", _moduleId);
        }
    }

    private IEnumerator Sequence()
    {
        _interactable = false;
        _sequenceRunning = true;
        _targetPositions = GetTargetPositions();
        _sequence = GenerateSetSequence(_targetPositions);
        if (_tpActive && !_isAutosolving)
            tpAPI["ircConnectionSendMessage"] = "The sequence on Module " + GetModuleCode() + " (Swift Eye Test) has started.";

        string targets = _tpActive ? _targetPositions.Select(i => _tpAlphabet[i]).Join(", ") : _targetPositions.Select(i => i + 1).Join(", ");

        Debug.LogFormat("[Swift Eye Test #{0}] Positions where the screens form a set: {1}.", _moduleId, targets);
        yield return new WaitForSeconds(0.25f);
        _interactable = true;
        Audio.PlaySoundAtTransform("wrongreprise", transform);
        for (int i = 0; i < 24; i++)
        {
            _interactable = true;
            _currentIndex = i;
            TPText.text = _tpAlphabet[_currentIndex].ToString();
            for (int sp = 0; sp < 3; sp++)
                SpriteRenderers[sp].sprite = ShapeSprites[_sequence[i][sp]];
            StartCoroutine(PulseSpriteSize());
            yield return new WaitForSeconds(1.461f);
        }
        if (_tpActive && !_isAutosolving)
        {
            tpAPI["ircConnectionSendMessage"] = "The sequence on Module " + GetModuleCode() + " (Swift Eye Test) has finished. You have " + _timeToInput + " seconds to input!";
            _readyForTpInput = true;
            TPText.text = "";
            for (int sp = 0; sp < 3; sp++)
                SpriteRenderers[sp].sprite = null;
            yield return new WaitForSeconds(_timeToInput);
        }
        ResetScreens();
    }

    private IEnumerator PulseSpriteSize()
    {
        var duration = 0.3f;
        var elapsed = 0f;
        var s = 0.009f;
        var e = 0.008f;
        var sT = 0.003f;
        var sE = 0.0025f;
        while (elapsed < duration)
        {
            for (int sp = 0; sp < 3; sp++)
                SpriteRenderers[sp].transform.localScale = new Vector3(
                    Easing.OutQuad(elapsed, s, e, duration),
                    Easing.OutQuad(elapsed, s, e, duration),
                    Easing.OutQuad(elapsed, s, e, duration));
            TPText.transform.localScale = new Vector3(
                    Easing.OutQuad(elapsed, sT, sE, duration),
                    Easing.OutQuad(elapsed, sT, sE, duration),
                    10000);
            yield return null;
            elapsed += Time.deltaTime;
        }
        for (int sp = 0; sp < 3; sp++)
            SpriteRenderers[sp].transform.localScale = new Vector3(e, e, e);
        TPText.transform.localScale = new Vector3(sE, sE, 10000);
    }

    private void ResetScreens()
    {
        if (_sequenceRunning)
        {
            string submission = _tpActive ? _submittedIndexes.Select(i => _tpAlphabet[i]).Join(", ") : _submittedIndexes.Select(i => i + 1).Join(", ");
            Debug.LogFormat("[Swift Eye Test #{0}] Submission: {1}.", _moduleId, submission.Length == 0 ? "None" : submission);
            if (_submittedIndexes.OrderBy(x => x).SequenceEqual(_targetPositions))
            {
                Debug.LogFormat("[Swift Eye Test #{0}] Correct submission. Module solved.", _moduleId);
                _moduleSolved = true;
                Module.HandlePass();
            }
            else
            {
                Debug.LogFormat("[Swift Eye Test #{0}] Incorrect submission. Strike.", _moduleId);
                Module.HandleStrike();
            }
        }
        _readyForTpInput = false;
        _submittedIndexes.Clear();
        _interactable = true;
        _currentIndex = -1;
        TPText.text = "";
        for (int sp = 0; sp < 3; sp++)
            SpriteRenderers[sp].sprite = null;
        _sequenceRunning = false;
    }

    private int[][] GenerateSetSequence(int[] targetPositions)
    {
        int[][] setSequence = new int[24][];
        for (int i = 0; i < 24; i++)
        {
            tryAgain:
            int[] nums = Enumerable.Range(0, 3).Select(num => Rnd.Range(0, 81)).ToArray();
            if (nums.Distinct().Count() != 3)
                goto tryAgain;
            int[] w = nums.Select(n => (n / 1) % 3).ToArray();
            int[] x = nums.Select(n => (n / 3) % 3).ToArray();
            int[] y = nums.Select(n => (n / 9) % 3).ToArray();
            int[] z = nums.Select(n => (n / 27) % 3).ToArray();
            bool isSet = new[] { w, x, y, z }.All(a => a.Distinct().Count() != 2);
            if (targetPositions.Contains(i) != isSet)
                goto tryAgain;
            setSequence[i] = nums.ToArray();
        }
        return setSequence;
    }

    private int[] GetTargetPositions()
    {
        int randNumOfSets = Rnd.Range(3, 9);
        return Enumerable.Range(0, 24).ToArray().Shuffle().Take(randNumOfSets).OrderBy(x => x).ToArray();
    }

    private IEnumerator AnimateSwitch(bool dir)
    {
        float rotStart = SwitchObj.transform.localEulerAngles.y;
        float rotEnd = dir ? -30f : 0f;
        if (rotStart - rotEnd > 180f)
            rotEnd += 360f;
        if (rotEnd - rotStart > 180f)
            rotStart += 360f;
        var duration = 0.1f;
        var elapsed = 0f;
        while (elapsed < duration)
        {
            SwitchObj.transform.localEulerAngles = new Vector3(90f, Easing.InOutQuad(elapsed, rotStart, rotEnd, duration), 0f);
            yield return null;
            elapsed += Time.deltaTime;
        }
        SwitchObj.transform.localEulerAngles = new Vector3(90f, rotEnd, 0f);
        yield break;
    }

    private string GetModuleCode()
    {
        Transform closest = null;
        float closestDistance = float.MaxValue;
        foreach (Transform children in transform.parent)
        {
            var distance = (transform.position - children.position).magnitude;
            if (children.gameObject.name == "TwitchModule(Clone)" && (closest == null || distance < closestDistance))
            {
                closest = children;
                closestDistance = distance;
            }
        }
        return closest?.Find("MultiDeckerUI").Find("IDText").GetComponent<UnityEngine.UI.Text>().text;
    }

#pragma warning disable 0414
    private readonly string TwitchHelpMessage = "!{0} start [Start playing the sequence.] | !{0} submit ABC [Submit the sets displayed at screens A, B, C.] | !{0} alphabet qwertyuiopasdfghjklzxcvb [Set the letters on the screen to appear in a specific order. Must be 24 distinct letters long.]";
#pragma warning restore 0414

    private IEnumerator ProcessTwitchCommand(string command)
    {
        command = command.Trim();
        var m = Regex.Match(command, @"^\s*start\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (m.Success)
        {
            if (_sequenceRunning || _readyForTpInput)
            {
                yield return "sendtochaterror The module is currently activated or expecting input. Command ignored.";
                yield break;
            }
            yield return null;
            yield return "solve";
            yield return "strike";
            SwitchSel.OnInteract();
            yield break;
        }

        string escapedAlphabet = Regex.Escape(_tpAlphabet);
        string pattern = @"^\s*submit\s+(?<input>[" + escapedAlphabet + @" ,;]+)\s*$";

        m = Regex.Match(command, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (m.Success)
        {
            if (!_readyForTpInput)
            {
                yield return "sendtochaterror The module is not ready for input yet. Command ignored.";
                yield break;
            }
            var list = new List<int>();
            var input = m.Groups["input"].Value;
            
            foreach (var ch in input)
            {
                if (ch == ' ' || ch == ',' || ch == ';')
                    continue;

                int ix = _tpAlphabet.IndexOf(char.ToUpperInvariant(ch));
                if (ix == -1)
                    yield break;

                list.Add(ix);
            }
            yield return null;
            yield return "solve";
            yield return "strike";
            _submittedIndexes = list.ToList();
            for (int i = 0; i < _submittedIndexes.Count; i++)
            {
                SwitchSel.AddInteractionPunch(0.25f);
                yield return new WaitForSeconds(0.1f);
            }
            yield break;
        }
        m = Regex.Match(command, @"^\s*alphabet\s+(?<alphabet>[A-Z]{24})\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (m.Success)
        {
            var alphabet = m.Groups["alphabet"].Value.ToUpperInvariant();
            var set = new HashSet<char>();

            foreach (var ch in alphabet)
                if (!set.Add(ch))
                    yield break;

            _tpAlphabet = alphabet;
            yield return null;
            yield return "sendtochat Module " + GetModuleCode() + " has accepted “" + _tpAlphabet + "” as its new alphabet.";
            yield break;
        }
    }

    private IEnumerator TwitchHandleForcedSolve()
    {
        yield return null;
        StartCoroutine(Autosolve());
    }

    private IEnumerator Autosolve()
    {
        _isAutosolving = true;
        if (!_sequenceRunning)
        {
            SwitchSel.OnInteract();
            yield return new WaitForSeconds(0.1f);
        }
        while (_sequenceRunning)
        {
            if (_targetPositions.Contains(_currentIndex) && _interactable)
            {
                SwitchSel.OnInteract();
                yield return new WaitForSeconds(0.1f);
            }
            _submittedIndexes = _targetPositions.ToList();
            yield return null;
        }
    }
}