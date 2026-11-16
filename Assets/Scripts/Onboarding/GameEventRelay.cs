using UnityEngine;

/// <summary>
/// Lets you fire the tutorial events WITHOUT writing code:
/// add this to the bow, then in the Inspector connect your existing UnityEvents
/// (for example XR Grab Interactable > Select Entered) to these methods.
/// If your bow script is custom, you can also call GameEvents.OnArrowNocked?.Invoke() directly from it.
/// </summary>
public class GameEventRelay : MonoBehaviour
{
    public void BowGrabbed() => GameEvents.OnBowGrabbed?.Invoke();
    public void BowReleased() => GameEvents.OnBowReleased?.Invoke();
    public void ArrowNocked() => GameEvents.OnArrowNocked?.Invoke();
    public void BowDrawn(float amount01) => GameEvents.OnBowDrawn?.Invoke(amount01);
}