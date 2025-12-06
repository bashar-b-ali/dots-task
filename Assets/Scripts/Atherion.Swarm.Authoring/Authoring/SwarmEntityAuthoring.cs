using UnityEngine;
using Unity.Entities;
using Atherion.Core.Runtime;

namespace Atherion.Swarm.Authoring
{
    /// <summary>
    /// Authoring component for swarm entities.
    /// Attach to the prefab GameObject that will be converted to an entity.
    /// </summary>
    public class SwarmEntityAuthoring : MonoBehaviour
    {
        [Tooltip("Movement speed (can be overridden by spawner)")]
        public float DefaultSpeed = 5f;
    }

    /// <summary>
    /// Baker for SwarmEntityAuthoring.
    /// Converts the authoring component to ECS components during baking.
    /// </summary>
    public class SwarmEntityBaker : Baker<SwarmEntityAuthoring>
    {
        public override void Bake(SwarmEntityAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.Dynamic);

            AddComponent(entity, new SwarmEntityTag());
            AddComponent(entity, new MovementData
            {
                Speed = authoring.DefaultSpeed
            });
            AddComponent(entity, new RandomMovementData
            {
                TargetPosition = default,
                BoundsMin = default,
                BoundsMax = default,
                TargetReachedThreshold = 1f,
                RandomGenerator = default
            });
        }
    }
}
