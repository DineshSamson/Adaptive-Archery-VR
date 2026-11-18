using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum RoundType { Static, Sliding, LightHunt }

/// <summary>Which way the wind pushes the arrows, as seen by the player.</summary>
public enum WindDirection { Left, Right, Random }

/// <summary>The rules and positions of one round. Edit these in the Inspector.</summary>
[System.Serializable]
public class RoundConfig
{
    [Header("Shown in the round info pop-up")]
    public string title = "Round 1";
    public string levelName = "Easy";
    [TextArea(2, 4)] public string description = "";

    [Header("Rules")]
    [Tooltip("Static = target stands still. Sliding = moves left and right. LightHunt = the light round (its settings are in 'Light Round Settings' below the rounds).")]
    public RoundType type = RoundType.Static;
    [Tooltip("Seconds for the whole round. 0 = no time limit (the timer is hidden for this round).")]
    public float timeLimit = 60f;
    [Tooltip("How many arrows the player may use. 0 = unlimited.")]
    public int arrows = 6;
    [Tooltip("Score needed to move on to the next round")]
    public int scoreToPass = 30;

    [Header("Target position (Static and Sliding rounds)")]
    [Tooltip("An empty object that marks where the target stands")]
    public Transform referencePoint;

    [Header("Sliding round")]
    [Tooltip("How far the target travels to each side (metres)")]
    public float slideAmplitude = 1.5f;
    [Tooltip("Speed of the target (metres per second)")]
    public float slideSpeed = 1f;

    [Header("Wind")]
    [Tooltip("How hard the wind pushes the arrows sideways (metres per second squared). 0 = no wind. About 0.5 = light, 1.5 = moderate, 3 = strong.")]
    public float windStrength = 0f;
    [Tooltip("Random = left or right, chosen again every time the round starts")]
    public WindDirection windDirection = WindDirection.Random;
    [Tooltip("Optional wind sound for this round. If empty, the default wind sound is used. No sound at all if both are empty.")]
    public AudioClip windClip;
}

/// <summary>Everything that belongs only to the light round.</summary>
[System.Serializable]
public class LightRoundSettings
{
    [Header("Targets (use ONE of the two options)")]
    [Tooltip("Option A: one empty object per target position. Copies of your target are placed there.")]
    public Transform[] targetPoints;
    [Tooltip("Option B: your own targets already placed in the scene (each needs the Target script). If this list is filled, Option A is ignored.")]
    public Target[] sceneTargets;

    [Header("Light timing (a random time between min and max, in seconds)")]
    [Tooltip("How long a light stays on")]
    public float lightOnMin = 2f;
    public float lightOnMax = 4f;
    [Tooltip("The dark time between one light going off and the next one coming on")]
    public float lightOffMin = 0.5f;
    public float lightOffMax = 1.5f;

    [Header("Which target lights up")]
    [Tooltip("ON: the same target never lights up twice in a row")]
    public bool avoidSameTargetTwice = true;
    [Tooltip("Stop after this many lights. 0 = no limit (the round ends by arrows or time)")]
    public int maxLights = 0;

    [Header("Scoring")]
    [Tooltip("Points lost when the player hits a target that is NOT lit. 0 = no penalty.")]
    public int wrongHitPenalty = 5;
    [Tooltip("OFF: the score never goes below zero")]
    public bool allowNegativeScore = false;
    [Tooltip("An arrow that was already flying when the light went off still counts for this long (seconds)")]
    public float graceSeconds = 0.4f;
}

/// <summary>What happened in one round.</summary>
public class RoundResult
{
    public int index;
    public string title, level, endReason;
    public int score, maxScore, needed, hits, arrowsUsed, attempts = 1;
    public float timeUsed, reactionSum;
    public int reactionCount;
    public bool passed;

    public float Accuracy => maxScore > 0 ? (float)score / maxScore : 0f;
}

