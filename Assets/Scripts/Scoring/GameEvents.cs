using System;
using UnityEngine;

/// <summary>
/// Simple static event bus. Scripts talk through this and never reference each other directly.
/// </summary>
public static class GameEvents
{
    // ---- gameplay ----
    public static Action OnShotFired;              // an arrow has been released
    public static Action<int, float> OnHit;        // score (1-10), reaction time in seconds
    public static Action OnMiss;                   // arrow landed somewhere that is not the target
    public static Action OnWrongHit;               // arrow hit a target that is switched off (fired just before OnMiss)
    public static Action OnSessionComplete;        // all rounds finished and the results are on screen

    // ---- menus ----
    public static Action OnHomePressed;            // the Home button at the bottom of a menu
    public static Action OnSettingsPressed;        // the Settings button at the bottom of a menu

    // The bow only loads an arrow while this is true (switched off between rounds, when the arrows are used up, and in menus that pause the game)
    public static bool CanShoot = true;

    // ---- tutorial (fired by your bow scripts, or by GameEventRelay) ----
    public static Action OnBowGrabbed;             // player is holding the bow
    public static Action OnBowReleased;            // player let go of the bow
    public static Action OnArrowNocked;            // arrow is on the string
    public static Action<float> OnBowDrawn;        // how far the string is pulled, 0..1

    // Clears old subscriptions when entering Play mode (safe if domain reload is disabled)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetEvents()
    {
        OnShotFired = null;
        OnHit = null;
        OnMiss = null;
        OnWrongHit = null;
        OnSessionComplete = null;
        OnHomePressed = null;
        OnSettingsPressed = null;
        CanShoot = true;
        OnBowGrabbed = null;
        OnBowReleased = null;
        OnArrowNocked = null;
        OnBowDrawn = null;
    }
}