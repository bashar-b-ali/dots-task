using UnityEngine;

namespace Atherion.Swarm.Authoring
{
    /// <summary>
    /// ScriptableObject for configuring performance optimization settings.
    /// Create via: Right-click > Create > Atherion > Performance Config
    /// </summary>
    [CreateAssetMenu(fileName = "PerformanceConfig", menuName = "Atherion/Performance Config", order = 2)]
    public class PerformanceConfigSO : ScriptableObject
    {
        [Header("Target Performance")]
        [Tooltip("Target FPS to maintain. System will auto-adjust if FPS drops below this.")]
        [Range(30, 144)]
        public int TargetFPS = 60;

        [Tooltip("Enable adaptive performance (auto-adjusts quality based on FPS)")]
        public bool EnableAdaptivePerformance = true;

        [Header("LOD Animation Settings")]
        [Tooltip("Enable LOD-based animation (reduces animation updates for distant entities)")]
        public bool EnableLODAnimation = true;

        [Tooltip("Distance for full animation quality (30 fps animation)")]
        public float LOD0_Distance = 50f;

        [Tooltip("Distance for medium animation quality (15 fps animation)")]
        public float LOD1_Distance = 100f;

        [Tooltip("Distance for low animation quality (5 fps animation)")]
        public float LOD2_Distance = 200f;

        [Tooltip("Beyond this distance, entities use static pose (no animation)")]
        public float LOD3_StaticDistance = 300f;

        [Header("Animation Frame Rates")]
        [Tooltip("Animation updates per second for LOD0 (closest)")]
        [Range(15, 60)]
        public int LOD0_AnimationFPS = 30;

        [Tooltip("Animation updates per second for LOD1")]
        [Range(5, 30)]
        public int LOD1_AnimationFPS = 15;

        [Tooltip("Animation updates per second for LOD2")]
        [Range(1, 15)]
        public int LOD2_AnimationFPS = 5;

        [Header("Culling")]
        [Tooltip("Enable frustum culling for animation updates")]
        public bool EnableFrustumCulling = true;

        [Tooltip("Extra margin for frustum culling (prevents popping)")]
        public float FrustumCullingMargin = 10f;

        [Header("Batching")]
        [Tooltip("Maximum entities to update animation per frame (0 = unlimited)")]
        public int MaxAnimationUpdatesPerFrame = 1000;

        [Tooltip("Spread animation updates across multiple frames")]
        public bool SpreadUpdatesAcrossFrames = true;

        [Header("Debug")]
        [Tooltip("Show LOD debug visualization in Scene view")]
        public bool ShowLODDebug = false;

        [Tooltip("Log performance stats to console")]
        public bool LogPerformanceStats = false;

        /// <summary>
        /// Gets the LOD level based on distance from camera.
        /// </summary>
        /// <param name="distance">Distance from camera</param>
        /// <returns>LOD level: 0=full, 1=medium, 2=low, 3=static</returns>
        public int GetLODLevel(float distance)
        {
            if (distance <= LOD0_Distance) return 0;
            if (distance <= LOD1_Distance) return 1;
            if (distance <= LOD2_Distance) return 2;
            if (distance <= LOD3_StaticDistance) return 3;
            return 3; // Static for very far
        }

        /// <summary>
        /// Gets the animation update interval for a LOD level.
        /// </summary>
        /// <param name="lodLevel">LOD level (0-3)</param>
        /// <returns>Time between animation updates in seconds</returns>
        public float GetAnimationInterval(int lodLevel)
        {
            switch (lodLevel)
            {
                case 0: return 1f / LOD0_AnimationFPS;
                case 1: return 1f / LOD1_AnimationFPS;
                case 2: return 1f / LOD2_AnimationFPS;
                default: return float.MaxValue; // Static - no updates
            }
        }
    }
}
