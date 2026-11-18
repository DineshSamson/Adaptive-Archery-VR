using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Training: take the bow, load an arrow, draw, aim, shoot and hit the target.
/// It is started by the MenuManager (Learn button) and shows its text on its own tutorial panel
/// (title, info and a Back button). Every step can have a narration audio clip.
/// IMPORTANT: put this script on its own object, NOT on the tutorial panel (the panel is switched on and off).
/// </summary>
public class TutorialManager : MonoBehaviour
{
    public enum StepType { Message, GrabBow, NockArrow, DrawBow, AimAtTarget, ShootArrow, HitTarget }

    [System.Serializable]
    public class Step
    {
        public string title;
        [TextArea(2, 4)] public string instruction;
        public StepType type;

        [Tooltip("Message step: minimum time it is shown. Aim step: how long the player must hold the aim.")]
        public float seconds = 3f;

        [Tooltip("Shoot / Hit steps: how many arrows or hits are needed")]
        public int count = 1;

        [Tooltip("Optional object switched on while this step is active (glow, arrow marker, outline...)")]
        public GameObject highlight;

        [TextArea(1, 3)] public string hint;   // shown if the player is stuck

        [Tooltip("Narration for this step. Leave empty for no audio.")]
        public AudioClip audioClip;
    }

    [Header("Tutorial panel (UI)")]
    public GameObject tutorialPanel;
    public TMP_Text titleText;
    public TMP_Text infoText;
    [Tooltip("Optional: shows 'Step 3/8'")]
    public TMP_Text stepCounterText;
    public Button backButton;

    [Header("Audio")]
    [Tooltip("Plays the step narration. Created automatically if empty.")]
    public AudioSource voiceSource;
    [Tooltip("Plays the 'next step' sound. Created automatically if empty.")]
    public AudioSource sfxSource;
    [Tooltip("One short sound played every time the step changes, before the step narration")]
    public AudioClip nextStepClip;
    [Range(0f, 1f)] public float nextStepVolume = 1f;

    [Header("Scene references")]
    public Target target;
    [Tooltip("The SightRing the player looks through")]
    public Transform sightRing;
    [Tooltip("Head camera. If empty, Camera.main is used.")]
    public Transform eye;

    [Header("Settings")]
    [Tooltip("Bow draw amount (0..1) that counts as 'fully drawn'")]
    [Range(0.1f, 1f)] public float drawThreshold = 0.7f;
    [Tooltip("Degrees of error allowed between the sight line and the bullseye")]
    public float aimTolerance = 4f;
    [Tooltip("Seconds without progress before the hint appears")]
    public float hintDelay = 12f;
    [Tooltip("If the training was already completed once, allow the Back button at any step")]
    public bool allowBackAnytimeWhenCompleted = false;
    [TextArea(1, 3)] public string finishedMessage = "Training complete!\nPut the bow down (release the left grip), point at Back and pull the trigger.";

    public Step[] steps = DefaultSteps(true);   // true = controllers

    /// <summary>Fired when the player reaches the last step (training counts as completed).</summary>
    public event System.Action Completed;
    /// <summary>Fired when the player presses Back and the tutorial panel closes.</summary>
    public event System.Action Exited;

    // state fed by events
    bool bowHeld, arrowNocked, running, completedBefore;
    float drawAmount;
    int shots, hits, lastScore;

    // what is on screen
    string currentInfo = "";
    StepType currentType;

    Coroutine tutorialRoutine;
    Coroutine audioRoutine;

