using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class EnemySpawnInfo
{
    public GameObject enemyPrefab;
    public Vector3 spawnPosition;
    public Vector3 spawnRotation;
    public float spawnDelay = 0f;
}

[System.Serializable]
public class RailCheckpoints
{
    [Header("Checkpoint Info")]
    public string checkpointName = "Checkpoint";
    public int knotIndex;  // Knot 인덱스 (splinePosition 대신 사용)

    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public bool stopAtCheckpoint = false;

    [Header("Combat Settings")]
    public bool isCombatZone = false;
    public List<EnemySpawnInfo> enemiesToSpawn = new List<EnemySpawnInfo>();  // int -> List로 변경

    [Header("Camera Settings")]
    public bool useCameraPosition = false;
    public Vector3 cameraOffset = Vector3.zero;
    public Vector3 cameraRotation = Vector3.zero;

    public RailCheckpoints()
    {
    }

    public RailCheckpoints(int knot)
    {
        knotIndex = knot;
    }
}