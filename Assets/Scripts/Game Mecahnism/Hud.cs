using TMPro;
using UnityEngine;

/// <summary>
/// World-space HUD. Put on the Canvas (Render Mode = World Space) and drag the TextMeshPro texts in.
/// </summary>
public class Hud : MonoBehaviour
{
    public TMP_Text scoreText;
    public TMP_Text roundText;
    public TMP_Text timerText;
    public TMP_Text messageText;
    public TMP_Text windText;

    public TMP_Text log;

    public static Hud instance;

    private void Start()
    {
        instance = this;
    }



    static void Set(TMP_Text t, string s) { if (t != null) t.text = s; }

    public void SetScore(int score) => Set(scoreText, $"Score: {score}");

    public void SetRound(int round, int total) => Set(roundText, $"Round {round}/{total}");

    public void SetTimer(float seconds) => Set(timerText, seconds > 0f ? $"{seconds:0.0}s" : "");

    public void ShowMessage(string message) => Set(messageText, message);

    // signed: negative = wind to the left, positive = wind to the right
    public void SetWind(float signedStrength)
    {
        if (Mathf.Abs(signedStrength) < 0.01f) Set(windText, "Wind: calm");
        else if (signedStrength > 0f) Set(windText, $"Wind: -> {signedStrength:0.0}");
        else Set(windText, $"Wind: <- {-signedStrength:0.0}");
    }

    public void SetText(string text)
    {
        Set(log, text);
    }
}