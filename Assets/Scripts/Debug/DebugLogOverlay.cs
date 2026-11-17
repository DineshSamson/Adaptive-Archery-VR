using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Shows the latest Console messages inside the headset (for builds where you cannot see the Unity Console).
/// Shows lines from [Target], [Arrow], [RoundManager], [Arrow] plus all errors and exceptions.
/// Temporary: remove it from the scene when you are done.
/// </summary>
public class DebugLogOverlay : MonoBehaviour
{
    [Tooltip("A TextMeshPro text on a world-space canvas, placed somewhere you can see it")]
    public TMP_Text display;

    [Tooltip("How many lines to keep on screen")]
    public int maxLines = 14;

    readonly Queue<string> lines = new Queue<string>();
    readonly StringBuilder sb = new StringBuilder();

    void OnEnable() { Application.logMessageReceived += OnLog; }
    void OnDisable() { Application.logMessageReceived -= OnLog; }

    void OnLog(string message, string stackTrace, LogType type)
    {
        bool ours = message.StartsWith("[Target]") || message.StartsWith("[Arrow]")
                 || message.StartsWith("[RoundManager]") || message.StartsWith("[BowDraw]") || message.StartsWith("[BowHolder]") || message.StartsWith("[ControllerHider]") || message.StartsWith("[Tutorial]") || message.StartsWith("[Menu]");
        bool problem = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
        if (!ours && !problem) return;

        string prefix = problem ? "<color=red>" : "";
        string suffix = problem ? "</color>" : "";

        // keep error lines short; stack traces are too long for the panel
        if (message.Length > 140) message = message.Substring(0, 140) + "...";

        lines.Enqueue(prefix + message + suffix);
        while (lines.Count > maxLines) lines.Dequeue();

        if (display == null) return;
        sb.Clear();
        foreach (string l in lines) sb.AppendLine(l);
        display.text = sb.ToString();
    }
}