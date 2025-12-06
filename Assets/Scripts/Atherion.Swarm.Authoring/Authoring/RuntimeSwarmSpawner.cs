using UnityEngine;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Unity.Rendering;
using Atherion.Core.Runtime;
using System.Collections.Generic;

namespace Atherion.Swarm.Authoring
{
    /// <summary>
    /// Runtime spawner that creates entities without needing SubScene baking.
    /// This is an alternative approach that works directly in Play mode.
    /// Place this on a GameObject in the main scene (NOT in a SubScene).
    /// </summary>
    public class RuntimeSwarmSpawner : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Reference to the SwarmSettings ScriptableObject")]
        public SwarmSettingsSO Settings;

        [Header("Rendering")]
        [Tooltip("Material to use for entities (must support GPU instancing)")]
        public Material EntityMaterial;

        [Tooltip("Mesh to use for entities (leave empty to auto-extract from EntityModel)")]
        public Mesh EntityMesh;

        [Tooltip("Optional: FBX model to extract mesh from (e.g., Walking.fbx)")]
        public GameObject EntityModel;

        [Tooltip("Animation clip to use (auto-detected from EntityModel if not set)")]
        public AnimationClip AnimationClip;

        [Header("Entity Scale")]
        [Tooltip("Scale factor for spawned entities")]
        public float EntityScale = 1f;

        [Header("Animation")]
        [Tooltip("Enable frame-based animation (cycles through baked mesh frames)")]
        public bool EnableAnimation = true;

        [Tooltip("Number of animation frames to bake")]
        [Range(4, 60)]
        public int AnimationFrames = 30;

        [Tooltip("Base animation speed")]
        public float AnimationSpeed = 1f;

        [Tooltip("Randomize animation offsets to prevent synchronized movement")]
        public bool RandomizeAnimationOffset = true;

        private bool _hasSpawned = false;
        private Mesh[] _animationMeshFrames;
        private GameObject _modelInstance;

        private void Start()
        {
            if (_hasSpawned) return;

            if (Settings == null)
            {
                Debug.LogError("RuntimeSwarmSpawner: Settings is not assigned!");
                return;
            }

            // Try to extract mesh from model if not directly assigned
            if (EntityMesh == null && EntityModel != null)
            {
                if (EnableAnimation)
                {
                    _animationMeshFrames = BakeAnimationFrames(EntityModel);
                    if (_animationMeshFrames != null && _animationMeshFrames.Length > 0)
                    {
                        EntityMesh = _animationMeshFrames[0];
                    }
                }
                else
                {
                    EntityMesh = ExtractMeshFromModel(EntityModel);
                }
            }

            if (EntityMesh == null)
            {
                Debug.LogError("RuntimeSwarmSpawner: No mesh available! Assign EntityMesh or EntityModel.");
                return;
            }

            SpawnEntities();
            _hasSpawned = true;

            // Start animation coroutine if we have multiple frames
            if (EnableAnimation && _animationMeshFrames != null && _animationMeshFrames.Length > 1)
            {
                StartCoroutine(AnimateMeshFrames());
            }
        }

        /// <summary>
        /// Bakes animation frames from an animated model.
        /// </summary>
        private Mesh[] BakeAnimationFrames(GameObject model)
        {
            // Instantiate the model to sample animation
            _modelInstance = Instantiate(model);
            _modelInstance.name = "AnimationBaker_Temp";
            _modelInstance.hideFlags = HideFlags.HideInHierarchy;

            var skinnedMesh = _modelInstance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skinnedMesh == null)
            {
                Debug.LogError("No SkinnedMeshRenderer found on model for animation baking!");
                Destroy(_modelInstance);
                return null;
            }

            // Find animation clip
            AnimationClip clip = AnimationClip;
            if (clip == null)
            {
                // Try to get clip from Animator
                var animator = _modelInstance.GetComponent<Animator>();
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    var clips = animator.runtimeAnimatorController.animationClips;
                    if (clips.Length > 0)
                    {
                        clip = clips[0];
                        Debug.Log($"Auto-detected animation clip: {clip.name}");
                    }
                }