    static Step[] DefaultSteps(bool controllers) => new[]
    {
        new Step { type = StepType.Message, seconds = 5f, title = "Welcome",
            instruction = controllers
                ? "Welcome to the range!\nFirst a short training. Your left hand holds the bow, your right hand draws the string."
                : "Welcome to the range!\nFirst a short training. One hand holds the bow, your other hand draws the string." },

        new Step { type = StepType.GrabBow, title = "Take the bow",
            instruction = controllers
                ? "Move your left controller to the bow and hold the grip button to pick it up."
                : "Grab the bow with one hand and hold it up in front of you.",
            hint = controllers
                ? "Keep the grip button pressed to hold the bow. Let go to put it back."
                : "Close your hand around the handle of the bow until it follows your hand." },

        new Step { type = StepType.NockArrow, title = "Load an arrow",
            instruction = controllers
                ? "Move your right controller into the glowing ball on the bow string, then hold the trigger or grip button to get an arrow."
                : "Pinch at the middle of the bow string with your free hand to get an arrow placed on the string.",
            hint = controllers
                ? "Put the controller inside the glowing ball (it turns green when you are close enough), then squeeze the trigger or grip."
                : "Pinch your thumb and index finger together at the middle of the bow string, close to the bow." },

        new Step { type = StepType.DrawBow, title = "Draw the bow",
            instruction = controllers
                ? "Keep the button pressed and pull your right hand straight back towards your chest."
                : "Keep pinching and pull your hand straight back towards your chest, keeping it in front of you where you can see it.",
            hint = controllers
                ? "Pull in a straight line along the bow and keep the button held down."
                : "Pull in a straight line along the bow. Do not pull beside or behind your head, because the headset cannot see your hand there." },

        new Step { type = StepType.AimAtTarget, seconds = 1.5f, title = "Aim",
            instruction = "Raise the bow until you can see the bullseye through the sight ring. Hold steady.",
            hint = "Bring the ring close to your eye and keep the bullseye in the middle of it." },

        new Step { type = StepType.ShootArrow, count = 1, title = "Shoot",
            instruction = controllers
                ? "Let go of the button to shoot."
                : "Open your fingers to release the string and shoot.",
            hint = controllers
                ? "Let go of the button smoothly. A very short pull will not fire."
                : "Release your pinch smoothly. A very short pull will not fire." },

        new Step { type = StepType.HitTarget, count = 2, title = "Hit the target",
            instruction = controllers
                ? "Now hit the target 2 times. Any ring counts. Load, pull, aim and release for each shot."
                : "Now hit the target 2 times. Any ring counts. Pinch, pull, aim and release again for each shot.",
            hint = "Keep the bullseye centred in the sight ring and release smoothly." },

        new Step { type = StepType.Message, seconds = 5f, title = "How scoring works",
            instruction = "The closer to the centre, the more points: 10 at the bullseye, 1 at the outer ring.\nThe real session has 3 rounds of 6 targets." },
    };

    // Right-click the component title to reload the step TEXTS (your audio clips and highlights are kept)
    [ContextMenu("Reload Step Texts (Controllers)")]
    void ReloadTextsControllers() { ReloadTexts(true); }

    [ContextMenu("Reload Step Texts (Hand tracking)")]
    void ReloadTextsHands() { ReloadTexts(false); }

    void ReloadTexts(bool controllers)
    {
        Step[] d = DefaultSteps(controllers);
        if (steps == null || steps.Length != d.Length) { steps = d; return; }
        for (int i = 0; i < d.Length; i++)
        {
            steps[i].title = d[i].title;
            steps[i].instruction = d[i].instruction;
            steps[i].hint = d[i].hint;
            steps[i].type = d[i].type;
            steps[i].seconds = d[i].seconds;
            steps[i].count = d[i].count;
        }
    }

    // ---------------------------------------------------------------

    void Awake()
    {
        if (voiceSource == null) voiceSource = CreateSource();
        if (sfxSource == null) sfxSource = CreateSource();

        if (tutorialPanel != null) tutorialPanel.SetActive(false);
        if (backButton != null) backButton.onClick.AddListener(OnBackClicked);

        if (tutorialPanel == null) Debug.LogError("[Tutorial] 'Tutorial Panel' is empty");
        if (titleText == null) Debug.LogError("[Tutorial] 'Title Text' is empty");
        if (infoText == null) Debug.LogError("[Tutorial] 'Info Text' is empty");
        if (backButton == null) Debug.LogError("[Tutorial] 'Back Button' is empty");
        if (target == null) Debug.LogError("[Tutorial] 'Target' is empty");
        if (sightRing == null) Debug.LogError("[Tutorial] 'Sight Ring' is empty");
    }

    AudioSource CreateSource()
    {
        var a = gameObject.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = 0f;   // 2D, so the voice does not depend on where the panel is
        return a;
    }

