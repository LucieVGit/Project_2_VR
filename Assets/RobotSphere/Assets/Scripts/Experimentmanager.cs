using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// VR version of run_embodiment_task.m: same trial lists, same timings, same data columns.
///
/// HOW IT WORKS (Unity concepts)
/// - This is a MonoBehaviour: a component attached to the "UI manager" GameObject.
///   Unity calls Start() once when you press Play.
/// - The experiment runs in a *coroutine* (a function returning IEnumerator). Each "yield return"
///   pauses it and gives control back to Unity so the headset keeps rendering; it resumes later.
///     yield return new WaitForSeconds(0.75f)   ~ WaitSecs(0.75) in Psychtoolbox
///     yield return AnotherCoroutine()           ~ calling a sub-function that also waits
/// - Inputs do NOT call the coroutine. The triggers (6/9 and H/N) and the A button (instructions,
///   confidence) call small methods that only *store* the answer and its time. The coroutine,
///   which is waiting in a loop (like your KbCheck loop), sees it and continues.
/// - The triggers are read directly with the Input System (InputAction), like KbCheck reads the
///   keyboard: the participant does not need to point at the buttons, which stay as visual labels.
/// </summary>
public class Experimentmanager : MonoBehaviour
{
    // ---------------- PARAMETERS (P in MATLAB) ----------------
    [Header("Participant")]
    [Tooltip("Leave empty: participants are numbered automatically (01, 02, 03...). Type an ID to force it.")]
    public string subject = "";

    [Header("Timings in seconds (same as P.* in run_embodiment_task.m)")]
    public float fixDur = 0.750f;
    public float cueDur = 0.500f;
    public float imageDuration = 0.750f;
    public float responseTimeout = 5.0f;
    public float catchTimeout = 10.0f;
    public float confTimeout = 10.0f;
    public float isi = 0.500f;
    public float feedbackDur = 1.0f;     // WaitSecs(1) after the feedback text

    [Header("Design")]
    public int nCatch = 5;               // catch trials in the main block
    public bool trainFeedback = true;    // feedback in training only

    [Header("Response triggers (P.keyResp / P.keyCatch in MATLAB)")]
    [Tooltip("Left trigger = 6 on the response screen, Humanoid on the catch question.")]
    public InputActionProperty leftTrigger = new InputActionProperty(
        new InputAction("Left Trigger", InputActionType.Button, "<XRController>{LeftHand}/{TriggerButton}"));
    [Tooltip("Right trigger = 9 on the response screen, Non-humanoid on the catch question.")]
    public InputActionProperty rightTrigger = new InputActionProperty(
        new InputAction("Right Trigger", InputActionType.Button, "<XRController>{RightHand}/{TriggerButton}"));

    // ---------------- SCENE OBJECTS (drag them in the Inspector) ----------------
    [Header("Robots and stimulus")]
    public GameObject humanoidRobot;
    public GameObject nonHumanoidRobot;
    [Tooltip("Paper with the number. In its scene orientation the participant reads 9.")]
    public GameObject paper;

    [Header("Instruction screens")]
    public GameObject trainingInstruction;
    public GameObject mainInstruction;
    public GameObject endText;

    [Header("Trial screens")]
    public GameObject humanoidFixation;
    public GameObject nonHumanoidFixation;
    public GameObject youCue;
    public GameObject otherCue;
    public GameObject responsePanel;
    public GameObject catchPanel;
    public GameObject confidencePanel;
    public Slider confidenceSlider;
    public GameObject correctText;
    public GameObject incorrectText;
    public GameObject tooSlowText;

    // ---------------- INPUT STATE (filled by the button callbacks) ----------------
    // Which answer we are currently waiting for. Clicks arriving at another moment are ignored.
    private enum Expecting { Nothing, Instructions, Digit, Catch, Confidence }
    private Expecting expecting = Expecting.Nothing;
    private bool answered;
    private double answerTime;           // when the click happened
    private int answerDigit;             // 6 / 9
    private string answerCategory;       // "humanoid" / "nonhumanoid"
    private int answerConfidence;        // 1..9

    private Quaternion paperBaseRotation;
    private CsvLogger logger;

    // =====================================================================
    private void Start()
    {
        paperBaseRotation = paper.transform.localRotation;
        // Subscribing from code instead of the Inspector: same idea as the On Value Changed list
        // you see on the Slider, but this listener is added only while playing.
        confidenceSlider.onValueChanged.AddListener(OnSliderChanged);
        HideAll();
        StartCoroutine(RunExperiment());
    }

    private void OnDestroy()
    {
        logger?.Dispose();               // close the file when Play stops / the app quits
    }

    // OnEnable / OnDisable: Unity calls them when the component is switched on / off.
    // "performed" fires once at the moment the trigger is pressed (not while it is held),
    // so a trigger already held down when the response screen appears does not count.
    private void OnEnable()
    {
        leftTrigger.action.performed += OnLeftTrigger;
        rightTrigger.action.performed += OnRightTrigger;
        leftTrigger.action.Enable();
        rightTrigger.action.Enable();
    }

