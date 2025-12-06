using Unity.Entities;
using Unity.Mathematics;

namespace Atherion.Core.Runtime
{
    /// <summary>
    /// Component for random wandering movement behavior.
    /// Stores current target position and movement bounds.
    /// </summary>
    public struct RandomMovementData : IComponentData
    {
        public float3 TargetPosition;
        public float3 BoundsMin;
        public float3 BoundsMax;
        public float TargetReachedThreshold;
        public Unity.Mathematics.Random RandomGenerator;
    }
}
