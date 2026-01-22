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

    private void Start()
    {
        _moduleId = _moduleIdCounter++;
        SwitchSel.OnInteract += SwitchPress;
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
                Debug.LogFormat("[Swift Eye Test #{0}] Flipped the switch at position {1}.", _moduleId, _currentIndex + 1);
                return false;
            }
        }
        return false;
    }

    private IEnumerator Sequence()
    {
        _interactable = false;
        _sequenceRunning = true;
        _targetPositions = GetTargetPositions();
        _sequence = GenerateSetSequence(_targetPositions);
        Debug.LogFormat("[Swift Eye Test #{0}] Positions where the screens form a set: {1}.", _moduleId, _targetPositions.Select(i => i + 1).Join(", "));
        yield return new WaitForSeconds(0.25f);
        _interactable = true;
        Audio.PlaySoundAtTransform("wrongreprise", transform);
        for (int i = 0; i < 24; i++)
        {
            _interactable = true;
            _currentIndex = i;
            for (int sp = 0; sp < 3; sp++)
                SpriteRenderers[sp].sprite = ShapeSprites[_sequence[i][sp]];
            StartCoroutine(PulseSpriteSize());
            yield return new WaitForSeconds(1.461f);
        }
        ResetScreens();
    }

    private IEnumerator PulseSpriteSize()
    {
        var duration = 0.3f;
        var elapsed = 0f;
        var s = 0.009f;
        var e = 0.008f;
        while (elapsed < duration)
        {
            for (int sp = 0; sp < 3; sp++)
                SpriteRenderers[sp].transform.localScale = new Vector3(
                    Easing.OutQuad(elapsed, s, e, duration),
                    Easing.OutQuad(elapsed, s, e, duration),
                    Easing.OutQuad(elapsed, s, e, duration));
            yield return null;
            elapsed += Time.deltaTime;
        }
        for (int sp = 0; sp < 3; sp++)
            SpriteRenderers[sp].transform.localScale = new Vector3(e, e, e);
    }

    private void ResetScreens()
    {
        if (_sequenceRunning)
        {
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
        _submittedIndexes.Clear();
        _interactable = true;
        _currentIndex = -1;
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
        int randNumOfSets = Rnd.Range(3, 8);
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
}
