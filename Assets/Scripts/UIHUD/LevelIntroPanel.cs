using UnityEngine;
using UnityEngine.UI;

public class LevelIntroPanel : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("The root panel GameObject containing the level instructions.")]
    [SerializeField] private GameObject introPanel;

    [Tooltip("The button the player clicks to close the panel.")]
    [SerializeField] private Button closeButton;

    [Header("Behavior Settings")]
    [Tooltip("Pauses gameplay while the player reads the instructions.")]
    [SerializeField] private bool pauseGameWhileOpen = true;

    [Tooltip("If checked, remembers dismissal across game restarts using PlayerPrefs. Leave unchecked while testing in Editor.")]
    [SerializeField] private bool rememberAcrossRestarts = false;
    [SerializeField] private string levelPrefKey = "Level1_IntroDismissed";

    public static bool IsIntroOpen { get; private set; } = false;
    private bool isDismissed = false;

    void Awake()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(ClosePanel);
            closeButton.onClick.AddListener(ClosePanel);
        }
    }

    void Start()
    {
        // If persistent saving is enabled and the player already closed this before, destroy immediately
        if (rememberAcrossRestarts && PlayerPrefs.GetInt(levelPrefKey, 0) == 1)
        {
            DismissForever(restoreGameplayState: false);
            return;
        }

        ShowPanel();
    }

    private void ShowPanel()
    {
        if (isDismissed || introPanel == null) return;

        introPanel.SetActive(true);
        IsIntroOpen = true;

        if (pauseGameWhileOpen)
        {
            Time.timeScale = 0f;
        }

        // Unlock cursor so the player can click the close button
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ClosePanel()
    {
        if (isDismissed) return;

        if (rememberAcrossRestarts)
        {
            PlayerPrefs.SetInt(levelPrefKey, 1);
            PlayerPrefs.Save();
        }

        DismissForever(restoreGameplayState: true);
    }

    private void DismissForever(bool restoreGameplayState)
    {
        isDismissed = true;
        IsIntroOpen = false;

        if (restoreGameplayState)
        {
            if (pauseGameWhileOpen)
            {
                Time.timeScale = 1f;
            }

            // Re-lock cursor for first-person gameplay
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Destroy the panel GameObject so it is permanently gone from the scene
        if (introPanel != null)
        {
            Destroy(introPanel);
            introPanel = null;
        }
    }

    void OnDestroy()
    {
        // Safety fallback in case the scene unloads while paused
        if (IsIntroOpen)
        {
            IsIntroOpen = false;
            Time.timeScale = 1f;
        }
    }
}