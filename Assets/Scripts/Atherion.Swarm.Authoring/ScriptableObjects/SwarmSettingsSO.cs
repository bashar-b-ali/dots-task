using UnityEngine;

namespace Atherion.Swarm.Authoring
{
    /// <summary>
    /// ScriptableObject containing all configurable parameters for the swarm simulation.
    /// Allows tweaking settings from the Unity Editor without modifying code.
    /// </summary>
    [CreateAssetMenu(fileName = "SwarmSettings", menuName = "Atherion/Swarm Settings", order = 1)]
    public class SwarmSettingsSO : ScriptableObject
    {
        [Header("Entity Configuration")]
        [Tooltip("The number of entities to spawn in the simulation")]
        [Min(1)]
        public int EntityCount = 10000;

        [Tooltip("The base movement speed for all entities (units per second)")]
        [Min(0.1f)]
        public float MovementSpeed = 5f;

        [Header("Spawn Configuration")]
        [Tooltip("The size of the spawn area (radius from center)")]
        [Min(1f)]
        public float SpawnAreaSize = 100f;

        [Tooltip("Reference to the entity prefab (Authoring GameObject)")]
        public GameObject EntityPrefab;

        [Header("Movement Behavior")]
        [Tooltip("Distance threshold to consider target reached")]
        [Min(0.1f)]
        public float TargetReachedThreshold = 1f;

        [Tooltip("Minimum height for random movement")]
        public float MinHeight = 0f;

        [Tooltip("Maximum height for random movement")]
        public float MaxHeight = 0f;
    }
}