                // Try to get clip from Animation component
                if (clip == null)
                {
                    var animation = _modelInstance.GetComponent<Animation>();
                    if (animation != null && animation.clip != null)
                    {
                        clip = animation.clip;
                    }
                }
            }

            if (clip == null)
            {
                Debug.LogWarning("No animation clip found! Using static mesh.");
                Mesh staticMesh = new Mesh();
                staticMesh.name = "StaticBakedMesh";
                skinnedMesh.BakeMesh(staticMesh);
                Destroy(_modelInstance);
                return new Mesh[] { staticMesh };
            }

            Debug.Log($"Baking {AnimationFrames} frames from animation '{clip.name}' (length: {clip.length}s)");

            // Bake mesh at each frame
            List<Mesh> frames = new List<Mesh>();
            float clipLength = clip.length;

            for (int i = 0; i < AnimationFrames; i++)
            {
                float normalizedTime = (float)i / AnimationFrames;
                float sampleTime = normalizedTime * clipLength;

                // Sample the animation at this time
                clip.SampleAnimation(_modelInstance, sampleTime);

                // Bake the mesh
                Mesh frameMesh = new Mesh();
                frameMesh.name = $"AnimFrame_{i}";
                skinnedMesh.BakeMesh(frameMesh);
                frames.Add(frameMesh);
            }

            // Hide the model instance (keep it for potential re-baking)
            _modelInstance.SetActive(false);

            Debug.Log($"Successfully baked {frames.Count} animation frames!");
            return frames.ToArray();
        }

        /// <summary>
        /// Extracts mesh from a model GameObject (supports SkinnedMeshRenderer and MeshFilter).
        /// </summary>
        private Mesh ExtractMeshFromModel(GameObject model)
        {
            // Try SkinnedMeshRenderer first (for animated models like Mixamo)
            var skinnedMesh = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skinnedMesh != null && skinnedMesh.sharedMesh != null)
            {
                Debug.Log($"Extracted mesh '{skinnedMesh.sharedMesh.name}' from SkinnedMeshRenderer");

                // For skinned meshes, we bake the mesh in its current pose
                Mesh bakedMesh = new Mesh();
                bakedMesh.name = skinnedMesh.sharedMesh.name + "_Baked";
                skinnedMesh.BakeMesh(bakedMesh);
                return bakedMesh;
            }

            // Try MeshFilter
            var meshFilter = model.GetComponentInChildren<MeshFilter>();
            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                Debug.Log($"Extracted mesh '{meshFilter.sharedMesh.name}' from MeshFilter");
                return meshFilter.sharedMesh;
            }

            Debug.LogWarning($"Could not extract mesh from model '{model.name}'");
            return null;
        }

        private void SpawnEntities()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null)
            {
                Debug.LogError("No default World found!");
                return;
            }

            var entityManager = world.EntityManager;

            // Build component type list
            var componentTypes = new Unity.Collections.NativeList<ComponentType>(Unity.Collections.Allocator.Temp);
            componentTypes.Add(typeof(LocalTransform));
            componentTypes.Add(typeof(LocalToWorld));
            componentTypes.Add(typeof(SwarmEntityTag));
            componentTypes.Add(typeof(MovementData));
            componentTypes.Add(typeof(RandomMovementData));

            if (EnableAnimation)
            {
                componentTypes.Add(typeof(AnimationData));
            }

            // Create entity archetype
            var archetype = entityManager.CreateArchetype(componentTypes.AsArray());
            componentTypes.Dispose();

            int count = Settings.EntityCount;
            float areaSize = Settings.SpawnAreaSize;
            float speed = Settings.MovementSpeed;

            Debug.Log($"Spawning {count} entities with mesh '{EntityMesh.name}'...");

            // Create entities in batch
            var entities = entityManager.CreateEntity(archetype, count, Unity.Collections.Allocator.Temp);

            uint baseSeed = (uint)System.DateTime.Now.Ticks;

            for (int i = 0; i < count; i++)
            {
                var entity = entities[i];

                // Create unique random generator for each entity
                var random = new Unity.Mathematics.Random(baseSeed + (uint)i + 1);

                // Random spawn position
                float3 spawnPosition = new float3(
                    random.NextFloat(-areaSize, areaSize),
                    0f,
                    random.NextFloat(-areaSize, areaSize)
                );

                // Random initial target
                float3 initialTarget = new float3(
                    random.NextFloat(-areaSize, areaSize),
                    0f,
                    random.NextFloat(-areaSize, areaSize)
                );

                // Random initial rotation
                float initialRotation = random.NextFloat(0f, math.PI * 2f);

                entityManager.SetComponentData(entity, new LocalTransform
                {
                    Position = spawnPosition,
                    Rotation = quaternion.RotateY(initialRotation),
                    Scale = EntityScale
                });

                entityManager.SetComponentData(entity, new MovementData
                {
                    Speed = speed
                });

                entityManager.SetComponentData(entity, new RandomMovementData
                {
                    TargetPosition = initialTarget,
                    BoundsMin = new float3(-areaSize, Settings.MinHeight, -areaSize),
                    BoundsMax = new float3(areaSize, Settings.MaxHeight, areaSize),
                    TargetReachedThreshold = Settings.TargetReachedThreshold,
                    RandomGenerator = random
                });

                // Set animation data if enabled
                if (EnableAnimation)
                {
                    entityManager.SetComponentData(entity, new AnimationData
                    {
                        AnimationTime = 0f,
                        AnimationSpeed = AnimationSpeed,
                        TimeOffset = RandomizeAnimationOffset ? random.NextFloat(0f, 10f) : 0f
                    });
                }
            }

            // Add rendering components if mesh and material are assigned
            if (EntityMesh != null && EntityMaterial != null)
            {
                // Ensure material has GPU instancing enabled
                if (!EntityMaterial.enableInstancing)
                {
                    Debug.LogWarning("Material does not have GPU Instancing enabled. Enabling it now.");
                    EntityMaterial.enableInstancing = true;
                }

                var renderMeshDescription = new RenderMeshDescription(
                    shadowCastingMode: UnityEngine.Rendering.ShadowCastingMode.Off,
                    receiveShadows: false
                );

                var renderMeshArray = new RenderMeshArray(
                    new Material[] { EntityMaterial },
                    new Mesh[] { EntityMesh }
                );

                var materialMeshInfo = MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0);

                for (int i = 0; i < count; i++)
                {
                    RenderMeshUtility.AddComponents(
                        entities[i],
                        entityManager,
                        renderMeshDescription,
                        renderMeshArray,
                        materialMeshInfo
                    );
                }
            }
            else
            {
                Debug.LogWarning("EntityMesh or EntityMaterial not assigned - entities will be invisible!");
            }

            entities.Dispose();

            Debug.Log($"Successfully spawned {count} entities!");
        }

        /// <summary>
        /// Coroutine that cycles through animation mesh frames for all entities.
        /// This updates the shared mesh in the RenderMeshArray which affects all entities.
        /// </summary>
        private System.Collections.IEnumerator AnimateMeshFrames()
        {
            if (_animationMeshFrames == null || _animationMeshFrames.Length <= 1)
                yield break;

            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null)
                yield break;

            var entityManager = world.EntityManager;
            var query = entityManager.CreateEntityQuery(typeof(SwarmEntityTag), typeof(MaterialMeshInfo));

            int frameCount = _animationMeshFrames.Length;
            float frameDuration = 1f / (frameCount * AnimationSpeed);
            int currentFrame = 0;

            Debug.Log($"Starting mesh frame animation: {frameCount} frames, {frameDuration}s per frame");

            // Pre-create all RenderMeshArrays for each frame
            var renderMeshArrays = new RenderMeshArray[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                renderMeshArrays[i] = new RenderMeshArray(
                    new Material[] { EntityMaterial },
                    new Mesh[] { _animationMeshFrames[i] }
                );
            }

            while (true)
            {
                // Get all entities with MaterialMeshInfo
                var entities = query.ToEntityArray(Unity.Collections.Allocator.Temp);

                if (entities.Length > 0)
                {
                    // Update the mesh for all entities by updating their RenderMeshArray
                    var currentMesh = _animationMeshFrames[currentFrame];
                    var currentRenderMeshArray = renderMeshArrays[currentFrame];

                    for (int i = 0; i < entities.Length; i++)
                    {
                        var entity = entities[i];

                        // Check if entity has RenderMeshArray component
                        if (entityManager.HasComponent<RenderMeshArray>(entity))
                        {
                            entityManager.SetSharedComponentManaged(entity, currentRenderMeshArray);
                        }
                    }
                }

                entities.Dispose();

                // Move to next frame
                currentFrame = (currentFrame + 1) % frameCount;

                yield return new WaitForSeconds(frameDuration);
            }
        }

        private void OnDestroy()
        {
            // Clean up the temporary model instance
            if (_modelInstance != null)
            {
                Destroy(_modelInstance);
            }

            // Clean up baked meshes
            if (_animationMeshFrames != null)
            {
                foreach (var mesh in _animationMeshFrames)
                {
                    if (mesh != null)
                    {
                        Destroy(mesh);
                    }
                }
            }
        }
    }
}
