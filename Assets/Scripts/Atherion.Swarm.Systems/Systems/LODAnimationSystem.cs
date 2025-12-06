using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Atherion.Core.Runtime;

namespace Atherion.Swarm.Systems
{
    /// <summary>
    /// High-performance LOD-based animation system.
    /// Adjusts animation update rate based on distance from camera.
    /// Entities far from camera animate slower or not at all, saving performance.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(RandomMovementSystem))]
    public partial struct LODAnimationSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            // Require both LODAnimationData and performance settings to run
            state.RequireForUpdate<LODAnimationData>();
            state.RequireForUpdate<PerformanceSettings>();
            state.RequireForUpdate<CameraReference>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Get singleton data
            var cameraRef = SystemAPI.GetSingleton<CameraReference>();
            var perfSettings = SystemAPI.GetSingleton<PerformanceSettings>();

            float deltaTime = SystemAPI.Time.DeltaTime;

            // Schedule the LOD update job
            new UpdateLODAnimationJob
            {
                CameraPosition = cameraRef.Position,
                DeltaTime = deltaTime,
                LOD0_DistanceSq = perfSettings.LOD0_DistanceSq,
                LOD1_DistanceSq = perfSettings.LOD1_DistanceSq,
                LOD2_DistanceSq = perfSettings.LOD2_DistanceSq,
                LOD3_DistanceSq = perfSettings.LOD3_DistanceSq,
                LOD0_Interval = perfSettings.LOD0_Interval,
                LOD1_Interval = perfSettings.LOD1_Interval,
                LOD2_Interval = perfSettings.LOD2_Interval,
                EnableLOD = perfSettings.EnableLODAnimation,
                PerformanceMultiplier = perfSettings.PerformanceMultiplier
            }.ScheduleParallel();
        }

        /// <summary>
        /// Burst-compiled job that updates LOD levels and animation frames.
        /// Runs in parallel across all entities for maximum performance.
        /// </summary>
        [BurstCompile]
        public partial struct UpdateLODAnimationJob : IJobEntity
        {
            [ReadOnly] public float3 CameraPosition;
            [ReadOnly] public float DeltaTime;

            // LOD distance thresholds (squared)
            [ReadOnly] public float LOD0_DistanceSq;
            [ReadOnly] public float LOD1_DistanceSq;
            [ReadOnly] public float LOD2_DistanceSq;
            [ReadOnly] public float LOD3_DistanceSq;

            // Animation intervals per LOD
            [ReadOnly] public float LOD0_Interval;
            [ReadOnly] public float LOD1_Interval;
            [ReadOnly] public float LOD2_Interval;

            [ReadOnly] public bool EnableLOD;
            [ReadOnly] public float PerformanceMultiplier;

            public void Execute(ref LODAnimationData lodData, in LocalTransform transform)
            {
                if (!lodData.AnimationEnabled || lodData.TotalFrames <= 1)
                    return;

                // Calculate squared distance (avoid expensive sqrt)
                float3 toCamera = CameraPosition - transform.Position;
                float distanceSq = math.lengthsq(toCamera);
                lodData.DistanceSqFromCamera = distanceSq;

                // Determine LOD level based on distance
                int newLODLevel;
                float interval;

                if (!EnableLOD || distanceSq <= LOD0_DistanceSq)
                {
                    newLODLevel = 0;
                    interval = LOD0_Interval;
                }
                else if (distanceSq <= LOD1_DistanceSq)
                {
                    newLODLevel = 1;
                    interval = LOD1_Interval;
                }
                else if (distanceSq <= LOD2_DistanceSq)
                {
                    newLODLevel = 2;
                    interval = LOD2_Interval;
                }
                else
                {
                    newLODLevel = 3;
                    interval = float.MaxValue; // Static - no updates
                }

                lodData.CurrentLODLevel = newLODLevel;

                // Apply performance multiplier (from adaptive system)
                interval *= (2f - PerformanceMultiplier); // Lower multiplier = longer intervals

                lodData.UpdateInterval = interval;

                // Update animation time
                lodData.TimeSinceLastUpdate += DeltaTime;

                // Check if it's time to advance the frame
                if (lodData.TimeSinceLastUpdate >= interval && newLODLevel < 3)
                {
                    lodData.TimeSinceLastUpdate = 0f;
                    lodData.CurrentFrame = (lodData.CurrentFrame + 1) % lodData.TotalFrames;
                }
            }
        }
    }
}
