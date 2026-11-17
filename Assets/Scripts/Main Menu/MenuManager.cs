using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Main menu: short intro, a Learn button and a Play button.
/// Play stays locked until the player has finished the tutorial once (remembered between sessions).
/// Learn opens the tutorial panel. Play starts the 3-round game. When the game ends the menu comes back.
/// Put this script on its own object, NOT on the main menu panel (the panel is switched on and off).
/// </summary>
public class MenuManager : MonoBehaviour
{
    [Header("Panels")]
    public GameObject mainMenuPanel;
    [Tooltip("The score HUD. Hidden in the menus and the tutorial, shown while playing.")]
    public GameObject hudRoot;

    [Header("Main menu UI")]
    public TMP_Text introText;
    [TextArea(3, 8)]
    public string introMessage =
        "Welcome to the Desert Archery Range!\n" +
        "Learn how to hold the bow, load an arrow and aim. " +
        "Then play 3 rounds of 6 targets. Your accuracy decides how hard the next round gets.";
    public TMP_Text statusText;
    public Button learnButton;
    public Button playButton;

    [TextArea(1, 3)] public string lockedMessage = "Play is locked.\nPress Learn and finish the training first.";
    [TextArea(1, 3)] public string unlockedMessage = "Training complete! You can press Play now.";

    [Header("References")]
    public TutorialManager tutorial;
    public RoundManager roundManager;

    [Header("Progress")]
    [Tooltip("Remember between app launches that the training was completed")]
    public bool rememberProgress = true;
    [Tooltip("For testing: forget the saved progress every time the scene starts (Play locked again)")]
    public bool resetProgressOnStart = false;
    [Tooltip("How long the final results stay on screen before the menu comes back")]
    public float debriefSeconds = 10f;

    const string ProgressKey = "TutorialCompleted";
    bool completed;

    void Awake()
    {
        // the menu decides when the game starts, not the RoundManager
        if (roundManager != null) roundManager.autoStart = false;

        if (learnButton != null) learnButton.onClick.AddListener(OnLearnClicked);
        if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);

        if (mainMenuPanel == null) Debug.LogError("[Menu] 'Main Menu Panel' is empty");
        if (learnButton == null) Debug.LogError("[Menu] 'Learn Button' is empty");
        if (playButton == null) Debug.LogError("[Menu] 'Play Button' is empty");
        if (tutorial == null) Debug.LogError("[Menu] 'Tutorial' is empty");
        if (roundManager == null) Debug.LogError("[Menu] 'Round Manager' is empty");
    }

    void OnEnable()
    {
        if (tutorial != null)
        {
            tutorial.Completed += HandleTutorialCompleted;
            tutorial.Exited += ShowMainMenu;
        }
        GameEvents.OnSessionComplete += HandleSessionComplete;
    }

    void OnDisable()
    {
        if (tutorial != null)
        {
            tutorial.Completed -= HandleTutorialCompleted;
            tutorial.Exited -= ShowMainMenu;
        }
        GameEvents.OnSessionComplete -= HandleSessionComplete;
    }

    void Start()
    {
        if (resetProgressOnStart) PlayerPrefs.DeleteKey(ProgressKey);
        completed = rememberProgress && PlayerPrefs.GetInt(ProgressKey, 0) == 1;
        Debug.Log($"[Menu] Training completed before: {completed}");
        ShowMainMenu();
    }

    // ---------- screens ----------

    void ShowMainMenu()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (hudRoot != null) hudRoot.SetActive(false);

        if (introText != null && !string.IsNullOrEmpty(introMessage)) introText.text = introMessage;
        RefreshButtons();
    }

    void RefreshButtons()
    {
        if (playButton != null) playButton.interactable = completed;
        if (statusText != null) statusText.text = completed ? unlockedMessage : lockedMessage;
    }

    // ---------- buttons ----------

    void OnLearnClicked()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (hudRoot != null) hudRoot.SetActive(false);
        tutorial.Begin(completed);
    }

    void OnPlayClicked()
    {
        if (!completed) return;   // locked until the training is done
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (hudRoot != null) hudRoot.SetActive(true);
        roundManager.StartSession();
    }

    // ---------- events ----------

    void HandleTutorialCompleted()
    {
        completed = true;
        if (rememberProgress)
        {
            PlayerPrefs.SetInt(ProgressKey, 1);
            PlayerPrefs.Save();
        }
        // the menu is refreshed when the player presses Back in the tutorial
    }

    void HandleSessionComplete()
    {
        StartCoroutine(BackToMenuAfterResults());
    }

    IEnumerator BackToMenuAfterResults()
    {
        yield return new WaitForSeconds(debriefSeconds);
        ShowMainMenu();
    }

    [ContextMenu("Reset Progress (lock Play again)")]
    void ResetProgress()
    {
        PlayerPrefs.DeleteKey(ProgressKey);
        completed = false;
        RefreshButtons();
    }
}