    void OnEnable()
    {
        GameEvents.OnBowGrabbed += HandleGrab;
        GameEvents.OnBowReleased += HandleRelease;
        GameEvents.OnArrowNocked += HandleNock;
        GameEvents.OnBowDrawn += HandleDraw;
        GameEvents.OnShotFired += HandleShot;
        GameEvents.OnHit += HandleHit;
        GameEvents.OnMiss += HandleMiss;
    }

    void OnDisable()
    {
        GameEvents.OnBowGrabbed -= HandleGrab;
        GameEvents.OnBowReleased -= HandleRelease;
        GameEvents.OnArrowNocked -= HandleNock;
        GameEvents.OnBowDrawn -= HandleDraw;
        GameEvents.OnShotFired -= HandleShot;
        GameEvents.OnHit -= HandleHit;
        GameEvents.OnMiss -= HandleMiss;
    }

    // ---------- called by the MenuManager ----------

    /// <summary>Opens the tutorial panel and starts from step 1.</summary>
    public void Begin(bool alreadyCompleted)
    {
        if (tutorialRoutine != null) StopCoroutine(tutorialRoutine);
        completedBefore = alreadyCompleted;
        if (tutorialPanel != null) tutorialPanel.SetActive(true);
        tutorialRoutine = StartCoroutine(RunTutorial());
    }

    // ---------- event handlers ----------

    void HandleGrab() { bowHeld = true; }
    void HandleRelease() { bowHeld = false; }
    void HandleNock() { arrowNocked = true; }
    void HandleDraw(float amount) { drawAmount = amount; }

    void HandleShot()
    {
        shots++;
        arrowNocked = false;
        drawAmount = 0f;
    }

    void HandleHit(int score, float reaction)
    {
        if (!running) return;
        hits++;
        lastScore = score;
        StartCoroutine(ReactivateTarget());
    }

    void HandleMiss()
    {
        if (!running) return;
        if (currentType == StepType.ShootArrow || currentType == StepType.HitTarget)
            StartCoroutine(FlashMiss());
    }

    // ---------- back button ----------

    void OnBackClicked()
    {
        if (backButton != null && !backButton.interactable) return;
        ExitTutorial();
        Exited?.Invoke();
    }

    /// <summary>True while the tutorial panel is open.</summary>
    public bool IsOpen => tutorialPanel != null && tutorialPanel.activeSelf;

    /// <summary>Closes the tutorial at once (used by the Home button).</summary>
    public void Abort()
    {
        ExitTutorial();
    }

    void ExitTutorial()
    {
        StopAllCoroutines();
        tutorialRoutine = null;
        StopStepAudio();

        foreach (var s in steps)
            if (s.highlight != null) s.highlight.SetActive(false);

        running = false;
        if (target != null)
        {
            target.Lock();
            target.ClearArrows();
        }
        if (tutorialPanel != null) tutorialPanel.SetActive(false);
    }

    void SetBackEnabled(bool value)
    {
        if (backButton != null) backButton.interactable = value;
    }

    // ---------- tutorial flow ----------

    IEnumerator RunTutorial()
    {
        running = true;
        SetBackEnabled(completedBefore && allowBackAnytimeWhenCompleted);

        target.ClearArrows();
        target.Activate();   // so arrow hits are scored during the tutorial

        for (int i = 0; i < steps.Length; i++)
        {
            Step s = steps[i];
            currentType = s.type;
            bool isLast = i == steps.Length - 1;

            if (s.highlight != null) s.highlight.SetActive(true);
            Show(i, s);
            PlayStepAudio(s);   // 'next step' sound, then this step's narration

            if (isLast)
            {
                SetBackEnabled(true);          // last step: the player can go back to the menu
                Debug.Log("[Tutorial] Last step reached, training completed");
                Completed?.Invoke();
            }

            yield return RunStep(s, i);

            if (s.highlight != null) s.highlight.SetActive(false);

            if (s.type != StepType.Message)
            {
                StopStepAudio();   // the step is done, stop its narration
                SetInfo(s.type == StepType.HitTarget ? $"Hit! Ring {lastScore}" : "Well done!");
                yield return new WaitForSeconds(1.2f);
            }
        }

        running = false;
        target.Lock();
        target.ClearArrows();
        SetInfo(finishedMessage);
    }

