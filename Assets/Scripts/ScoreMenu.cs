using TMPro;
using UnityEngine;

/// <summary>
/// The score menu shown during a round. Put it on the score panel and drag the texts in.
/// All texts are optional: leave out the ones you do not want.
/// </summary>
public class ScoreMenu : MonoBehaviour
{
    public TMP_Text scoreText;
    public TMP_Text roundText;
    public TMP_Text levelText;
    public TMP_Text timerText;
    public TMP_Text arrowsText;
    public TMP_Text requiredText;
    public TMP_Text messageText;
    [Tooltip("Shows how long the current light stays on (light round)")]
    public TMP_Text lightTimerText;
    [Tooltip("Shows the wind of the round, for example 'Wind: left 1.5'")]
    public TMP_Text windText;

    [Tooltip("Optional: the object that holds the timer and its label. It is hidden when a round has no time limit. If empty, the timer text itself is hidden.")]
    public GameObject timerRoot;

    static void Set(TMP_Text t, string s) { if (t != null) t.text = s; }

    public void SetScore(int value) => Set(scoreText, $"Score: {value}");
    public void SetRound(int round, int total) => Set(roundText, $"Round {round}/{total}");
    public void SetLevel(string level) => Set(levelText, $"Level: {level}");
    public void SetTimer(float seconds) => Set(timerText, $"Time: {Mathf.CeilToInt(seconds)} s");
    public void SetRequired(int needed) => Set(requiredText, $"Need {needed} to pass");
    public void ShowMessage(string message) => Set(messageText, message);

    public void SetArrows(int left, int total, int used)
    {
        Set(arrowsText, total > 0 ? $"Arrows: {left}/{total}" : $"Arrows used: {used}");
    }

    public void SetLightTimer(float seconds) => Set(lightTimerText, seconds > 0f ? $"Light: {seconds:0.0} s" : "");

    public void SetTimerVisible(bool visible)
    {
        GameObject g = timerRoot != null ? timerRoot : (timerText != null ? timerText.gameObject : null);
        if (g != null) g.SetActive(visible);
    }

    /// <summary>Negative = wind pushes to the left, positive = to the right, 0 = calm.</summary>
    public void SetWind(float signedStrength)
    {
        if (Mathf.Abs(signedStrength) < 0.01f) Set(windText, "Wind: calm");
        else if (signedStrength > 0f) Set(windText, $"Wind: right {signedStrength:0.0}");
        else Set(windText, $"Wind: left {-signedStrength:0.0}");
    }

    public void SetLightTimerVisible(bool visible)
    {
        if (lightTimerText != null) lightTimerText.gameObject.SetActive(visible);
    }
}