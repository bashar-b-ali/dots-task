using UnityEngine;
using Unity.Entities;
using Atherion.Core.Runtime;

namespace Atherion.Swarm.Authoring
{
    /// <summary>
    /// Authoring component for the swarm spawner.
    /// Place this on a GameObject in the scene to trigger entity spawning.
    /// </summary>
    public class SwarmSpawnerAuthoring : MonoBehaviour
    {
        [Tooltip("Reference to the SwarmSettings ScriptableObject")]
        public SwarmSettingsSO Settings;
    }

    /// <summary>
    /// Baker for SwarmSpawnerAuthoring.
    /// Converts settings from ScriptableObject to ECS SpawnRequest component.
    /// </summary>
    public class SwarmSpawnerBaker : Baker<SwarmSpawnerAuthoring>
    {
        public override void Bake(SwarmSpawnerAuthoring authoring)
        {
            if (authoring.Settings == null)
            {
                Debug.LogError("SwarmSpawnerAuthoring: Settings is not assigned!");
                return;
            }

            if (authoring.Settings.EntityPrefab == null)
            {
                Debug.LogError("SwarmSpawnerAuthoring: EntityPrefab is not assigned in settings!");
                return;
            }

            var entity = GetEntity(TransformUsageFlags.None);
            var prefabEntity = GetEntity(authoring.Settings.EntityPrefab, TransformUsageFlags.Dynamic);

            AddComponent(entity, new SpawnRequest
            {
                Prefab = prefabEntity,
                Count = authoring.Settings.EntityCount,
                SpawnAreaSize = authoring.Settings.SpawnAreaSize,
                MovementSpeed = authoring.Settings.MovementSpeed,
                HasSpawned = false
            });
        }
    }
}
