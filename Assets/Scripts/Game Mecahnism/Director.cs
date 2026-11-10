using UnityEngine;

[System.Serializable]
public struct Level
{
    public float distance;   // metres from the shooting point
    public float speed;      // sliding speed of the target (m/s), 0 = still
    public float wind;       // sideways wind strength (m/s^2)

    public Level(float distance, float speed, float wind)
    {
        this.distance = distance;
        this.speed = speed;
        this.wind = wind;
    }
}

/// <summary>
/// Plain class (not a MonoBehaviour). Three fixed difficulty levels.
/// Accuracy above 'upThreshold' moves up one level, below 'downThreshold' moves down one.
/// </summary>
[System.Serializable]
public class Director
{
    public Level[] levels =
    {
        new Level(8f,  0f,   0f),
        new Level(14f, 1.0f, 1.0f),
        new Level(20f, 2.0f, 2.5f),
    };

    [Range(0f, 1f)] public float upThreshold = 0.7f;
    [Range(0f, 1f)] public float downThreshold = 0.4f;

    public int Current { get; private set; }
    public int Highest { get; private set; }
    public Level CurrentLevel => levels[Current];

    /// <summary>Call at the start of each round to remember the highest level actually played.</summary>
    public void BeginRound() => Highest = Mathf.Max(Highest, Current);

    /// <summary>Call after each round with accuracy 0..1.</summary>
    public void Evaluate(float accuracy)
    {
        if (accuracy > upThreshold) Current = Mathf.Min(Current + 1, levels.Length - 1);
        else if (accuracy < downThreshold) Current = Mathf.Max(Current - 1, 0);
    }

    public void Reset()
    {
        Current = 0;
        Highest = 0;
    }
}