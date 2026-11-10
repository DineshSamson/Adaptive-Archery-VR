using System;
using UnityEngine;

public static class GameEvents
{
    public static Action OnShotFired;                 // call from BowDraw on release
    public static Action<Target, int, float> OnHit;     // target, score, reaction time
    public static Action OnMiss;                      // arrow landed on the ground or timed out
}