    IEnumerator RunStep(Step s, int index)
    {
        switch (s.type)
        {
            case StepType.Message:
                yield return new WaitForSeconds(s.seconds);
                while (audioRoutine != null) yield return null;   // let the narration finish
                break;

            case StepType.GrabBow:
                yield return WaitFor(() => bowHeld, s);
                break;

            case StepType.NockArrow:
                yield return WaitFor(() => arrowNocked, s);
                break;

            case StepType.DrawBow:
                yield return WaitFor(() => drawAmount >= drawThreshold, s);
                break;

            case StepType.AimAtTarget:
                {
                    float held = 0f;
                    yield return WaitFor(() =>
                    {
                        if (IsAimed()) held += Time.deltaTime; else held = 0f;
                        return held >= s.seconds;
                    }, s);
                    break;
                }

            case StepType.ShootArrow:
                {
                    int startShots = shots;
                    yield return WaitFor(() => shots - startShots >= s.count, s);
                    break;
                }

            case StepType.HitTarget:
                {
                    int startHits = hits;
                    yield return WaitFor(() => hits - startHits >= s.count, s);
                    break;
                }
        }
    }

    IEnumerator WaitFor(System.Func<bool> done, Step s)
    {
        float timer = 0f;
        bool hinted = false;

        while (!done())
        {
            timer += Time.deltaTime;
            if (!hinted && timer > hintDelay && !string.IsNullOrEmpty(s.hint))
            {
                hinted = true;
                SetInfo(s.instruction + "\n<i>Hint: " + s.hint + "</i>");
            }
            yield return null;
        }
    }

    bool IsAimed()
    {
        if (eye == null && Camera.main != null) eye = Camera.main.transform;
        if (eye == null || sightRing == null || target == null) return false;

        Vector3 sightLine = (sightRing.position - eye.position).normalized;
        Vector3 toTarget = (target.transform.position - eye.position).normalized;
        return Vector3.Angle(sightLine, toTarget) <= aimTolerance;
    }

    // ---------- UI ----------

    void Show(int index, Step s)
    {
        if (titleText != null) titleText.text = s.title;
        if (stepCounterText != null) stepCounterText.text = $"Step {index + 1}/{steps.Length}";
        currentInfo = s.instruction;
        SetInfo(s.instruction);
    }

    void SetInfo(string message)
    {
        if (infoText != null) infoText.text = message;
    }

    IEnumerator FlashMiss()
    {
        SetInfo("Missed!\nLine the sight ring up with the bullseye.");
        yield return new WaitForSeconds(2f);
        if (running) SetInfo(currentInfo);
    }

    IEnumerator ReactivateTarget()
    {
        yield return new WaitForSeconds(1.5f);
        if (!running) yield break;
        target.ClearArrows();
        target.Activate();
    }

    // ---------- audio ----------

    // Stops whatever is playing, plays the 'next step' sound, then this step's narration.
    // No clip assigned = no narration.
    void PlayStepAudio(Step s)
    {
        StopStepAudio();
        audioRoutine = StartCoroutine(StepAudioRoutine(s));
    }

    IEnumerator StepAudioRoutine(Step s)
    {
        if (nextStepClip != null)
        {
            sfxSource.PlayOneShot(nextStepClip, nextStepVolume * GameSettings.SfxVolume);
            yield return new WaitForSeconds(nextStepClip.length);
        }

        if (s.audioClip != null)
        {
            voiceSource.clip = s.audioClip;
            voiceSource.volume = GameSettings.SfxVolume;
            voiceSource.Play();
            while (voiceSource.isPlaying) yield return null;
        }

        audioRoutine = null;
    }

    void StopStepAudio()
    {
        if (audioRoutine != null)
        {
            StopCoroutine(audioRoutine);
            audioRoutine = null;
        }
        if (voiceSource != null) voiceSource.Stop();
        if (sfxSource != null) sfxSource.Stop();
    }
}