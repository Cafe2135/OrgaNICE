using UnityEngine;

public class LevelStartUI : MonoBehaviour
{
    public static bool IsShowingInstructions { get; private set; }

    [Header("UI Reference")]
    [SerializeField] private GameObject instructionsPanel;

    [Header("Camera / Look Scripts to Disable While Reading")]
    [Tooltip("Drag your Player/Camera look script (or CinemachineInputAxisController) here.")]
    [SerializeField] private Behaviour[] disableWhileReading;

    [Header("Options")]
    [SerializeField] private bool pauseTimeWhileReading = true;

    private void Awake()
    {
        IsShowingInstructions = true;
    }

    private void Start()
    {
        ShowInstructions();
    }

    private void Update()
    {
        if (IsShowingInstructions)
        {
            if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible)
                Cursor.visible = true;
        }
    }
    public void ShowInstructions()
    {
        IsShowingInstructions = true;

        if (instructionsPanel != null)
        {
            instructionsPanel.SetActive(true);
            instructionsPanel.transform.SetAsLastSibling();
        }

        SetLookComponentsEnabled(false);

        if (pauseTimeWhileReading)
            Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void StartLevel()
    {
        IsShowingInstructions = false;

        if (instructionsPanel != null)
            instructionsPanel.SetActive(false);

        SetLookComponentsEnabled(true);

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void SetLookComponentsEnabled(bool enabledState)
    {
        if (disableWhileReading == null) return;

        for (int i = 0; i < disableWhileReading.Length; i++)
        {
            if (disableWhileReading[i] != null)
            {
                disableWhileReading[i].enabled = enabledState;
            }
        }
    }

    private void OnDestroy()
    {
        IsShowingInstructions = false;
    }
}