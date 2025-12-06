using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Atherion.Core.Runtime;

namespace Atherion.Swarm.Systems
{
    /// <summary>
    /// System that monitors performance and adjusts settings to maintain target FPS.
    /// Works with PerformanceSettings singleton to dynamically adjust quality.
    /// </summary>
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial struct AdaptivePerformanceSystem : ISystem
    {
        private float _fpsAccumulator;
        private int _frameCount;
        private float _timeSinceLastUpdate;
        private float _currentFPS;
        private float _updateInterval;
        private float _targetFPS;

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<PerformanceSettings>();

            _updateInterval = 0.5f; // Update FPS calculation every 0.5 seconds
            _targetFPS = 60f;
            _fpsAccumulator = 0f;
            _frameCount = 0;
            _timeSinceLastUpdate = 0f;
            _currentFPS = 60f;
        }

        public void OnUpdate(ref SystemState state)
        {
            float deltaTime = SystemAPI.Time.DeltaTime;

            // Accumulate frame data
            _fpsAccumulator += deltaTime;
            _frameCount++;
            _timeSinceLastUpdate += deltaTime;

            // Update FPS calculation periodically
            if (_timeSinceLastUpdate >= _updateInterval)
            {
                _currentFPS = _frameCount / _fpsAccumulator;

                // Reset accumulators
                _fpsAccumulator = 0f;
                _frameCount = 0;
                _timeSinceLastUpdate = 0f;

                // Get and update performance settings
                var perfSettings = SystemAPI.GetSingletonRW<PerformanceSettings>();

                if (perfSettings.ValueRO.AdaptivePerformance)
                {
                    // Calculate performance multiplier based on current FPS vs target
                    float fpsRatio = _currentFPS / _targetFPS;

                    // Smooth adjustment (don't change too drastically)
                    float targetMultiplier;

                    if (fpsRatio >= 1.0f)
                    {
                        // FPS is at or above target - can increase quality
                        targetMultiplier = math.min(1.0f, perfSettings.ValueRO.PerformanceMultiplier + 0.1f);
                    }
                    else if (fpsRatio >= 0.9f)
                    {
                        // FPS is slightly below target - maintain current
                        targetMultiplier = perfSettings.ValueRO.PerformanceMultiplier;
                    }
                    else if (fpsRatio >= 0.75f)
                    {
                        // FPS is moderately below target - reduce quality slightly
                        targetMultiplier = math.max(0.5f, perfSettings.ValueRO.PerformanceMultiplier - 0.1f);
                    }
                    else
                    {
                        // FPS is significantly below target - reduce quality more
                        targetMultiplier = math.max(0.25f, perfSettings.ValueRO.PerformanceMultiplier - 0.2f);
                    }

                    // Apply smoothed multiplier
                    perfSettings.ValueRW.PerformanceMultiplier = math.lerp(
                        perfSettings.ValueRO.PerformanceMultiplier,
                        targetMultiplier,
                        0.3f
                    );
                }
            }
        }
    }
}
