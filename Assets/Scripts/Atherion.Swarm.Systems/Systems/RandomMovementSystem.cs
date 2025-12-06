using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Atherion.Core.Runtime;

namespace Atherion.Swarm.Systems
{
    /// <summary>
    /// System that handles random wandering movement for all swarm entities.
    /// Uses Burst compilation for maximum performance.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct RandomMovementSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SwarmEntityTag>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float deltaTime = SystemAPI.Time.DeltaTime;

            new RandomMovementJob
            {
                DeltaTime = deltaTime
            }.ScheduleParallel();
        }

        /// <summary>
        /// Burst-compiled parallel job for entity movement.
        /// Uses IJobEntity for efficient iteration over entities.
        /// </summary>
        [BurstCompile]
        public partial struct RandomMovementJob : IJobEntity
        {
            public float DeltaTime;

            public void Execute(
                ref LocalTransform transform,
                ref RandomMovementData randomData,
                in MovementData movementData,
                in SwarmEntityTag tag)
            {
                float3 currentPosition = transform.Position;
                float3 targetPosition = randomData.TargetPosition;

                // Calculate direction to target
                float3 direction = targetPosition - currentPosition;
                float distanceToTarget = math.length(direction);

                // Check if we reached the target
                if (distanceToTarget < randomData.TargetReachedThreshold)
                {
                    // Generate new random target within bounds
                    randomData.TargetPosition = new float3(
                        randomData.RandomGenerator.NextFloat(randomData.BoundsMin.x, randomData.BoundsMax.x),
                        randomData.RandomGenerator.NextFloat(randomData.BoundsMin.y, randomData.BoundsMax.y),
                        randomData.RandomGenerator.NextFloat(randomData.BoundsMin.z, randomData.BoundsMax.z)
                    );
                    targetPosition = randomData.TargetPosition;
                    direction = targetPosition - currentPosition;
                    distanceToTarget = math.length(direction);
                }

                // Move towards target
                if (distanceToTarget > 0.001f)
                {
                    float3 normalizedDirection = direction / distanceToTarget;
                    float moveDistance = movementData.Speed * DeltaTime;

                    // Don't overshoot the target
                    if (moveDistance > distanceToTarget)
                    {
                        moveDistance = distanceToTarget;
                    }

                    float3 newPosition = currentPosition + normalizedDirection * moveDistance;
                    transform.Position = newPosition;

                    // Rotate to face movement direction (only on XZ plane)
                    if (math.lengthsq(new float2(normalizedDirection.x, normalizedDirection.z)) > 0.001f)
                    {
                        float angle = math.atan2(normalizedDirection.x, normalizedDirection.z);
                        transform.Rotation = quaternion.RotateY(angle);
                    }
                }
            }
        }
    }
}