/// <summary>
/// Runs ONE round at a time when the MenuManager asks for it, and reports the result.
/// It does not open or close any menu itself.
/// </summary>
public class RoundManager : MonoBehaviour
{
    [Header("Scene references")]
    [Tooltip("The target in your scene. It is moved to the reference points. The light round can make copies of it.")]
    public Target target;
    [Tooltip("Where the player stands (used for distances and the left/right direction). The camera is used if empty.")]
    public Transform shootPoint;
    public ScoreMenu scoreMenu;

    [Header("Rounds")]
    public RoundConfig[] rounds =
    {
        new RoundConfig { title = "Round 1", levelName = "Easy", type = RoundType.Static,
            timeLimit = 60f, arrows = 6, scoreToPass = 30,
            description = "Warm up. Hit the target as close to the centre as you can." },

        new RoundConfig { title = "Round 2", levelName = "Medium", type = RoundType.Static,
            timeLimit = 60f, arrows = 6, scoreToPass = 30,
            windStrength = 0.5f,
            description = "The target is further away now." },

        new RoundConfig { title = "Round 3", levelName = "Hard", type = RoundType.Sliding,
            timeLimit = 70f, arrows = 6, scoreToPass = 25, slideAmplitude = 1.5f, slideSpeed = 1f,
            windStrength = 1f,
            description = "The target moves left and right." },

        new RoundConfig { title = "Round 4", levelName = "Reaction", type = RoundType.LightHunt,
            timeLimit = 60f, arrows = 6, scoreToPass = 20,
            windStrength = 1.5f,
            description = "Several targets. One of them lights up. Hit the lit target before the light goes off." },
    };

    [Header("Light Round Settings (only used by a round of type LightHunt)")]
    public LightRoundSettings lightRound = new LightRoundSettings();

    [Header("Settings")]
    public float countdownSeconds = 3f;
    [Tooltip("After the last arrow, how long to wait for it to land before the round ends")]
    public float settleSeconds = 5f;
    [Tooltip("How long the 'Round complete / over' message stays before the next menu opens")]
    public float roundEndPause = 1.5f;
    [Tooltip("Also turn the target to face the same way as the reference point (leave off to keep the target's own rotation)")]
    public bool matchReferenceRotation = false;
    public bool debugLogs = true;

    [Header("Wind sound")]
    [Tooltip("A wind sound used by every round that has wind (it loops by itself). A round can use its own sound. No clip = no wind sound.")]
    public AudioClip defaultWindClip;
    [Tooltip("Loudest the wind sound gets")]
    [Range(0f, 1f)] public float windMaxVolume = 1f;
    [Tooltip("Volume of the weakest wind that still has a sound")]
    [Range(0f, 1f)] public float windMinVolume = 0.15f;
    [Tooltip("Wind strength at which the sound is at full volume")]
    public float strengthForFullVolume = 4f;

    /// <summary>Fired when a round ends (passed or failed).</summary>
    public event System.Action<RoundResult> RoundFinished;

    public int RoundCount => rounds != null ? rounds.Length : 0;
    public bool IsRunning => routine != null;

    Coroutine routine;
    RoundConfig cfg;
    readonly List<Target> allTargets = new List<Target>();
    readonly List<Target> extraTargets = new List<Target>();
    Vector3 homePos;
    Quaternion homeRot;

    bool roundActive, lightHit, wrongHitPending;
    int score, hits, shots, resolved, reactionCount;
    float roundStart, lastShotTime, reactionSum;
    string endReason = "";

    AudioSource windSource;
    float windTargetVolume;

    void Awake()
    {
        // the wind sound player (plain stereo, loops, silent until a round with wind starts)
        var windObject = new GameObject("WindAudio");
        windObject.transform.SetParent(transform, false);
        windSource = windObject.AddComponent<AudioSource>();
        windSource.loop = true;
        windSource.playOnAwake = false;
        windSource.spatialBlend = 0f;
        windSource.volume = 0f;

        if (target != null)
        {
            homePos = target.transform.position;
            homeRot = target.transform.rotation;
        }
    }

