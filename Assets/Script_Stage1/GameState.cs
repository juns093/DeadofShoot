using UnityEngine;
using System;

public enum GameState
{
    Moving,      // 레일 이동 중
    Combat,      // 전투 중 (정지)
    Cutscene,    // 컷신
    Paused,      // 일시정지
    GameOver     // 게임 오버
}

public class GameStateManager : MonoBehaviour
{
    public static GameStateManager Instance { get; private set; }
    
    [SerializeField] private GameState currentState = GameState.Moving;
    
    // 이벤트
    public static event Action<GameState, GameState> OnStateChanged;
    public static event Action OnCombatStart;
    public static event Action OnCombatEnd;
    public static event Action OnGameOver;
    
    public GameState CurrentState => currentState;
    
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        
        Instance = this;
    }
    
    public void ChangeState(GameState newState)
    {
        if (currentState == newState) return;
        
        GameState oldState = currentState;
        currentState = newState;
        
        Debug.Log($"Game State: {oldState} -> {newState}");
        
        OnStateChanged?.Invoke(oldState, newState);
        
        // 특정 상태 이벤트 발생
        switch (newState)
        {
            case GameState.Combat:
                OnCombatStart?.Invoke();
                break;
            case GameState.Moving:
                if (oldState == GameState.Combat)
                    OnCombatEnd?.Invoke();
                break;
            case GameState.GameOver:
                OnGameOver?.Invoke();
                break;
        }
    }
    
    public bool CanShoot()
    {
        return currentState == GameState.Combat || currentState == GameState.Moving;
    }
    
    public bool CanMove()
    {
        return currentState == GameState.Moving;
    }
}