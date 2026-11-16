using System.Collections;
using UnityEngine;

/// <summary>
/// Training before the real session: take the bow, nock an arrow, draw, aim through the sight ring,
/// shoot and hit the target. When the last step is done it starts the RoundManager session.
/// Every step's text, highlight object and hint can be edited in the Inspector.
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

        [Tooltip("Message step: how long it is shown. Aim step: how long the player must hold the aim.")]
        public float seconds = 3f;

        [Tooltip("Shoot / Hit steps: how many arrows or hits are needed")]
        public int count = 1;

        [Tooltip("Optional object switched on while this step is active (glow, arrow marker, outline...)")]
        public GameObject highlight;

        [TextArea(1, 3)] public string hint;   // shown if the player is stuck
    }

    [Header("Scene references")]
    public Hud hud;
    public RoundManager roundManager;
    public Target target;
    [Tooltip("The SightRing the player looks through")]
    public Transform sightRing;
    [Tooltip("Head camera. If empty, Camera.main is used.")]
    public Transform eye;

    [Header("Settings")]
    [Tooltip("Turn on to go straight to the game (RoundManager.autoStart must then be on)")]
    public bool skipTutorial = false;
    [Tooltip("Bow draw amount (0..1) that counts as 'fully drawn'")]
    [Range(0.1f, 1f)] public float drawThreshold = 0.7f;
    [Tooltip("Degrees of error allowed between the sight line and the bullseye")]
    public float aimTolerance = 4f;
    [Tooltip("Seconds without progress before the hint appears")]
    public float hintDelay = 12f;

    public Step[] steps = DefaultSteps();

    // state fed by events
    bool bowHeld, arrowNocked, running;
    float drawAmount;
    int shots, hits, lastScore;

    // what is on screen
    string currentText = "";
    StepType currentType;

    static Step[] DefaultSteps() => new[]
    {
        new Step { type = StepType.Message, seconds = 5f, title = "Welcome",
            instruction = "Welcome to the range!\nFirst a short training. One hand holds the bow, your other hand draws the string." },

        new Step { type = StepType.GrabBow, title = "Take the bow",
            instruction = "Grab the bow with one hand and hold it up in front of you.",
            hint = "Close your hand around the handle of the bow until it follows your hand." },

        new Step { type = StepType.NockArrow, title = "Load an arrow",
            instruction = "With your free hand, pinch your thumb and index finger together right next to the bow string. An arrow appears.",
            hint = "Bring your pinching fingers to the middle of the string, very close to the bow (about 15 cm)." },

        new Step { type = StepType.DrawBow, title = "Draw the bow",
            instruction = "Keep pinching and pull your hand straight back, away from the bow, until the string is fully drawn.",
            hint = "Pull in a straight line along the bow towards your face. Only the distance straight back counts." },

        new Step { type = StepType.AimAtTarget, seconds = 1.5f, title = "Aim",
            instruction = "Raise the bow until you can see the bullseye through the sight ring. Hold steady.",
            hint = "Bring the ring close to your eye and keep the bullseye in the middle of it." },

        new Step { type = StepType.ShootArrow, count = 1, title = "Shoot",
            instruction = "Open your fingers to release the string and shoot.",
            hint = "Release your pinch smoothly. A very short pull will not fire." },

        new Step { type = StepType.HitTarget, count = 2, title = "Hit the target",
            instruction = "Now hit the target 2 times. Any ring counts. Pinch, pull, aim and release again for each shot.",
            hint = "Keep the bullseye centred in the sight ring and release smoothly." },

        new Step { type = StepType.Message, seconds = 5f, title = "How scoring works",
            instruction = "The closer to the centre, the more points: 10 at the bullseye, 1 at the outer ring.\nThe real session has 3 rounds of 6 targets." },
    };

    // ---------------------------------------------------------------

    void Awake()
    {
        // stop RoundManager from starting by itself, the tutorial will start it
        if (!skipTutorial && roundManager != null) roundManager.autoStart = false;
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

    void Start()
    {
        if (skipTutorial) return;
        StartCoroutine(RunTutorial());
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

    // ---------- tutorial flow ----------

    IEnumerator RunTutorial()
    {
        yield return null;   // let RoundManager.Start finish first, so our messages are not overwritten

        running = true;
        target.ClearArrows();
        target.Activate();   // so arrow hits are scored during the tutorial
        hud.SetTimer(0f);
        hud.SetWind(0f);

        for (int i = 0; i < steps.Length; i++)
        {
            Step s = steps[i];
            currentType = s.type;
            if (s.highlight != null) s.highlight.SetActive(true);
            Show(i, s.title, s.instruction);

            yield return RunStep(i, s);

            if (s.highlight != null) s.highlight.SetActive(false);

            if (s.type != StepType.Message)
            {
                hud.ShowMessage(s.type == StepType.HitTarget ? $"Hit! Ring {lastScore}" : "Well done!");
                yield return new WaitForSeconds(1.2f);
            }
        }

        running = false;
        target.Lock();
        target.ClearArrows();

        hud.ShowMessage("Training complete!\nThe real session starts now.");
        yield return new WaitForSeconds(3f);
        roundManager.StartSession();
    }

    IEnumerator RunStep(int index, Step s)
    {
        switch (s.type)
        {
            case StepType.Message:
                yield return new WaitForSeconds(s.seconds);
                break;

            case StepType.GrabBow:
                yield return WaitFor(() => bowHeld, s, index);
                break;

            case StepType.NockArrow:
                yield return WaitFor(() => arrowNocked, s, index);
                break;

            case StepType.DrawBow:
                yield return WaitFor(() => drawAmount >= drawThreshold, s, index);
                break;

            case StepType.AimAtTarget:
                {
                    float held = 0f;
                    yield return WaitFor(() =>
                    {
                        if (IsAimed()) held += Time.deltaTime; else held = 0f;
                        return held >= s.seconds;
                    }, s, index);
                    break;
                }

            case StepType.ShootArrow:
                {
                    int startShots = shots;
                    yield return WaitFor(() => shots - startShots >= s.count, s, index);
                    break;
                }

            case StepType.HitTarget:
                {
                    int startHits = hits;
                    yield return WaitFor(() => hits - startHits >= s.count, s, index);
                    break;
                }
        }
    }

    IEnumerator WaitFor(System.Func<bool> done, Step s, int index)
    {
        float timer = 0f;
        bool hinted = false;

        while (!done())
        {
            timer += Time.deltaTime;
            if (!hinted && timer > hintDelay && !string.IsNullOrEmpty(s.hint))
            {
                hinted = true;
                Show(index, s.title, s.instruction + "\n<i>Hint: " + s.hint + "</i>");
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

    void Show(int index, string title, string instruction)
    {
        currentText = $"Step {index + 1}/{steps.Length}: {title}\n{instruction}";
        hud.ShowMessage(currentText);
    }

    IEnumerator FlashMiss()
    {
        hud.ShowMessage("Missed!\nLine the sight ring up with the bullseye.");
        yield return new WaitForSeconds(2f);
        if (running) hud.ShowMessage(currentText);
    }

    IEnumerator ReactivateTarget()
    {
        yield return new WaitForSeconds(1.5f);
        if (!running) yield break;
        target.ClearArrows();
        target.Activate();
    }
}