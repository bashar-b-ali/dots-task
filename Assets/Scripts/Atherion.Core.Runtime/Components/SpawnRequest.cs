using Unity.Entities;

namespace Atherion.Core.Runtime
{
    /// <summary>
    /// Component representing a pending spawn request.
    /// Used by the SpawnerSystem to batch spawn entities.
    /// </summary>
    public struct SpawnRequest : IComponentData
    {
        public Entity Prefab;
        public int Count;
        public float SpawnAreaSize;
        public float MovementSpeed;
        public bool HasSpawned;
    }
}
