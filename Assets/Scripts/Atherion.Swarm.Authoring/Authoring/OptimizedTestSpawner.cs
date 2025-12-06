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
    /// Optimized spawner with LOD-based animation support.
    /// Uses the LODAnimationSystem for distance-based animation optimization.
    /// This version maintains 60+ FPS even with thousands of entities.
    /// </summary>
    public class OptimizedTestSpawner : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Reference to the SwarmSettings ScriptableObject")]
        public SwarmSettingsSO Settings;

        [Header("Model Setup - Just drag your FBX here!")]
        [Tooltip("Any FBX model or prefab - mesh and all materials will be auto-extracted")]
        public GameObject ModelPrefab;

        [Tooltip("Optional: Manually assign animation clip if auto-detection fails")]
        public AnimationClip ManualAnimationClip;

        [Header("Performance")]
        [Tooltip("Reference to PerformanceBridge (auto-finds if not set)")]
        public PerformanceBridge PerformanceBridge;

        [Header("Entity Settings")]
        [Tooltip("Scale factor for spawned entities")]
        public float EntityScale = 1f;

        [Header("Animation")]
        [Tooltip("Enable LOD-based animation optimization")]
        public bool EnableLODAnimation = true;

        [Tooltip("Number of animation frames to bake")]
        [Range(4, 60)]
        public int AnimationFrames = 30;

        [Tooltip("Animation playback speed")]
        public float AnimationSpeed = 1f;

        [Tooltip("Randomize animation start times")]
        public bool RandomizeAnimationOffset = true;

        [Header("Debug")]
        [Tooltip("Show debug logs")]
        public bool DebugMode = true;

        private bool _hasSpawned = false;
        private Mesh[] _animationMeshFrames;
        private Material[] _extractedMaterials;
        private Mesh _extractedMesh;
        private GameObject _modelInstance;

        private void Start()
        {
            if (_hasSpawned) return;

            if (Settings == null)
            {
                Debug.LogError("OptimizedTestSpawner: Settings is not assigned!");
                return;
            }

            if (ModelPrefab == null)
            {
                Debug.LogError("OptimizedTestSpawner: ModelPrefab is not assigned!");
                return;
            }

            // Find PerformanceBridge if not set
            if (PerformanceBridge == null)
            {
                PerformanceBridge = FindFirstObjectByType<PerformanceBridge>();
            }

            // Extract everything from the model
            ExtractFromModel();

            if (_extractedMesh == null)
            {
                Debug.LogError("OptimizedTestSpawner: Could not extract mesh from model!");
                return;
            }

            if (_extractedMaterials == null || _extractedMaterials.Length == 0)
            {
                Debug.LogError("OptimizedTestSpawner: Could not extract materials from model!");
                return;
            }

            SpawnEntities();
            _hasSpawned = true;

            // Pass animation data to PerformanceBridge
            if (PerformanceBridge != null && _animationMeshFrames != null)
            {
                PerformanceBridge.SetAnimationData(_animationMeshFrames, _extractedMaterials);
            }
            else if (_animationMeshFrames != null && _animationMeshFrames.Length > 1)
            {
                Debug.LogWarning("OptimizedTestSpawner: No PerformanceBridge found! LOD animation will not work. Add PerformanceBridge to your scene.");
            }
        }

        private void ExtractFromModel()
        {
            _modelInstance = Instantiate(ModelPrefab);
            _modelInstance.name = "OptimizedTestSpawner_TempModel";
            _modelInstance.transform.position = Vector3.zero;
            _modelInstance.transform.rotation = Quaternion.identity;
            _modelInstance.SetActive(true);

            var skinnedRenderers = _modelInstance.GetComponentsInChildren<SkinnedMeshRenderer>();

            if (skinnedRenderers.Length > 0)
            {
                if (DebugMode) Debug.Log($"Found {skinnedRenderers.Length} SkinnedMeshRenderer(s)");

                SkinnedMeshRenderer primaryRenderer = null;
                int maxVertices = 0;

                foreach (var smr in skinnedRenderers)
                {
                    if (smr.sharedMesh != null && smr.sharedMesh.vertexCount > maxVertices)
                    {
                        maxVertices = smr.sharedMesh.vertexCount;
                        primaryRenderer = smr;
                    }
                }

                if (primaryRenderer == null)
                {
                    Debug.LogError("No valid SkinnedMeshRenderer found!");
                    return;
                }

                _extractedMaterials = ExtractMaterials(primaryRenderer.sharedMaterials);

                if (EnableLODAnimation)
                {
                    _animationMeshFrames = BakeAnimationFrames(primaryRenderer);
                    if (_animationMeshFrames != null && _animationMeshFrames.Length > 0)
                    {
                        _extractedMesh = _animationMeshFrames[0];
                    }
                }
                else
                {
                    _extractedMesh = BakeStaticMesh(primaryRenderer);
                }

                _modelInstance.SetActive(false);
                return;
            }

            // Fallback for static meshes
            var meshFilter = _modelInstance.GetComponentInChildren<MeshFilter>();
            var meshRenderer = _modelInstance.GetComponentInChildren<MeshRenderer>();

            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                _extractedMesh = meshFilter.sharedMesh;
                if (meshRenderer != null)
                {
                    _extractedMaterials = ExtractMaterials(meshRenderer.sharedMaterials);
                }
            }

            if (!EnableLODAnimation || _animationMeshFrames == null)
            {
                Destroy(_modelInstance);
                _modelInstance = null;
            }
        }

        private Material[] ExtractMaterials(Material[] sourceMaterials)
        {
            List<Material> materials = new List<Material>();

            foreach (var sourceMat in sourceMaterials)
            {
                if (sourceMat != null)
                {
                    Material mat = new Material(sourceMat);
                    mat.name = sourceMat.name + "_Instance";
                    mat.enableInstancing = true;
                    mat.renderQueue = sourceMat.renderQueue;

                    string[] textureProps = { "_MainTex", "_BaseMap", "_BumpMap", "_NormalMap",
                                             "_MetallicGlossMap", "_SpecGlossMap", "_OcclusionMap",
                                             "_EmissionMap", "_DetailAlbedoMap", "_DetailNormalMap" };

                    foreach (var prop in textureProps)
                    {
                        if (sourceMat.HasProperty(prop))
                        {
                            Texture tex = sourceMat.GetTexture(prop);
                            if (tex != null)
                            {
                                mat.SetTexture(prop, tex);
                                mat.SetTextureScale(prop, sourceMat.GetTextureScale(prop));
                                mat.SetTextureOffset(prop, sourceMat.GetTextureOffset(prop));
                            }
                        }
                    }

                    materials.Add(mat);
                }
            }

            if (materials.Count == 0)
            {
                materials.Add(CreateDefaultMaterial());
            }

            return materials.ToArray();
        }

        private Material CreateDefaultMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = new Material(shader);
            mat.name = "DefaultMaterial";
            mat.color = new Color(0.8f, 0.6f, 0.4f);
            mat.enableInstancing = true;
            return mat;
        }

        private Mesh BakeStaticMesh(SkinnedMeshRenderer smr)
        {
            Mesh mesh = new Mesh();
            mesh.name = "BakedStaticMesh";
            smr.BakeMesh(mesh, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh[] BakeAnimationFrames(SkinnedMeshRenderer smr)
        {
            AnimationClip clip = FindAnimationClip();

            if (clip == null)
            {
                Debug.LogWarning("No animation clip found - using static pose.");
                return new Mesh[] { BakeStaticMesh(smr) };
            }

            if (DebugMode) Debug.Log($"Baking {AnimationFrames} frames from '{clip.name}'");

            _modelInstance.SetActive(true);

            Transform modelTransform = _modelInstance.transform;
            Transform rootBone = smr.rootBone ?? smr.transform.parent;

            Vector3 initialModelPos = modelTransform.position;
            Quaternion initialModelRot = modelTransform.rotation;
            Vector3 initialRootPos = rootBone != null ? rootBone.localPosition : Vector3.zero;

            List<Mesh> frames = new List<Mesh>();
            float clipLength = clip.length;

            var animator = _modelInstance.GetComponent<Animator>();
            if (animator != null) animator.enabled = false;

            for (int i = 0; i < AnimationFrames; i++)
            {
                float normalizedTime = (float)i / AnimationFrames;
                float sampleTime = normalizedTime * clipLength;

                modelTransform.position = initialModelPos;
                modelTransform.rotation = initialModelRot;

                clip.SampleAnimation(_modelInstance, sampleTime);

                if (rootBone != null)
                {
                    Vector3 currentRootPos = rootBone.localPosition;
                    rootBone.localPosition = new Vector3(initialRootPos.x, currentRootPos.y, initialRootPos.z);
                }

                modelTransform.position = initialModelPos;
                modelTransform.rotation = initialModelRot;

                smr.forceMatrixRecalculationPerRender = true;

                Mesh frameMesh = new Mesh();
                frameMesh.name = $"AnimFrame_{i}";
                smr.BakeMesh(frameMesh, true);
                frameMesh.RecalculateBounds();

                frames.Add(frameMesh);
            }

            _modelInstance.SetActive(false);

            if (DebugMode) Debug.Log($"Baked {frames.Count} animation frames!");
            return frames.ToArray();
        }

        private AnimationClip FindAnimationClip()
        {
            if (ManualAnimationClip != null) return ManualAnimationClip;
            if (_modelInstance == null) return null;

            var animator = _modelInstance.GetComponent<Animator>() ?? _modelInstance.GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                var clips = animator.runtimeAnimatorController.animationClips;
                if (clips != null && clips.Length > 0) return clips[0];
            }

            var animation = _modelInstance.GetComponent<Animation>() ?? _modelInstance.GetComponentInChildren<Animation>();
            if (animation != null && animation.clip != null) return animation.clip;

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

            // Create archetype WITH LODAnimationData
            var archetype = entityManager.CreateArchetype(
                typeof(LocalTransform),
                typeof(LocalToWorld),
                typeof(SwarmEntityTag),
                typeof(MovementData),
                typeof(RandomMovementData),
                typeof(AnimationData),
                typeof(LODAnimationData),     // NEW: For LOD-based animation
                typeof(LODAnimationTag)        // NEW: Tag for LOD system
            );

            int count = Settings.EntityCount;
            float areaSize = Settings.SpawnAreaSize;
            float speed = Settings.MovementSpeed;

            if (DebugMode) Debug.Log($"Spawning {count} optimized entities with LOD animation...");

            var entities = entityManager.CreateEntity(archetype, count, Unity.Collections.Allocator.Temp);
            uint baseSeed = (uint)System.DateTime.Now.Ticks;

            int totalFrames = _animationMeshFrames?.Length ?? 1;

            for (int i = 0; i < count; i++)
            {
                var entity = entities[i];
                var random = new Unity.Mathematics.Random(baseSeed + (uint)i + 1);

                float3 spawnPos = new float3(
                    random.NextFloat(-areaSize, areaSize),
                    0f,
                    random.NextFloat(-areaSize, areaSize)
                );

                float3 targetPos = new float3(
                    random.NextFloat(-areaSize, areaSize),
                    0f,
                    random.NextFloat(-areaSize, areaSize)
                );

                float rotation = random.NextFloat(0f, math.PI * 2f);

                entityManager.SetComponentData(entity, new LocalTransform
                {
                    Position = spawnPos,
                    Rotation = quaternion.RotateY(rotation),
                    Scale = EntityScale
                });

                entityManager.SetComponentData(entity, new MovementData { Speed = speed });

                entityManager.SetComponentData(entity, new RandomMovementData
                {
                    TargetPosition = targetPos,
                    BoundsMin = new float3(-areaSize, Settings.MinHeight, -areaSize),
                    BoundsMax = new float3(areaSize, Settings.MaxHeight, areaSize),
                    TargetReachedThreshold = Settings.TargetReachedThreshold,
                    RandomGenerator = random
                });

                entityManager.SetComponentData(entity, new AnimationData
                {
                    AnimationTime = 0f,
                    AnimationSpeed = AnimationSpeed,
                    TimeOffset = RandomizeAnimationOffset ? random.NextFloat(0f, 10f) : 0f
                });

                // NEW: Set LOD animation data
                entityManager.SetComponentData(entity, new LODAnimationData
                {
                    CurrentLODLevel = 0,
                    CurrentFrame = RandomizeAnimationOffset ? random.NextInt(0, totalFrames) : 0,
                    TotalFrames = totalFrames,
                    TimeSinceLastUpdate = random.NextFloat(0f, 0.033f), // Stagger updates
                    UpdateInterval = 0.033f,
                    DistanceSqFromCamera = 0f,
                    IsVisible = true,
                    AnimationEnabled = EnableLODAnimation && totalFrames > 1
                });
            }

            // Add rendering components
            var renderDesc = new RenderMeshDescription(
                shadowCastingMode: UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows: false
            );

            var renderMeshArray = new RenderMeshArray(_extractedMaterials, new Mesh[] { _extractedMesh });
            var meshInfo = MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0);

            for (int i = 0; i < count; i++)
            {
                RenderMeshUtility.AddComponents(entities[i], entityManager, renderDesc, renderMeshArray, meshInfo);
            }

            entities.Dispose();

            if (DebugMode) Debug.Log($"Successfully spawned {count} optimized entities!");
        }

        private void OnDestroy()
        {
            if (_modelInstance != null) Destroy(_modelInstance);

            if (_animationMeshFrames != null)
            {
                foreach (var mesh in _animationMeshFrames)
                {
                    if (mesh != null) Destroy(mesh);
                }
            }

            if (_extractedMaterials != null)
            {
                foreach (var mat in _extractedMaterials)
                {
                    if (mat != null) Destroy(mat);
                }
            }
        }
    }
}
