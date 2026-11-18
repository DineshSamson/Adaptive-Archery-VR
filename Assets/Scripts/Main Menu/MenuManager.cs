using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls every menu and the flow of the game:
/// Main menu -> (Learn: tutorial) or (Play: round info -> round -> level complete / failed -> ... -> result).
/// It also handles Pause, Settings and the Home button.
/// Put this script on its own object, NOT on one of the menu panels.
/// Every menu is a child panel of your canvas. Never assign the canvas root itself to a slot.
/// </summary>
public class MenuManager : MonoBehaviour
{
    enum FlowState { Main, Tutorial, RoundInfo, Playing, LevelEnd, Result }

    [Header("Menus (child panels of the canvas)")]
    public GameObject mainMenuPanel;
    public GameObject roundInfoPanel;
    public GameObject scorePanel;
    public GameObject levelEndPanel;
    public GameObject resultPanel;
    public GameObject pausePanel;
    public GameObject settingsPanel;
    // the tutorial panel is taken from the TutorialManager

    [Header("Main menu")]
    public TMP_Text introText;
    [TextArea(3, 8)]
    public string introMessage =
        "Welcome to the Desert Archery Range!\n" +
        "Learn how to hold the bow, load an arrow and aim. " +
        "Then play 4 rounds. Reach the score of each round to unlock the next one.";
    public TMP_Text statusText;
    public Button learnButton;
    public Button playButton;
    [TextArea(1, 3)] public string lockedMessage = "Play is locked.\nPress Learn and finish the training first.";
    [TextArea(1, 3)] public string unlockedMessage = "Training complete! You can press Play now.";

    [Header("Round info pop-up")]
    public TMP_Text infoTitleText;
    public TMP_Text infoDetailsText;
    public Button infoStartButton;

    [Header("Level complete / failed menu (one panel, used for both)")]
    public TMP_Text levelEndTitleText;
    public TMP_Text levelEndDetailsText;
    [Tooltip("Shown when the round is complete")]
    public Button nextButton;
    [Tooltip("Optional: the text on the Next button (it says Results after the last round)")]
    public TMP_Text nextButtonLabel;
    [Tooltip("Shown when the round is failed")]
    public Button replayButton;

    [Header("Result menu")]
    public TMP_Text resultTitleText;
    public TMP_Text resultText;

    [Header("Pause menu")]
    public Button resumeButton;
    public Button quitButton;
    [Tooltip("Optional: a Pause button on the score menu")]
    public Button scorePauseButton;
    [Tooltip("Pressing this button on the controller pauses the game (left Menu button by default)")]
    public OVRInput.Button pauseInput = OVRInput.Button.Start;
    public OVRInput.Controller pauseController = OVRInput.Controller.LTouch;
    [Tooltip("ON: Quit closes the app. OFF: Quit goes back to the main menu.")]
    public bool quitExitsApp = true;

    [Header("Settings menu")]
    public SettingsMenu settingsMenu;

    [Header("References")]
    public TutorialManager tutorial;
    public RoundManager roundManager;

    [Header("Behaviour")]
    [Tooltip("Show the round info pop-up again when the player replays a failed round")]
    public bool showInfoOnReplay = true;
    [Tooltip("Remember between app launches that the training was completed")]
    public bool rememberProgress = true;
    [Tooltip("For testing: lock Play again every time the scene starts")]
    public bool resetProgressOnStart = false;

    const string ProgressKey = "TutorialCompleted";

    FlowState state = FlowState.Main;
    GameObject currentPanel;
    GameObject returnPanel;       // where Close in the settings goes back to
    bool completed;
    int roundIndex;
    int[] attempts;
    RoundResult[] results;

    bool frozen, paused, settingsOpen, frozenBySettings, canShootBeforeFreeze;

    GameObject TutorialPanel => tutorial != null ? tutorial.tutorialPanel : null;

    // ================= setup =================

    void Awake()
    {
        Time.timeScale = 1f;

        Wire(learnButton, OnLearn);
        Wire(playButton, OnPlay);
        Wire(infoStartButton, OnInfoStart);
        Wire(nextButton, OnNext);
        Wire(replayButton, OnReplay);
        Wire(resumeButton, Resume);
        Wire(quitButton, Quit);
        Wire(scorePauseButton, Pause);

        if (mainMenuPanel == null) Err("'Main Menu Panel' is empty");
        if (roundInfoPanel == null) Err("'Round Info Panel' is empty");
        if (scorePanel == null) Err("'Score Panel' is empty");
        if (levelEndPanel == null) Err("'Level End Panel' is empty");
        if (resultPanel == null) Err("'Result Panel' is empty");
        if (tutorial == null) Err("'Tutorial' is empty");
        if (roundManager == null) Err("'Round Manager' is empty");
    }

    static void Wire(Button b, UnityEngine.Events.UnityAction action)
    {
        if (b != null) b.onClick.AddListener(action);
    }

