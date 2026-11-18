using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Home and Settings buttons that sit at the bottom of every menu.
/// Make one "BottomBar" with two buttons, add this script, and copy it into each menu panel.
/// </summary>
public class CommonButtons : MonoBehaviour
{
    public Button homeButton;
    public Button settingsButton;
    [Tooltip("Tick this on the main menu, where a Home button makes no sense")]
    public bool hideHomeButton = false;

    void Awake()
    {
        if (homeButton != null)
        {
            homeButton.onClick.AddListener(() => GameEvents.OnHomePressed?.Invoke());
            if (hideHomeButton) homeButton.gameObject.SetActive(false);
        }
        if (settingsButton != null)
            settingsButton.onClick.AddListener(() => GameEvents.OnSettingsPressed?.Invoke());
    }
}