using System;
using UnityEngine;

/// <summary>
/// Simple static event bus. Scripts talk through this and never reference each other directly.
/// </summary>
public static class GameEvents
{
    public static Action OnShotFired;              // an arrow has been released
    public static Action<int, float> OnHit;        // score (1-10), reaction time in seconds
    public static Action OnMiss;                   // arrow landed somewhere that is not the target

    // Clears old subscriptions when entering Play mode (safe if domain reload is disabled)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetEvents()
    {
        OnShotFired = null;
        OnHit = null;
        OnMiss = null;
    }
}