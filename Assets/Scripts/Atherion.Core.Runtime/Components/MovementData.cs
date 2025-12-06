using Unity.Entities;

namespace Atherion.Core.Runtime
{
    /// <summary>
    /// Component storing movement speed for an entity.
    /// Data-only struct following ECS principles.
    /// </summary>
    public struct MovementData : IComponentData
    {
        public float Speed;
    }
}