    void OnEnable()
    {
        GameEvents.OnShotFired += HandleShot;
        GameEvents.OnHit += HandleHit;
        GameEvents.OnWrongHit += HandleWrongHit;
        GameEvents.OnMiss += HandleMiss;
    }

    void OnDisable()
    {
        GameEvents.OnShotFired -= HandleShot;
        GameEvents.OnHit -= HandleHit;
        GameEvents.OnWrongHit -= HandleWrongHit;
        GameEvents.OnMiss -= HandleMiss;
    }

    // ================= wind =================

    void ApplyWind()
    {
        float strength = Mathf.Max(0f, cfg.windStrength);
        float sign = cfg.windDirection == WindDirection.Left ? -1f
                   : cfg.windDirection == WindDirection.Right ? 1f
                   : (Random.value < 0.5f ? -1f : 1f);

        // 'sideways' = left and right as seen by the player. The arrow script adds this to its speed while it flies.
        Arrow.Wind = SlideAxis(CenterOfTargets()) * (strength * sign);

        scoreMenu.SetWind(strength * sign);
        StartWind(strength);
        Log(strength > 0f ? $"Wind {strength:0.0} pushing {(sign < 0f ? "left" : "right")}" : "No wind");
    }

    Vector3 CenterOfTargets()
    {
        if (allTargets.Count == 0) return target.transform.position;
        Vector3 sum = Vector3.zero;
        foreach (var t in allTargets) sum += t.transform.position;
        return sum / allTargets.Count;
    }

    // the louder the wind, the louder the sound. No clip or no wind = no sound.
    void StartWind(float strength)
    {
        AudioClip clip = cfg.windClip != null ? cfg.windClip : defaultWindClip;
        if (clip == null || strength <= 0f) { StopWind(false); return; }

        if (windSource.clip != clip) { windSource.Stop(); windSource.clip = clip; }

        float level = Mathf.Clamp01(strength / Mathf.Max(0.01f, strengthForFullVolume));
        windTargetVolume = windMaxVolume * Mathf.Lerp(windMinVolume, 1f, level);

        if (!windSource.isPlaying)
        {
            windSource.volume = 0f;    // fades in
            windSource.Play();
        }
    }

    void StopWind(bool immediately)
    {
        windTargetVolume = 0f;
        if (immediately && windSource != null)
        {
            windSource.Stop();
            windSource.volume = 0f;
        }
    }

    /// <summary>Pauses or resumes the wind sound (used by the pause and settings menus).</summary>
    public void PauseWind(bool pause)
    {
        if (windSource == null) return;
        if (pause) windSource.Pause();
        else windSource.UnPause();
    }

    // fades the wind sound in and out and follows the SFX volume of the settings menu
    void Update()
    {
        if (windSource == null) return;

        float wanted = windTargetVolume * GameSettings.SfxVolume;
        windSource.volume = Mathf.MoveTowards(windSource.volume, wanted, Time.unscaledDeltaTime);

        if (windTargetVolume <= 0f && windSource.volume <= 0.001f && windSource.isPlaying)
            windSource.Stop();
    }

    // ================= public API (used by the MenuManager) =================

    /// <summary>Checks the setup and reports problems in red in the overlay.</summary>
    public bool Validate()
    {
        bool ok = true;
        if (target == null) { Err("'Target' is empty"); ok = false; }
        if (scoreMenu == null) { Err("'Score Menu' is empty"); ok = false; }
        if (rounds == null || rounds.Length == 0) { Err("'Rounds' is empty"); return false; }

        for (int i = 0; i < rounds.Length; i++)
        {
            var r = rounds[i];

            if (r.type == RoundType.LightHunt)
            {
                var L = lightRound;
                bool useScene = L.sceneTargets != null && L.sceneTargets.Length > 0;

                if (useScene)
                {
                    for (int k = 0; k < L.sceneTargets.Length; k++)
                        if (L.sceneTargets[k] == null) { Err($"Light Round Settings: Scene Targets element {k} is empty"); ok = false; }
                }
                else if (L.targetPoints == null || L.targetPoints.Length == 0)
                {
                    Err("Light Round Settings: fill 'Target Points' (or 'Scene Targets')");
                    ok = false;
                }
                else
                {
                    for (int k = 0; k < L.targetPoints.Length; k++)
                        if (L.targetPoints[k] == null) { Err($"Light Round Settings: Target Points element {k} is empty"); ok = false; }
                }

                if (r.arrows <= 0 && r.timeLimit <= 0f && L.maxLights <= 0)
                { Err($"{r.title}: the light round could never end. Set Arrows, Time Limit or Max Lights."); ok = false; }
            }
            else
            {
                if (r.referencePoint == null) { Err($"{r.title}: 'Reference Point' is empty"); ok = false; }
                if (r.timeLimit <= 0f && r.arrows <= 0)
                { Err($"{r.title}: no time limit AND unlimited arrows, so this round could never end"); ok = false; }
            }
        }
        return ok;
    }

