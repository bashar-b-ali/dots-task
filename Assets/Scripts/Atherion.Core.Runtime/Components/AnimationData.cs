using Unity.Entities;

namespace Atherion.Core.Runtime
{
    /// <summary>
    /// Component storing animation state for GPU-driven animation.
    /// Used with vertex animation texture (VAT) shaders.
    /// </summary>
    public struct AnimationData : IComponentData
    {
        /// <summary>
        /// Current animation time (normalized 0-1 for looping animations).
        /// </summary>
        public float AnimationTime;

        /// <summary>
        /// Animation playback speed multiplier.
        /// </summary>
        public float AnimationSpeed;

        /// <summary>
        /// Random offset to desynchronize animations across entities.
        /// </summary>
        public float TimeOffset;
    }
}
