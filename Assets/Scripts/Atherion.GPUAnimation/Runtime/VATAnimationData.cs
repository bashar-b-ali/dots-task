using Unity.Entities;
using Unity.Mathematics;

namespace Atherion.GPUAnimation
{
    /// <summary>
    /// Component for entities using VAT (Vertex Animation Texture) animation.
    /// The animation runs entirely on GPU via the shader - this just provides per-entity settings.
    /// </summary>
    public struct VATAnimationData : IComponentData
    {
        /// <summary>
        /// Time offset to desynchronize animations between entities.
        /// </summary>
        public float TimeOffset;

        /// <summary>
        /// Animation playback speed multiplier.
        /// </summary>
        public float AnimationSpeed;

        /// <summary>
        /// Index into the VAT asset array (if multiple animations are supported).
        /// </summary>
        public int AnimationIndex;
    }

    /// <summary>
    /// Tag component to identify entities using VAT animation.
    /// </summary>
    public struct VATAnimationTag : IComponentData { }

    /// <summary>
    /// Shared component containing the VAT material reference.
    /// All entities with the same VAT animation share this material.
    /// </summary>
    public struct VATMaterialReference : ISharedComponentData, System.IEquatable<VATMaterialReference>
    {
        /// <summary>
        /// Index into the VAT material array managed by VATAnimationManager.
        /// </summary>
        public int MaterialIndex;

        public bool Equals(VATMaterialReference other)
        {
            return MaterialIndex == other.MaterialIndex;
        }

        public override int GetHashCode()
        {
            return MaterialIndex;
        }
    }
}