    public RoundConfig GetConfig(int index) => rounds[index];

    /// <summary>The details shown in the round info pop-up.</summary>
    public string BuildInfoText(int index)
    {
        var c = rounds[index];
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(c.description)) { sb.AppendLine(c.description); sb.AppendLine(); }
        sb.AppendLine("Level: " + c.levelName);

        switch (c.type)
        {
            case RoundType.Static:
                sb.AppendLine($"Target distance: {DistanceTo(c.referencePoint):0} m");
                break;
            case RoundType.Sliding:
                sb.AppendLine($"Target distance: {DistanceTo(c.referencePoint):0} m (it moves left and right)");
                break;
            case RoundType.LightHunt:
                var L = lightRound;
                int n = L.sceneTargets != null && L.sceneTargets.Length > 0 ? L.sceneTargets.Length
                      : (L.targetPoints != null ? L.targetPoints.Length : 0);
                sb.AppendLine($"Targets: {n}. One of them lights up for a few seconds.");
                sb.AppendLine("Hit the lit target before its light goes off.");
                if (L.wrongHitPenalty > 0) sb.AppendLine($"Hitting a target that is not lit costs {L.wrongHitPenalty} points.");
                break;
        }

        if (c.windStrength > 0f)
        {
            string side = c.windDirection == WindDirection.Left ? "to the left"
                        : c.windDirection == WindDirection.Right ? "to the right"
                        : "to the left or right (it changes every try)";
            sb.AppendLine($"Wind: strength {c.windStrength:0.0}, it pushes your arrows {side}");
        }
        else sb.AppendLine("Wind: none");