    private void OnDisable()
    {
        leftTrigger.action.performed -= OnLeftTrigger;
        rightTrigger.action.performed -= OnRightTrigger;
        leftTrigger.action.Disable();
        rightTrigger.action.Disable();
    }

    // ctx.time = when the controller reported the press (same clock as Time.realtimeSinceStartupAsDouble),
    // more precise than the time of the frame in which we see it.
    private void OnLeftTrigger(InputAction.CallbackContext ctx)
    {
        if (expecting == Expecting.Digit) RecordDigit(6, ctx.time);
        else if (expecting == Expecting.Catch) RecordCategory("humanoid", ctx.time);
    }

    private void OnRightTrigger(InputAction.CallbackContext ctx)
    {
        if (expecting == Expecting.Digit) RecordDigit(9, ctx.time);
        else if (expecting == Expecting.Catch) RecordCategory("nonhumanoid", ctx.time);
    }

    /// <summary>Main script: same order as run_embodiment_task.</summary>
    private IEnumerator RunExperiment()
    {
        List<Trial> trainTrials = TrialListBuilder.BuildTraining();
        List<Trial> mainTrials  = TrialListBuilder.BuildMain(nCatch);

        // ---- TRAINING ----
        yield return ShowInstructions(trainingInstruction);

        // The number is taken only once A is pressed, so opening the app without starting does not use one.
        if (string.IsNullOrWhiteSpace(subject))
            subject = CsvLogger.NextSubject();
        logger = new CsvLogger(subject);
        Debug.Log($"[Experiment] Participant {subject}, data file: {logger.FilePath}");

        for (int i = 0; i < trainTrials.Count; i++)
        {
            Trial tr = trainTrials[i];
            var r = new TrialResult();
            yield return RunTrial(tr, true, r);
            if (tr.isCatch)
            {
                yield return RunCatch(tr, r);
                yield return new WaitForSeconds(isi);    // Screen('Flip'); WaitSecs(P.isi)
            }
            logger.WriteTrial(subject, "training", i + 1, tr, r);
        }

        // ---- MAIN ----
        yield return ShowInstructions(mainInstruction);
        for (int i = 0; i < mainTrials.Count; i++)
        {
            Trial tr = mainTrials[i];
            var r = new TrialResult();
            yield return RunTrial(tr, false, r);
            if (tr.isCatch)
                yield return RunCatch(tr, r);
            logger.WriteTrial(subject, "main", i + 1, tr, r);
            yield return new WaitForSeconds(isi);        // inter-stimulus interval
        }

        endText.SetActive(true);
        logger.Dispose();
        Debug.Log($"[Experiment] Finished. Data saved to {logger.FilePath}");
    }

    // =====================================================================
    /// <summary>runTrial in MATLAB.</summary>
    private IEnumerator RunTrial(Trial tr, bool isTraining, TrialResult r)
    {
        r.correctDigit = tr.CorrectDigit;
        bool humanoid = tr.cat == "humanoid";

        // 1. fixation (750 ms), placed where this robot's head will appear
        GameObject fix = humanoid ? humanoidFixation : nonHumanoidFixation;
        fix.SetActive(true);
        yield return new WaitForSeconds(fixDur);
        fix.SetActive(false);

        // 2. cue "You" / "Other" (500 ms)
        GameObject cue = tr.persp == "You" ? youCue : otherCue;
        cue.SetActive(true);
        yield return new WaitForSeconds(cueDur);
        cue.SetActive(false);

        // 3. stimulus = robot + number, for a fixed duration (750 ms)
        ShowStimulus(tr);
        yield return new WaitForSeconds(imageDuration);
        HideStimulus();

        // 4. response screen, up to 5 s. RT is measured from its onset (tAnswer in MATLAB).
        responsePanel.SetActive(true);
        yield return WaitForAnswer(Expecting.Digit, responseTimeout);
        responsePanel.SetActive(false);

        if (answered)
        {
            r.resp = answerDigit;
            r.rt = answerTime - waitOnset;
            r.correct = answerDigit == r.correctDigit ? 1 : 0;
            yield return GetConfidence();
            r.confidence = lastConfidence;
        }
        else
        {
            r.timeout = true;
            r.correct = 0;
        }

        // training feedback (1 s) then blank ISI
        if (isTraining && trainFeedback)
        {
            GameObject fb = r.timeout ? tooSlowText : (r.correct == 1 ? correctText : incorrectText);
            fb.SetActive(true);
            yield return new WaitForSeconds(feedbackDur);
            fb.SetActive(false);
            yield return new WaitForSeconds(isi);
        }
    }

    /// <summary>runCatch in MATLAB: "which robot?" up to 10 s, then confidence if answered.</summary>
    private IEnumerator RunCatch(Trial tr, TrialResult r)
    {
        catchPanel.SetActive(true);
        yield return WaitForAnswer(Expecting.Catch, catchTimeout);
        catchPanel.SetActive(false);

        if (answered)
        {
            r.catchResp = answerCategory;
            r.catchRT = answerTime - waitOnset;
            r.catchCorrect = answerCategory == tr.cat ? 1 : 0;
            yield return GetConfidence();
            r.catchConfidence = lastConfidence;
        }
        else
        {
            r.catchResp = "timeout";
            r.catchCorrect = 0;
        }
    }