    void OnEnable()
    {
        if (tutorial != null)
        {
            tutorial.Completed += HandleTutorialCompleted;
            tutorial.Exited += ShowMain;
        }
        if (roundManager != null) roundManager.RoundFinished += OnRoundFinished;
        if (settingsMenu != null) settingsMenu.Closed += CloseSettings;
        GameEvents.OnHomePressed += GoHome;
        GameEvents.OnSettingsPressed += OpenSettings;
    }

    void OnDisable()
    {
        if (tutorial != null)
        {
            tutorial.Completed -= HandleTutorialCompleted;
            tutorial.Exited -= ShowMain;
        }
        if (roundManager != null) roundManager.RoundFinished -= OnRoundFinished;
        if (settingsMenu != null) settingsMenu.Closed -= CloseSettings;
        GameEvents.OnHomePressed -= GoHome;
        GameEvents.OnSettingsPressed -= OpenSettings;
        Time.timeScale = 1f;
    }

    void Start()
    {
        if (resetProgressOnStart) PlayerPrefs.DeleteKey(ProgressKey);
        completed = rememberProgress && PlayerPrefs.GetInt(ProgressKey, 0) == 1;
        Log($"Training completed before: {completed}");
        ShowMain();
    }

    void Update()
    {
        // pause with the controller menu button, resume with the same button
        if (!OVRInput.GetDown(pauseInput, pauseController)) return;

        if (state == FlowState.Playing && !paused && !settingsOpen) Pause();
        else if (paused && !settingsOpen) Resume();
    }

    // ================= panels =================

    GameObject[] AllPanels()
    {
        return new[] { mainMenuPanel, TutorialPanel, roundInfoPanel, scorePanel, levelEndPanel, resultPanel, pausePanel, settingsPanel };
    }

    void ShowPanel(GameObject panel)
    {
        foreach (var g in AllPanels())
            if (g != null) g.SetActive(g == panel);
        currentPanel = panel;
    }

    // ================= main menu =================

    void ShowMain()
    {
        Unfreeze();
        paused = false;
        settingsOpen = false;

        roundManager.Abort();
        state = FlowState.Main;
        ShowPanel(mainMenuPanel);

        if (introText != null && !string.IsNullOrEmpty(introMessage)) introText.text = introMessage;
        RefreshMainButtons();
    }

    void RefreshMainButtons()
    {
        if (playButton != null) playButton.interactable = completed;
        if (statusText != null) statusText.text = completed ? unlockedMessage : lockedMessage;
    }

    void OnLearn()
    {
        state = FlowState.Tutorial;
        ShowPanel(null);                 // hide everything, the tutorial opens its own panel
        tutorial.Begin(completed);
        currentPanel = TutorialPanel;
    }

    void HandleTutorialCompleted()
    {
        completed = true;
        if (rememberProgress)
        {
            PlayerPrefs.SetInt(ProgressKey, 1);
            PlayerPrefs.Save();
        }
        // the main menu is refreshed when the player leaves the tutorial
    }

    void OnPlay()
    {
        if (!completed) return;                      // locked until the training is done
        if (!roundManager.Validate()) return;        // setup problems are listed in red in the overlay

        attempts = new int[roundManager.RoundCount];
        results = new RoundResult[roundManager.RoundCount];
        ShowRoundInfo(0);
    }

    // ================= rounds =================

    void ShowRoundInfo(int index)
    {
        roundIndex = index;
        state = FlowState.RoundInfo;
        GameEvents.CanShoot = false;

        roundManager.Prepare(index);
        RoundConfig c = roundManager.GetConfig(index);
        if (infoTitleText != null) infoTitleText.text = $"{c.title}  -  {c.levelName}";
        if (infoDetailsText != null) infoDetailsText.text = roundManager.BuildInfoText(index);

        ShowPanel(roundInfoPanel);
        Log($"Round info: {c.title}");
    }

    void OnInfoStart()
    {
        if (state != FlowState.RoundInfo) return;
        state = FlowState.Playing;
        attempts[roundIndex]++;
        ShowPanel(scorePanel);
        roundManager.BeginRound(roundIndex);
    }

    void OnRoundFinished(RoundResult result)
    {
        state = FlowState.LevelEnd;
        result.attempts = attempts[roundIndex];
        paused = false;
        Unfreeze();

        if (result.passed) results[roundIndex] = result;

        bool last = roundIndex + 1 >= roundManager.RoundCount;
        if (levelEndTitleText != null)
            levelEndTitleText.text = result.passed ? "LEVEL COMPLETE" : "LEVEL FAILED";
        if (levelEndDetailsText != null)
            levelEndDetailsText.text = BuildLevelEndText(result);

        if (nextButton != null) nextButton.gameObject.SetActive(result.passed);
        if (replayButton != null) replayButton.gameObject.SetActive(!result.passed);
        if (nextButtonLabel != null) nextButtonLabel.text = last ? "Results" : "Next";

        ShowPanel(levelEndPanel);
    }

    void OnNext()
    {
        if (roundIndex + 1 < roundManager.RoundCount) ShowRoundInfo(roundIndex + 1);
        else ShowResult();
    }

    void OnReplay()
    {
        if (showInfoOnReplay) ShowRoundInfo(roundIndex);
        else
        {
            state = FlowState.RoundInfo;
            OnInfoStart();
        }
    }

