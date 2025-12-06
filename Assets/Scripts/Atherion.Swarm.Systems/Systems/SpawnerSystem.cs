using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Atherion.Core.Runtime;

namespace Atherion.Swarm.Systems
{
    /// <summary>
    /// System responsible for spawning swarm entities based on SpawnRequest components.
    /// Runs once at startup to instantiate all entities.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial struct SpawnerSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SpawnRequest>();
        }

        public void OnUpdate(ref SystemState state)
        {
            // Use frame count as base seed for deterministic spawning
            uint baseSeed = (uint)SystemAPI.Time.ElapsedTime.GetHashCode() + 1;

            foreach (var (spawnRequest, entity) in SystemAPI.Query<RefRW<SpawnRequest>>().WithEntityAccess())
            {
                if (spawnRequest.ValueRO.HasSpawned)
                    continue;

                var prefab = spawnRequest.ValueRO.Prefab;
                int count = spawnRequest.ValueRO.Count;
                float areaSize = spawnRequest.ValueRO.SpawnAreaSize;
                float speed = spawnRequest.ValueRO.MovementSpeed;

                // Create a random generator for spawning
                var random = new Unity.Mathematics.Random(baseSeed);

                // Batch spawn entities for better performance
                var entities = new NativeArray<Entity>(count, Allocator.Temp);
                state.EntityManager.Instantiate(prefab, entities);

                // Initialize each spawned entity
                for (int i = 0; i < count; i++)
                {
                    var spawnedEntity = entities[i];

                    // Generate random spawn position
                    float3 spawnPosition = new float3(
                        random.NextFloat(-areaSize, areaSize),
                        0f,
                        random.NextFloat(-areaSize, areaSize)
                    );

                    // Set initial transform
                    state.EntityManager.SetComponentData(spawnedEntity, LocalTransform.FromPosition(spawnPosition));

                    // Set movement data
                    state.EntityManager.SetComponentData(spawnedEntity, new MovementData
                    {
                        Speed = speed
                    });

                    // Create individual random generator for each entity (unique seeds)
                    var entityRandom = new Unity.Mathematics.Random((uint)(baseSeed + i + 1));

                    // Generate initial target
                    float3 initialTarget = new float3(
                        entityRandom.NextFloat(-areaSize, areaSize),
                        0f,
                        entityRandom.NextFloat(-areaSize, areaSize)
                    );

                    // Set random movement data
                    state.EntityManager.SetComponentData(spawnedEntity, new RandomMovementData
                    {
                        TargetPosition = initialTarget,
                        BoundsMin = new float3(-areaSize, 0f, -areaSize),
                        BoundsMax = new float3(areaSize, 0f, areaSize),
                        TargetReachedThreshold = 1f,
                        RandomGenerator = entityRandom
                    });
                }

                entities.Dispose();

                // Mark as spawned
                spawnRequest.ValueRW.HasSpawned = true;
            }
        }
    }
}