        sb.AppendLine(c.timeLimit > 0f ? $"Time limit: {c.timeLimit:0} s" : "No time limit");
        sb.AppendLine(c.arrows > 0 ? $"Arrows: {c.arrows}" : "Arrows: unlimited");
        sb.Append($"Score needed to pass: {c.scoreToPass}");
        return sb.ToString();
    }

    /// <summary>Puts the target(s) of a round in place, switched off, so the player can see them.</summary>
    public void Prepare(int index)
    {
        cfg = rounds[index];
        DestroyExtraTargets();
        allTargets.Clear();

        target.gameObject.SetActive(true);
        SetSceneTargets(false);
        target.ClearArrows();

        if (cfg.type == RoundType.LightHunt)
        {
            PrepareLightRound();
            return;
        }

        PlaceAt(target, cfg.referencePoint);
        if (cfg.type == RoundType.Sliding)
            target.SetMotion(SlideAxis(target.transform.position), cfg.slideAmplitude, cfg.slideSpeed);
        else
            target.SetMotion(Vector3.right, 0.01f, 0f);

        target.Deactivate();
        target.HideLight();
        allTargets.Add(target);
    }

    void PrepareLightRound()
    {
        var L = lightRound;
        bool useScene = L.sceneTargets != null && L.sceneTargets.Length > 0;

        if (useScene)
        {
            // your own targets from the scene
            target.gameObject.SetActive(false);   // the single target is not used in this round
            foreach (var t in L.sceneTargets)
            {
                if (t == null) continue;
                t.gameObject.SetActive(true);
                t.ClearArrows();
                allTargets.Add(t);
            }
        }
        else
        {
            // copies of the target at every reference point
            for (int i = 0; i < L.targetPoints.Length; i++)
            {
                Target t = i == 0 ? target : SpawnExtra(i);
                PlaceAt(t, L.targetPoints[i]);
                allTargets.Add(t);
            }
        }

        foreach (var t in allTargets)
        {
            t.SetMotion(Vector3.right, 0.01f, 0f);   // standing still
            t.Deactivate();
            t.SetLight(false);                       // dim light = "this target is part of the round"
        }
    }

    public void BeginRound(int index)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(RunRound(index));
    }

    /// <summary>Stops the round at once and puts everything back (used by Home and Quit).</summary>
    public void Abort()
    {
        if (routine != null) { StopCoroutine(routine); routine = null; }
        roundActive = false;
        GameEvents.CanShoot = true;
        Arrow.Wind = Vector3.zero;
        StopWind(true);
        ResetToHome();
    }

    /// <summary>Removes extra targets and puts the target back where it stands in the scene.</summary>
    public void ResetToHome()
    {
        if (target == null) return;
        DestroyExtraTargets();
        allTargets.Clear();

        SetSceneTargets(false);
        target.gameObject.SetActive(true);
        target.Deactivate();
        target.HideLight();
        target.SetMotion(Vector3.right, 0.01f, 0f);
        target.ClearArrows();
        target.transform.SetPositionAndRotation(homePos, homeRot);
    }

    public int MaxScore(RoundConfig c, int arrowsUsed)
    {
        int possible = c.arrows > 0 ? c.arrows : arrowsUsed;
        if (c.type == RoundType.LightHunt && c.arrows <= 0 && lightRound.maxLights > 0)
            possible = lightRound.maxLights;
        return possible * 10;
    }

    // ================= the round =================

    IEnumerator RunRound(int index)
    {
        cfg = rounds[index];
        score = hits = shots = resolved = reactionCount = 0;
        reactionSum = 0f;
        lightHit = false;
        wrongHitPending = false;
        endReason = "";

        Prepare(index);
        ApplyWind();

        // score menu
        scoreMenu.SetRound(index + 1, rounds.Length);
        scoreMenu.SetLevel(cfg.levelName);
        scoreMenu.SetScore(0);
        scoreMenu.SetRequired(cfg.scoreToPass);
        scoreMenu.SetArrows(cfg.arrows, cfg.arrows, 0);
        scoreMenu.SetTimerVisible(cfg.timeLimit > 0f);     // no time limit = no timer
        if (cfg.timeLimit > 0f) scoreMenu.SetTimer(cfg.timeLimit);
        scoreMenu.SetLightTimerVisible(cfg.type == RoundType.LightHunt);
        scoreMenu.SetLightTimer(-1f);

        // countdown (no shooting yet)
        GameEvents.CanShoot = false;
        for (int c = Mathf.CeilToInt(countdownSeconds); c > 0; c--)
        {
            scoreMenu.ShowMessage($"Starting in {c}");
            yield return new WaitForSeconds(1f);
        }
        scoreMenu.ShowMessage("GO!");

        GameEvents.CanShoot = true;
        roundActive = true;
        roundStart = Time.time;
        lastShotTime = Time.time;
        Log($"{cfg.title} started");

        if (cfg.type == RoundType.LightHunt)
        {
            yield return RunLights();
        }
        else
        {
            target.Rearm();
            while (!RoundOver())
            {
                UpdateTimer();
                yield return null;
            }
        }

        // let arrows that are still flying land
        float wait = 0f;
        while (resolved < shots && wait < 1.5f)
        {
            wait += Time.deltaTime;
            yield return null;
        }

        roundActive = false;
        GameEvents.CanShoot = false;
        Arrow.Wind = Vector3.zero;
        StopWind(false);          // the wind sound fades out
        foreach (var t in allTargets)
        {
            t.Deactivate();
            t.HideLight();
            t.SetMotion(Vector3.right, 0.01f, 0f);   // stop sliding
        }
        scoreMenu.SetLightTimer(-1f);

        // result
        var result = new RoundResult
        {
            index = index,
            title = cfg.title,
            level = cfg.levelName,
            score = score,
            needed = cfg.scoreToPass,
            hits = hits,
            arrowsUsed = shots,
            maxScore = MaxScore(cfg, shots),
            timeUsed = Time.time - roundStart,
            reactionSum = reactionSum,
            reactionCount = reactionCount,
            endReason = endReason,
            passed = score >= cfg.scoreToPass,
        };
        Log($"{cfg.title} finished: score {score}/{result.maxScore}, needed {cfg.scoreToPass}, passed {result.passed}");

        scoreMenu.SetTimerVisible(cfg.timeLimit > 0f);
        scoreMenu.ShowMessage(result.passed ? "Round complete!" : "Round over");
        yield return new WaitForSeconds(roundEndPause);

        routine = null;
        RoundFinished?.Invoke(result);
    }

    bool RoundOver()
    {
        if (cfg.timeLimit > 0f && Time.time - roundStart >= cfg.timeLimit)
        {
            endReason = "Time is up!";
            return true;
        }
        if (cfg.arrows > 0 && shots >= cfg.arrows)
        {
            if (resolved >= shots || Time.time - lastShotTime > settleSeconds)
            {
                endReason = "You used all your arrows.";
                return true;
            }
        }
        return false;
    }

    void UpdateTimer()
    {
        if (cfg.timeLimit > 0f)
            scoreMenu.SetTimer(Mathf.Max(0f, cfg.timeLimit - (Time.time - roundStart)));
    }

    // ----- light round: a light turns on at a random target for a random time -----
    IEnumerator RunLights()
    {
        var L = lightRound;
        int done = 0;
        int last = -1;

        while (!RoundOver() && (L.maxLights <= 0 || done < L.maxLights))
        {
            // 1. dark time before the next light (random)
            scoreMenu.ShowMessage("Get ready...");
            float gapEnd = Time.time + RandomBetween(L.lightOffMin, L.lightOffMax);
            while (Time.time < gapEnd && !RoundOver())
            {
                UpdateTimer();
                yield return null;
            }
            if (RoundOver()) break;

            // 2. pick a random target and switch its light on
            int i = PickNext(last, allTargets.Count, L.avoidSameTargetTwice);
            last = i;
            Target lit = allTargets[i];

            lightHit = false;
            lit.Rearm();
            lit.SetLight(true);
            scoreMenu.ShowMessage("LIGHT ON! Hit it!");
            Log($"Light on at target {i}");

            // 3. wait for a hit, or until the light goes off (random time)
            float end = Time.time + RandomBetween(L.lightOnMin, L.lightOnMax);
            while (Time.time < end && !lightHit && !RoundOver())
            {
                scoreMenu.SetLightTimer(end - Time.time);
                UpdateTimer();
                yield return null;
            }

            lit.SetLight(false);
            scoreMenu.SetLightTimer(-1f);

            // 4. an arrow that was already flying still counts for a moment
            float graceEnd = Time.time + L.graceSeconds;
            while (!lightHit && Time.time < graceEnd && !RoundOver())
            {
                UpdateTimer();
                yield return null;
            }

            lit.Deactivate();
            if (!lightHit && roundActive && !RoundOver()) scoreMenu.ShowMessage("Light off! Too slow");
            done++;
        }

        if (string.IsNullOrEmpty(endReason)) endReason = "All the lights are finished.";
    }

    static float RandomBetween(float a, float b)
    {
        return Random.Range(Mathf.Min(a, b), Mathf.Max(a, b));
    }

    static int PickNext(int last, int count, bool avoidRepeat)
    {
        if (count <= 1) return 0;
        int i;
        do { i = Random.Range(0, count); } while (avoidRepeat && i == last);
        return i;
    }

    // ================= events from the arrow / target =================

    void HandleShot()
    {
        if (!roundActive) return;
        if (cfg.arrows > 0 && shots >= cfg.arrows) return;

        shots++;
        lastShotTime = Time.time;
        scoreMenu.SetArrows(Mathf.Max(0, cfg.arrows - shots), cfg.arrows, shots);
        if (cfg.arrows > 0 && shots >= cfg.arrows) GameEvents.CanShoot = false;   // that was the last arrow
    }

    void HandleHit(int points, float reaction)
    {
        if (!roundActive) return;
        if (cfg.arrows > 0 && resolved >= cfg.arrows) return;

        resolved++;
        hits++;
        score += points;
        reactionSum += reaction;
        reactionCount++;

        scoreMenu.SetScore(score);
        scoreMenu.ShowMessage(points >= 10 ? "BULLSEYE! +10" : $"+{points}");

        if (cfg.type == RoundType.LightHunt) lightHit = true;
        else target.Rearm();   // ready for the next arrow
    }

    // an arrow hit a target that is not lit (light round). OnMiss follows straight after for the same arrow.
    void HandleWrongHit()
    {
        if (!roundActive || cfg.type != RoundType.LightHunt) return;
        if (cfg.arrows > 0 && resolved >= cfg.arrows) return;

        wrongHitPending = true;
        int penalty = lightRound.wrongHitPenalty;
        if (penalty > 0)
        {
            score = lightRound.allowNegativeScore ? score - penalty : Mathf.Max(0, score - penalty);
            scoreMenu.SetScore(score);
        }
    }

    void HandleMiss()
    {
        bool wrong = wrongHitPending;
        wrongHitPending = false;

        if (!roundActive) return;
        if (cfg.arrows > 0 && resolved >= cfg.arrows) return;

        resolved++;
        if (wrong)
            scoreMenu.ShowMessage(lightRound.wrongHitPenalty > 0 ? $"Wrong target! -{lightRound.wrongHitPenalty}" : "Wrong target!");
        else
            scoreMenu.ShowMessage("Missed!");
    }

    // ================= helpers =================

    void PlaceAt(Target t, Transform point)
    {
        if (point == null) return;
        t.transform.position = point.position;
        if (matchReferenceRotation) t.transform.rotation = point.rotation;
    }

    Target SpawnExtra(int i)
    {
        var go = Instantiate(target.gameObject);
        go.name = target.gameObject.name + " (extra " + i + ")";
        var t = go.GetComponent<Target>();
        t.ClearArrows();
        extraTargets.Add(t);
        return t;
    }

    void DestroyExtraTargets()
    {
        foreach (var t in extraTargets)
            if (t != null) Destroy(t.gameObject);
        extraTargets.Clear();
    }

    // shows or hides the scene targets of the light round (Option B)
    void SetSceneTargets(bool visible)
    {
        if (lightRound == null || lightRound.sceneTargets == null) return;
        foreach (var t in lightRound.sceneTargets)
        {
            if (t == null || t == target) continue;
            if (!visible)
            {
                t.Deactivate();
                t.HideLight();     // the light disc is a separate object, so hide it first
                t.ClearArrows();
            }
            t.gameObject.SetActive(visible);
        }
    }

    Vector3 PlayerPosition()
    {
        if (shootPoint != null) return shootPoint.position;
        return Camera.main != null ? Camera.main.transform.position : Vector3.zero;
    }

    float DistanceTo(Transform point)
    {
        if (point == null) return 0f;
        Vector3 d = point.position - PlayerPosition();
        d.y = 0f;
        return d.magnitude;
    }

    // left/right direction as seen by the player
    Vector3 SlideAxis(Vector3 targetPos)
    {
        Vector3 toTarget = targetPos - PlayerPosition();
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.01f) toTarget = Vector3.forward;
        return Vector3.Cross(Vector3.up, toTarget.normalized);
    }

    void Log(string message)
    {
        if (debugLogs) Debug.Log("[Rounds] " + message);
    }

    void Err(string message)
    {
        Debug.LogError("[Rounds] SETUP: " + message);
    }
}