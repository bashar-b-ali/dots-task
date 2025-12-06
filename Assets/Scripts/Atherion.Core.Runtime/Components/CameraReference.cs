using Unity.Entities;
using Unity.Mathematics;

namespace Atherion.Core.Runtime
{
    /// <summary>
    /// Singleton component that holds camera data for ECS systems.
    /// Updated every frame by a MonoBehaviour bridge.
    /// </summary>
    public struct CameraReference : IComponentData
    {
        /// <summary>
        /// Camera world position
        /// </summary>
        public float3 Position;

        /// <summary>
        /// Camera forward direction
        /// </summary>
        public float3 Forward;

        /// <summary>
        /// Camera field of view in degrees
        /// </summary>
        public float FieldOfView;

        /// <summary>
        /// Camera far clip plane distance
        /// </summary>
        public float FarClipPlane;

        /// <summary>
        /// Camera aspect ratio
        /// </summary>
        public float AspectRatio;
    }

    /// <summary>
    /// Singleton component for performance settings accessible by ECS systems.
    /// </summary>
    public struct PerformanceSettings : IComponentData
    {
        // LOD Distances (squared to avoid sqrt)
        public float LOD0_DistanceSq;
        public float LOD1_DistanceSq;
        public float LOD2_DistanceSq;
        public float LOD3_DistanceSq;

        // Animation intervals
        public float LOD0_Interval;
        public float LOD1_Interval;
        public float LOD2_Interval;

        // Settings
        public bool EnableLODAnimation;
        public bool EnableFrustumCulling;
        public int MaxUpdatesPerFrame;
        public bool AdaptivePerformance;

        // Current performance multiplier (1.0 = normal, 0.5 = half updates)
        public float PerformanceMultiplier;
    }
}
