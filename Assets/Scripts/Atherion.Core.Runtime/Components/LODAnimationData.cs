using Unity.Entities;

namespace Atherion.Core.Runtime
{
    /// <summary>
    /// Component for LOD-based animation optimization.
    /// Entities with this component will have their animation rate adjusted based on distance from camera.
    /// </summary>
    public struct LODAnimationData : IComponentData
    {
        /// <summary>
        /// Current LOD level (0=full quality, 1=medium, 2=low, 3=static/no animation)
        /// </summary>
        public int CurrentLODLevel;

        /// <summary>
        /// Current animation frame index
        /// </summary>
        public int CurrentFrame;

        /// <summary>
        /// Total number of animation frames
        /// </summary>
        public int TotalFrames;

        /// <summary>
        /// Time since last animation frame change
        /// </summary>
        public float TimeSinceLastUpdate;

        /// <summary>
        /// Time interval between animation updates (based on LOD)
        /// </summary>
        public float UpdateInterval;

        /// <summary>
        /// Squared distance from camera (avoid sqrt calculation)
        /// </summary>
        public float DistanceSqFromCamera;

        /// <summary>
        /// Whether this entity is visible (inside frustum)
        /// </summary>
        public bool IsVisible;

        /// <summary>
        /// Whether animation is enabled for this entity
        /// </summary>
        public bool AnimationEnabled;
    }

    /// <summary>
    /// Tag component to mark entities that use LOD animation system.
    /// Add this to enable LOD-based animation optimization.
    /// </summary>
    public struct LODAnimationTag : IComponentData
    {
    }
}
