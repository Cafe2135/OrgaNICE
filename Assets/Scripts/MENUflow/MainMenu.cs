using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [System.Serializable]
    public class LevelSlotUI
    {
        public string sceneName = "Level1";
        public Button levelButton;
        public GameObject lockIcon;
        [Tooltip("Assign the 3 star Images inside this level's small bottom box (left to right).")]
        public Image[] starIcons = new Image[3];
    }

    [Header("UI Panels")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject levelSelectPanel;

    [Header("2x2 Level Slots (Levels 1 to 4)")]
    [SerializeField] private LevelSlotUI[] levelSlots = new LevelSlotUI[4];

    [Header("Star Visuals")]
    [Tooltip("Optional: Sprite shown for earned stars. Leave empty to tint existing star Images instead.")]
    [SerializeField] private Sprite filledStarSprite;
    [Tooltip("Optional: Sprite shown for unearned stars.")]
    [SerializeField] private Sprite emptyStarSprite;
    [SerializeField] private Color earnedStarColor = Color.white;
    [SerializeField] private Color unearnedStarColor = new Color(0.2f, 0.2f, 0.2f, 0.35f);
    [Tooltip("If checked, unearned stars are hidden completely instead of dimmed.")]
    [SerializeField] private bool hideUnearnedStars = false;

    void Awake()
    {
        ShowMainPanel();
    }

    public void ShowMainPanel()
    {
        if (mainPanel != null) mainPanel.SetActive(true);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);
    }

    public void ShowLevelSelectPanel()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(true);
        RefreshLevelSlots();
    }

    // Alias kept so any existing Play button wired to ShowPlayPanel() works without re-binding
    public void ShowPlayPanel()
    {
        ShowLevelSelectPanel();
    }

    public void RefreshLevelSlots()
    {
        for (int i = 0; i < levelSlots.Length; i++)
        {
            int levelNumber = i + 1;
            LevelSlotUI slot = levelSlots[i];
            if (slot == null) continue;

            bool unlocked = LevelProgress.IsLevelUnlocked(levelNumber);
            int starsEarned = LevelProgress.GetLevelStars(levelNumber);

            if (slot.levelButton != null)
            {
                slot.levelButton.interactable = unlocked;
            }

            if (slot.lockIcon != null)
            {
                slot.lockIcon.SetActive(!unlocked);
            }

            if (slot.starIcons != null)
            {
                for (int s = 0; s < slot.starIcons.Length; s++)
                {
                    Image starImg = slot.starIcons[s];
                    if (starImg == null) continue;

                    bool isEarned = unlocked && (s < starsEarned);

                    if (hideUnearnedStars)
                    {
                        starImg.gameObject.SetActive(isEarned);
                    }
                    else
                    {
                        starImg.gameObject.SetActive(true);

                        if (filledStarSprite != null && emptyStarSprite != null)
                        {
                            starImg.sprite = isEarned ? filledStarSprite : emptyStarSprite;
                            starImg.color = Color.white;
                        }
                        else
                        {
                            starImg.color = isEarned ? earnedStarColor : unearnedStarColor;
                        }
                    }
                }
            }
        }
    }

    public void LoadLevel(int levelNumber)
    {
        int index = levelNumber - 1;
        if (index < 0 || index >= levelSlots.Length) return;
        if (!LevelProgress.IsLevelUnlocked(levelNumber)) return;

        LoadScene(levelSlots[index].sceneName);
    }

    public void LoadLevel1() => LoadLevel(1);
    public void LoadLevel2() => LoadLevel(2);
    public void LoadLevel3() => LoadLevel(3);
    public void LoadLevel4() => LoadLevel(4);

    private void LoadScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName)) return;
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    [ContextMenu("Reset Level Progress")]
    private void DebugResetProgress()
    {
        LevelProgress.ResetAllProgress();
        RefreshLevelSlots();
        Debug.Log("[MainMenu] Reset all level unlocks and stars.");
    }

    [ContextMenu("Unlock All Levels (Test)")]
    private void DebugUnlockAll()
    {
        for (int i = 1; i <= 4; i++)
        {
            LevelProgress.CompleteLevel(i, 3);
        }
        RefreshLevelSlots();
        Debug.Log("[MainMenu] Unlocked all levels with 3 stars.");
    }
}