    /// <summary>
    /// getConfidence in MATLAB: slider 1-9, validated with A (right controller), up to 10 s.
    /// If A is not pressed in time:
    ///   - slider moved      -> the value where it was left is recorded
    ///   - slider not moved  -> NaN (someone who wanted to keep 5 had time to press A)
    /// </summary>
    private double lastConfidence;
    private bool sliderMoved;
    private IEnumerator GetConfidence()
    {
        confidenceSlider.value = 5;      // start every rating from the middle of the scale
        sliderMoved = false;             // reset AFTER setting the value: setting it from code is not a "move"
        confidencePanel.SetActive(true);
        yield return WaitForAnswer(Expecting.Confidence, confTimeout);
        confidencePanel.SetActive(false);

        if (answered)         lastConfidence = answerConfidence;
        else if (sliderMoved) lastConfidence = Mathf.RoundToInt(confidenceSlider.value);
        else                  lastConfidence = double.NaN;
    }

    /// <summary>Listens to the slider (added in Start): remembers that the participant touched it.</summary>
    private void OnSliderChanged(float value)
    {
        if (expecting == Expecting.Confidence) sliderMoved = true;
    }

    private IEnumerator ShowInstructions(GameObject screen)
    {
        screen.SetActive(true);
        yield return WaitForAnswer(Expecting.Instructions, float.PositiveInfinity);
        screen.SetActive(false);
    }

    /// <summary>
    /// The equivalent of your "while GetSecs - t0 < timeout ... KbCheck" loops.
    /// Opens the door for one kind of answer, then checks every frame until it arrives or time runs out.
    /// </summary>
    private double waitOnset;
    private IEnumerator WaitForAnswer(Expecting what, float timeout)
    {
        answered = false;
        expecting = what;
        waitOnset = Time.realtimeSinceStartupAsDouble;           // like t0 = GetSecs
        while (!answered && Time.realtimeSinceStartupAsDouble - waitOnset < timeout)
            yield return null;                                   // wait one frame
        expecting = Expecting.Nothing;
    }

    // =====================================================================
    // CALLBACKS — public so they appear in the Inspector's event lists.
    // Each one only records the answer if we are waiting for that kind of answer.

    /// <summary>Called by RightControllerConfirm (A button) on the Confidence_rating panel, with the slider value.</summary>
    public void OnConfidenceConfirmed(int value)
    {
        if (expecting != Expecting.Confidence) return;
        answerConfidence = value;
        MarkAnswered(Time.realtimeSinceStartupAsDouble);
    }

    /// <summary>Called by RightControllerConfirm (A button) on the instruction screens.</summary>
    public void OnInstructionsConfirmed()
    {
        if (expecting != Expecting.Instructions) return;
        MarkAnswered(Time.realtimeSinceStartupAsDouble);
    }

    private void RecordDigit(int digit, double time)
    {
        if (expecting != Expecting.Digit) return;
        answerDigit = digit;
        MarkAnswered(time);
    }

    private void RecordCategory(string category, double time)
    {
        if (expecting != Expecting.Catch) return;
        answerCategory = category;
        MarkAnswered(time);
    }

    private void MarkAnswered(double time)
    {
        if (time < waitOnset) return;                            // pressed before the screen opened: ignore
        answerTime = time;                                       // like "secs" from KbCheck
        answered = true;
        expecting = Expecting.Nothing;                           // only the first press counts
    }

    // =====================================================================
    // SCENE HELPERS

    /// <summary>
    /// Which digit the participant reads on the paper. The robot, opposite, reads the other one.
    /// MATLAB scores "You" as 15 - digit, so "digit" (shownDigit) must be the robot's view and
    /// the participant sees 15 - digit. See the note in the chat: check this against your images.
    /// </summary>
    private static int ParticipantSees(Trial tr) => 15 - tr.digit;

    private void ShowStimulus(Trial tr)
    {
        humanoidRobot.SetActive(tr.cat == "humanoid");
        nonHumanoidRobot.SetActive(tr.cat == "nonhumanoid");
        // Participant reads 9 in the scene orientation; turning the paper 180° on the table shows 6.
        paper.transform.localRotation = ParticipantSees(tr) == 9
            ? paperBaseRotation
            : paperBaseRotation * Quaternion.Euler(0f, 180f, 0f);
        paper.SetActive(true);
    }

    private void HideStimulus()
    {
        humanoidRobot.SetActive(false);
        nonHumanoidRobot.SetActive(false);
        paper.SetActive(false);
    }

    private void HideAll()
    {
        foreach (var go in new[] { trainingInstruction, mainInstruction, endText,
                                   humanoidFixation, nonHumanoidFixation, youCue, otherCue,
                                   responsePanel, catchPanel, confidencePanel,
                                   correctText, incorrectText, tooSlowText })
            go.SetActive(false);
        HideStimulus();
    }
}
