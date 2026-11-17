using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs a session: 3 rounds x 6 targets (one at a time).
/// One Target object is re-used: it is moved to the distance the Director asks for, and arrows are cleared between shots.
/// </summary>
public class RoundManager : MonoBehaviour
{
    [Header("Scene references")]
    public Target target;
    [Tooltip("Empty object where the player stands. Its blue (Z) arrow must point toward the target range.")]
    public Transform shootPoint;
    public Hud hud;

    [Header("Session settings")]
    public int rounds = 3;
    public int targetsPerRound = 6;
    public float shootTimeLimit = 10f;   // later replaced by the 4 s red-target rule
    public float startDelay = 3f;
    public float resultPause = 1.5f;
    public float slideAmplitude = 1.5f;  // how far a sliding target travels left/right (metres)
    public bool autoStart = true;

    [Header("Difficulty")]
    public Director director = new Director();

    [Tooltip("Use the distance where you placed the target in the scene as Level 1, so it matches your sight")]
    public bool useSceneDistance = true;
    [Tooltip("Extra metres added for each higher level (Level 2 = scene distance + this, Level 3 = + 2x this)")]
    public float extraPerLevel = 4f;

    // session stats
    int totalScore;
    int bestRound;
    int bestRoundScore;
    float accuracySum;
    readonly List<float> reactionTimes = new List<float>();

    // result of the last target
    int lastScore;
    float lastReaction;
    bool lastHit;

    float baseY;
    Vector3 rangeDirection;   // flat direction from the shoot point to where the target was placed
    bool running;

    void Start()
    {
        baseY = target.transform.position.y; // keep the height you placed the target at

        // Remember exactly where the target was placed in the scene, and the direction from the player to it
        Vector3 offset = target.transform.position - shootPoint.position;
        offset.y = 0f;
        float sceneDistance = offset.magnitude;
        rangeDirection = sceneDistance > 0.1f ? offset.normalized : Flat(shootPoint.forward);

        if (useSceneDistance)
        {
            for (int i = 0; i < director.levels.Length; i++)
                director.levels[i].distance = sceneDistance + extraPerLevel * i;
            Debug.Log($"[RoundManager] Level 1 distance set to {sceneDistance:0.0} m (where the target is placed in the scene)");
        }

        hud.SetScore(0);
        hud.SetRound(0, rounds);
        hud.SetTimer(0);
        hud.SetWind(0);
        hud.ShowMessage("Ready");
        if (autoStart) StartSession();
    }

    [ContextMenu("Start Session")]
    public void StartSession()
    {
        if (running) return;
        StartCoroutine(Session());
    }

    IEnumerator Session()
    {
        running = true;
        totalScore = 0;
        bestRound = 1;
        bestRoundScore = -1;
        accuracySum = 0f;
        reactionTimes.Clear();
        director.Reset();
        hud.SetScore(0);
        hud.ShowMessage("Get ready...");
        yield return new WaitForSeconds(startDelay);

        for (int r = 1; r <= rounds; r++)
        {
            director.BeginRound();
            ApplyLevel(director.CurrentLevel);
            hud.SetRound(r, rounds);
            hud.ShowMessage($"Round {r}");
            yield return new WaitForSeconds(2f);

            int roundScore = 0;
            for (int i = 1; i <= targetsPerRound; i++)
            {
                yield return RunTarget(i);
                roundScore += lastScore;
                totalScore += lastScore;
                hud.SetScore(totalScore);
            }

            float accuracy = roundScore / (targetsPerRound * 10f);
            accuracySum += accuracy;
            if (roundScore > bestRoundScore) { bestRoundScore = roundScore; bestRound = r; }

            int before = director.Current;
            director.Evaluate(accuracy);

            string trend = director.Current > before ? "Harder next round!"
                         : director.Current < before ? "Easier next round"
                         : "Same difficulty";
            string summary = $"Round {r}: {roundScore}/{targetsPerRound * 10} ({accuracy * 100f:0}%)";
            hud.ShowMessage(r < rounds ? summary + "\n" + trend : summary);
            yield return new WaitForSeconds(3f);
        }

        ShowDebrief();
        running = false;
        GameEvents.OnSessionComplete?.Invoke();
    }

    IEnumerator RunTarget(int number)
    {
        target.ClearArrows();
        target.Activate();
        hud.ShowMessage($"Target {number}/{targetsPerRound}");

        bool finished = false;
        lastScore = 0;
        lastReaction = 0f;
        lastHit = false;

        System.Action<int, float> onHit = (score, reaction) =>
        {
            finished = true;
            lastHit = true;
            lastScore = score;
            lastReaction = reaction;
        };
        System.Action onMiss = () => finished = true;

        GameEvents.OnHit += onHit;
        GameEvents.OnMiss += onMiss;

        float timeLeft = shootTimeLimit;
        while (!finished && timeLeft > 0f)
        {
            timeLeft -= Time.deltaTime;
            hud.SetTimer(timeLeft);
            yield return null;
        }

        GameEvents.OnHit -= onHit;
        GameEvents.OnMiss -= onMiss;
        target.Lock();
        hud.SetTimer(0f);

        if (lastHit)
        {
            reactionTimes.Add(lastReaction);
            hud.ShowMessage(lastScore >= 10 ? "BULLSEYE! +10" : $"+{lastScore}");
        }
        else if (finished) hud.ShowMessage("Missed!");
        else hud.ShowMessage("Too slow!");

        yield return new WaitForSeconds(resultPause);
    }

    void ApplyLevel(Level level)
    {
        Vector3 forward = rangeDirection;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        Vector3 pos = shootPoint.position + forward * level.distance;
        pos.y = baseY;
        target.transform.position = pos;
        target.SetMotion(right, slideAmplitude, level.speed);

        float wind = level.wind * (Random.value < 0.5f ? -1f : 1f);
        Arrow.Wind = right * wind;
        hud.SetWind(wind);
    }

    void ShowDebrief()
    {
        float avgAccuracy = accuracySum / rounds;

        float sum = 0f;
        foreach (float t in reactionTimes) sum += t;
        float avgReaction = reactionTimes.Count > 0 ? sum / reactionTimes.Count : 0f;

        hud.SetWind(0);
        hud.ShowMessage(
            "SESSION COMPLETE\n" +
            $"Total score: {totalScore}\n" +
            $"Accuracy: {avgAccuracy * 100f:0}%\n" +
            $"Avg reaction: {avgReaction:0.0}s\n" +
            $"Best round: {bestRound} ({bestRoundScore} pts)\n" +
            $"Level reached: {director.Highest + 1}/{director.levels.Length}");
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.normalized;
    }
}