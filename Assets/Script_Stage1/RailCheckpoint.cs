using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class RailCheckpoint
{
    [Header("Checkpoint Info")]
    public string checkpointName = "Checkpoint";
    public int knotIndex;  // Knot 인덱스

    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public bool stopAtCheckpoint = false;

    [Header("Combat Settings")]
    public bool isCombatZone = false;
    public List<EnemySpawnInfo> enemiesToSpawn = new List<EnemySpawnInfo>();

    [Header("Camera Settings")]
    public bool useCameraPosition = false;
    public Vector3 cameraOffset = Vector3.zero;
    public Vector3 cameraRotation = Vector3.zero;
    
    [Header("Camera Timing")]
    [Tooltip("이동 진행률(0~1) 중 언제 카메라 회전을 시작할지. 0 = 이동 시작과 동시, 0.5 = 이동 절반 지점, 1 = 도착 직전")]
    [Range(0f, 1f)]
    public float cameraStartProgress = 0f;
    
    [Tooltip("카메라 회전이 진행되는 시간(초). 이동 시간과 별개로 설정 가능")]
    public float cameraTransitionDuration = 1f;

    public RailCheckpoint()
    {
    }

    public RailCheckpoint(int knot)
    {
        knotIndex = knot;
    }
}