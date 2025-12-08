using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using System;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum GameState
{
    Start,
    InProgress,
    End
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Game Settings")]
    [Tooltip("Default game time in seconds (2 minutes = 120 seconds)")]
    [SerializeField] private float defaultGameTime = 120f;

    [Header("Game Status (Read-Only)")]
    [Tooltip("Current game state")]
    [SerializeField] private GameState displayCurrentState = GameState.Start;
    
    [Tooltip("Current timer in seconds")]
    [SerializeField] private float displayCurrentTime = 0f;
    
    [Tooltip("Formatted timer string (MM:SS)")]
    [SerializeField] private string displayTimerString = "02:00";
    
    [Tooltip("Current score")]
    [SerializeField] private int displayScore = 0;
    
    [Tooltip("Items collected / Total items")]
    [SerializeField] private string displayItemsProgress = "0 / 0";
    
    [Tooltip("Current Time.timeScale")]
    [SerializeField] private float displayTimeScale = 0f;

#if UNITY_EDITOR
    [Header("Editor Tools")]
    [Tooltip("Test buttons (only visible in Editor)")]
    [SerializeField] private bool showEditorButtons = true;
#endif

    [Header("Unity Events")]
    [Tooltip("Called when game state changes")]
    public UnityEvent<GameState> OnGameStateChangedUnityEvent;
    
    [Tooltip("Called when score changes")]
    public UnityEvent<int> OnScoreChangedUnityEvent;
    
    [Tooltip("Called when timer changes (receives formatted time string)")]
    public UnityEvent<string> OnTimerChangedUnityEvent;
    
    [Tooltip("Called when items are collected (collected count, total count)")]
    public UnityEvent<int, int> OnItemsCollectedChangedUnityEvent;
    
    [Tooltip("Called when game starts")]
    public UnityEvent OnGameStartedUnityEvent;
    
    [Tooltip("Called when game ends")]
    public UnityEvent OnGameEndedUnityEvent;
    
    [Tooltip("Called when all items are collected")]
    public UnityEvent OnAllItemsCollectedUnityEvent;

    // C# Events (for code-based subscriptions)
    public event Action<GameState> OnGameStateChanged;
    public event Action<int> OnScoreChanged;
    public event Action<string> OnTimerChanged;
    public event Action<int, int> OnItemsCollectedChanged; // (collected, total)

    private GameState currentState = GameState.Start;
    private float currentTime;
    private int score = 0;
    private int totalPickupItems = 0;
    private int collectedItems = 0;

    public GameState CurrentState => currentState;
    public int Score => score;
    public string TimerString => FormatTime(currentTime);
    public int TotalItems => totalPickupItems;
    public int CollectedItems => collectedItems;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Start()
    {
        InitializeGame();
    }

    private void Update()
    {
        // Update display fields for Inspector
        UpdateDisplayFields();
        
        if (currentState == GameState.InProgress)
        {
            currentTime -= Time.deltaTime;
            
            if (currentTime <= 0f)
            {
                currentTime = 0f;
                EndGame();
            }

            OnTimerChanged?.Invoke(FormatTime(currentTime));
            OnTimerChangedUnityEvent?.Invoke(FormatTime(currentTime));
        }
    }

    private void UpdateDisplayFields()
    {
        displayCurrentState = currentState;
        displayCurrentTime = currentTime;
        displayTimerString = FormatTime(currentTime);
        displayScore = score;
        displayItemsProgress = $"{collectedItems} / {totalPickupItems}";
        displayTimeScale = Time.timeScale;
    }

    [ContextMenu("Start Game")]
    public void StartGame()
    {
        if (currentState == GameState.Start)
        {
            // Count pickup items before starting (in case items were added/removed)
            CountPickupItems();
            
            currentState = GameState.InProgress;
            currentTime = defaultGameTime;
            score = 0;
            collectedItems = 0;
            
            OnGameStateChanged?.Invoke(currentState);
            OnScoreChanged?.Invoke(score);
            OnTimerChanged?.Invoke(FormatTime(currentTime));
            OnItemsCollectedChanged?.Invoke(collectedItems, totalPickupItems);
            
            // Unity Events
            OnGameStateChangedUnityEvent?.Invoke(currentState);
            OnScoreChangedUnityEvent?.Invoke(score);
            OnTimerChangedUnityEvent?.Invoke(FormatTime(currentTime));
            OnItemsCollectedChangedUnityEvent?.Invoke(collectedItems, totalPickupItems);
            OnGameStartedUnityEvent?.Invoke();
            
            UpdateDisplayFields();
            Debug.Log($"Game Started! Total items to collect: {totalPickupItems}");
            
            // Set time scale after all operations
            Time.timeScale = 1f;
        }
    }

    [ContextMenu("End Game")]
    public void EndGame()
    {
        if (currentState == GameState.InProgress)
        {
            currentState = GameState.End;
            
            OnGameStateChanged?.Invoke(currentState);
            
            // Unity Events
            OnGameStateChangedUnityEvent?.Invoke(currentState);
            OnGameEndedUnityEvent?.Invoke();
            
            UpdateDisplayFields();
            Debug.Log($"Game Ended! Final Score: {score}, Items Collected: {collectedItems}/{totalPickupItems}");
            
            // Set time scale after all operations
            Time.timeScale = 0f;
        }
    }

    [ContextMenu("Reset Game")]
    public void ResetGame()
    {
        // Reload the current scene
        // Set time scale to 1 before reloading so scene loads properly
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        
        // Note: The rest of the reset logic will happen in Start() after scene reloads
    }

    private void InitializeGame()
    {
        currentState = GameState.Start;
        currentTime = defaultGameTime;
        score = 0;
        collectedItems = 0;
        
        OnGameStateChanged?.Invoke(currentState);
        OnScoreChanged?.Invoke(score);
        OnTimerChanged?.Invoke(FormatTime(currentTime));
        OnItemsCollectedChanged?.Invoke(collectedItems, totalPickupItems);
        
        // Unity Events
        OnGameStateChangedUnityEvent?.Invoke(currentState);
        OnScoreChangedUnityEvent?.Invoke(score);
        OnTimerChangedUnityEvent?.Invoke(FormatTime(currentTime));
        OnItemsCollectedChangedUnityEvent?.Invoke(collectedItems, totalPickupItems);
        
        UpdateDisplayFields();
        
        // Set time scale after all operations
        Time.timeScale = 0f;
    }

    public void AddScore(int points = 1)
    {
        if (currentState == GameState.InProgress)
        {
            score += points;
            OnScoreChanged?.Invoke(score);
            OnScoreChangedUnityEvent?.Invoke(score);
            UpdateDisplayFields();
            Debug.Log($"Score: {score}");
        }
    }

    public void OnItemCollected()
    {
        if (currentState == GameState.InProgress)
        {
            collectedItems++;
            OnItemsCollectedChanged?.Invoke(collectedItems, totalPickupItems);
            OnItemsCollectedChangedUnityEvent?.Invoke(collectedItems, totalPickupItems);
            UpdateDisplayFields();
            Debug.Log($"Item collected! {collectedItems}/{totalPickupItems}");

            // Check if all items are collected
            if (collectedItems >= totalPickupItems)
            {
                OnAllItemsCollectedUnityEvent?.Invoke();
                Debug.Log("All items collected! Game ending...");
                EndGame();
            }
        }
    }

    private void CountPickupItems()
    {
        // Find all PickupItem components in the scene
        PickupItem[] items = FindObjectsByType<PickupItem>(FindObjectsSortMode.None);
        totalPickupItems = items.Length;
        collectedItems = 0;
        
        Debug.Log($"Found {totalPickupItems} pickup items in the scene.");
        OnItemsCollectedChanged?.Invoke(collectedItems, totalPickupItems);
        OnItemsCollectedChangedUnityEvent?.Invoke(collectedItems, totalPickupItems);
        UpdateDisplayFields();
    }

    private string FormatTime(float timeInSeconds)
    {
        int minutes = Mathf.FloorToInt(timeInSeconds / 60f);
        int seconds = Mathf.FloorToInt(timeInSeconds % 60f);
        return string.Format("{0:00}:{1:00}", minutes, seconds);
    }
}

