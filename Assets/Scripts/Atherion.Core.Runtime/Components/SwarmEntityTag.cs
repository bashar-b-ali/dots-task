using Unity.Entities;

namespace Atherion.Core.Runtime
{
    /// <summary>
    /// Tag component to identify entities that are part of the swarm.
    /// Zero-size component for efficient querying.
    /// </summary>
    public struct SwarmEntityTag : IComponentData
    {
    }
}
