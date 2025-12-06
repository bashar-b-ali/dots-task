using Unity.Burst;
using Unity.Entities;
using Atherion.Core.Runtime;

namespace Atherion.Swarm.Systems
{
    /// <summary>
    /// System that updates animation time for all animated swarm entities.
    /// Animation time is passed to shaders via MaterialPropertyComponent for GPU-based animation.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(RandomMovementSystem))]
    public partial struct AnimationSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<AnimationData>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float deltaTime = SystemAPI.Time.DeltaTime;
            float elapsedTime = (float)SystemAPI.Time.ElapsedTime;

            new UpdateAnimationJob
            {
                DeltaTime = deltaTime,
                ElapsedTime = elapsedTime
            }.ScheduleParallel();
        }

        /// <summary>
        /// Burst-compiled job to update animation time for all entities.
        /// </summary>
        [BurstCompile]
        public partial struct UpdateAnimationJob : IJobEntity
        {
            public float DeltaTime;
            public float ElapsedTime;

            public void Execute(ref AnimationData animData)
            {
                // Update animation time with offset for variation
                float time = (ElapsedTime + animData.TimeOffset) * animData.AnimationSpeed;

                // Keep time normalized for looping (0-1 range)
                animData.AnimationTime = time - Unity.Mathematics.math.floor(time);
            }
        }
    }
}