    void ShowResult()
    {
        state = FlowState.Result;
        roundManager.ResetToHome();
        GameEvents.CanShoot = true;

        if (resultTitleText != null) resultTitleText.text = "ALL ROUNDS COMPLETE";
        if (resultText != null) resultText.text = BuildResultText();

        ShowPanel(resultPanel);
        GameEvents.OnSessionComplete?.Invoke();
    }

    // ================= home, pause, settings =================

    void GoHome()
    {
        if (tutorial != null && tutorial.IsOpen) tutorial.Abort();
        ShowMain();
    }

    void Pause()
    {
        if (state != FlowState.Playing || paused) return;
        paused = true;
        Freeze();
        ShowPanel(pausePanel);
    }

    void Resume()
    {
        if (!paused) return;
        paused = false;
        Unfreeze();
        ShowPanel(scorePanel);
    }

    void Quit()
    {
        Unfreeze();
        paused = false;
        if (!quitExitsApp) { GoHome(); return; }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OpenSettings()
    {
        if (settingsOpen || settingsPanel == null) return;
        settingsOpen = true;
        returnPanel = currentPanel;

        // the game stands still while the player is in the settings
        frozenBySettings = false;
        if ((state == FlowState.Playing || state == FlowState.Tutorial) && !frozen)
        {
            Freeze();
            frozenBySettings = true;
        }

        if (settingsMenu != null) settingsMenu.Refresh();
        ShowPanel(settingsPanel);
    }

    void CloseSettings()
    {
        if (!settingsOpen) return;
        settingsOpen = false;

        if (frozenBySettings) { Unfreeze(); frozenBySettings = false; }
        ShowPanel(returnPanel != null ? returnPanel : mainMenuPanel);
    }

    void Freeze()
    {
        if (frozen) return;
        frozen = true;
        canShootBeforeFreeze = GameEvents.CanShoot;
        GameEvents.CanShoot = false;
        Time.timeScale = 0f;
        if (roundManager != null) roundManager.PauseWind(true);
    }

    void Unfreeze()
    {
        if (!frozen) { Time.timeScale = 1f; return; }
        frozen = false;
        GameEvents.CanShoot = canShootBeforeFreeze;
        Time.timeScale = 1f;
        if (roundManager != null) roundManager.PauseWind(false);
    }

    // ================= texts =================

    static string BuildLevelEndText(RoundResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{r.title} - {r.level}");
        sb.AppendLine($"Score: {r.score} / {r.maxScore}  ({r.Accuracy * 100f:0}%)");
        sb.AppendLine($"Needed to pass: {r.needed}");
        sb.AppendLine($"Arrows used: {r.arrowsUsed}    Hits: {r.hits}");
        sb.AppendLine($"Time: {r.timeUsed:0} s");
        if (!r.passed && !string.IsNullOrEmpty(r.endReason)) sb.Append(r.endReason);
        return sb.ToString();
    }

    string BuildResultText()
    {
        var sb = new StringBuilder();
        int total = 0, totalMax = 0, hitsTotal = 0, arrowsTotal = 0, reactionCount = 0;
        float timeTotal = 0f, reactionSum = 0f;
        RoundResult best = null;

        foreach (var r in results)
        {
            if (r == null) continue;
            sb.AppendLine($"{r.title} ({r.level}):  {r.score} / {r.maxScore}  {r.Accuracy * 100f:0}%   hits {r.hits}/{r.arrowsUsed}   {r.timeUsed:0} s" +
                          (r.attempts > 1 ? $"   [{r.attempts} tries]" : ""));

            total += r.score;
            totalMax += r.maxScore;
            hitsTotal += r.hits;
            arrowsTotal += r.arrowsUsed;
            timeTotal += r.timeUsed;
            reactionSum += r.reactionSum;
            reactionCount += r.reactionCount;
            if (best == null || r.Accuracy > best.Accuracy) best = r;
        }

        float accuracy = totalMax > 0 ? (float)total / totalMax : 0f;
        sb.AppendLine();
        sb.AppendLine($"Final score: {total} / {totalMax}");
        sb.AppendLine($"Accuracy: {accuracy * 100f:0}%");
        sb.AppendLine($"Arrows that hit: {hitsTotal} of {arrowsTotal}");
        if (reactionCount > 0) sb.AppendLine($"Average time per shot: {reactionSum / reactionCount:0.0} s");
        if (best != null) sb.AppendLine($"Best round: {best.title} ({best.Accuracy * 100f:0}%)");
        sb.Append($"Total time: {Mathf.FloorToInt(timeTotal / 60f)} min {Mathf.FloorToInt(timeTotal % 60f)} s");
        return sb.ToString();
    }

    void Log(string message) { Debug.Log("[Flow] " + message); }
    void Err(string message) { Debug.LogError("[Flow] SETUP: " + message); }

    [ContextMenu("Reset Progress (lock Play again)")]
    void ResetProgress()
    {
        PlayerPrefs.DeleteKey(ProgressKey);
        completed = false;
        RefreshMainButtons();
    }
}