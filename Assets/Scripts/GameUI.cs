using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GameUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("Text component to display the timer (format: 02:00)")]
    [SerializeField] private TextMeshProUGUI timerText;

    [Tooltip("Text component to display the score")]
    [SerializeField] private TextMeshProUGUI scoreText;

    [Tooltip("Alternative: Use Unity UI Text instead of TextMeshProUGUI")]
    [SerializeField] private Text timerTextLegacy;

    [Tooltip("Alternative: Use Unity UI Text instead of TextMeshProUGUI")]
    [SerializeField] private Text scoreTextLegacy;

    [Header("Game State UI")]
    [Tooltip("UI panel shown when game is in Start state")]
    [SerializeField] private GameObject startPanel;

    [Tooltip("UI panel shown when game is in Progress")]
    [SerializeField] private GameObject inProgressPanel;

    [Tooltip("UI panel shown when game has Ended")]
    [SerializeField] private GameObject endPanel;

    private void Start()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("GameManager instance not found! Make sure a GameManager exists in the scene.");
            return;
        }

        // Subscribe to events
        GameManager.Instance.OnTimerChanged += UpdateTimer;
        GameManager.Instance.OnScoreChanged += UpdateScore;
        GameManager.Instance.OnGameStateChanged += UpdateGameState;

        // Initialize UI
        UpdateTimer(GameManager.Instance.TimerString);
        UpdateScore(GameManager.Instance.Score);
        UpdateGameState(GameManager.Instance.CurrentState);
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnTimerChanged -= UpdateTimer;
            GameManager.Instance.OnScoreChanged -= UpdateScore;
            GameManager.Instance.OnGameStateChanged -= UpdateGameState;
        }
    }

    private void UpdateTimer(string timeString)
    {
        string displayText = timeString;
        
        // If game is ended, show "Your Remaining Time"
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.End)
        {
            displayText = $"Your Remaining Time: {timeString}";
        }
        
        if (timerText != null)
        {
            timerText.text = displayText;
        }
        else if (timerTextLegacy != null)
        {
            timerTextLegacy.text = displayText;
        }
    }

    private void UpdateScore(int newScore)
    {
        string displayText = $"Score: {newScore}";
        
        // If game is ended, show "Your Score"
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.End)
        {
            displayText = $"Your Score: {newScore}";
        }
        
        if (scoreText != null)
        {
            scoreText.text = displayText;
        }
        else if (scoreTextLegacy != null)
        {
            scoreTextLegacy.text = displayText;
        }
    }

    private void UpdateGameState(GameState newState)
    {
        // Update panel visibility based on game state
        if (startPanel != null)
        {
            startPanel.SetActive(newState == GameState.Start);
        }

        if (inProgressPanel != null)
        {
            inProgressPanel.SetActive(newState == GameState.InProgress);
        }

        if (endPanel != null)
        {
            endPanel.SetActive(newState == GameState.End);
        }

        // Update timer and score text when state changes to End
        if (newState == GameState.End && GameManager.Instance != null)
        {
            UpdateTimer(GameManager.Instance.TimerString);
            UpdateScore(GameManager.Instance.Score);
        }
    }

    // Public methods that can be called from UI buttons
    public void OnStartButtonClicked()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartGame();
        }
    }

    public void OnResetButtonClicked()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetGame();
        }
    }
}

