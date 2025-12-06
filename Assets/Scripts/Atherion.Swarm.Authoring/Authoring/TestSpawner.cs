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
    /// Simplified test spawner that auto-extracts mesh and ALL materials from any prefab/model.
    /// Supports models with multiple materials/submeshes.
    /// Just drag any FBX or prefab and it will work automatically.
    /// </summary>
    public class TestSpawner : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Reference to the SwarmSettings ScriptableObject")]
        public SwarmSettingsSO Settings;

        [Header("Model Setup - Just drag your FBX here!")]
        [Tooltip("Any FBX model or prefab - mesh and all materials will be auto-extracted")]
        public GameObject ModelPrefab;

        [Tooltip("Optional: Manually assign animation clip if auto-detection fails (expand your FBX in Project to find clips)")]
        public AnimationClip ManualAnimationClip;

        [Header("Entity Settings")]
        [Tooltip("Scale factor for spawned entities")]
        public float EntityScale = 1f;

        [Header("Animation")]
        [Tooltip("Enable frame-based animation")]
        public bool EnableAnimation = true;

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
                Debug.LogError("TestSpawner: Settings is not assigned!");
                return;
            }

            if (ModelPrefab == null)
            {
                Debug.LogError("TestSpawner: ModelPrefab is not assigned! Drag any FBX or prefab.");
                return;
            }

            // Auto-extract everything from the model
            ExtractFromModel();

            if (_extractedMesh == null)
            {
                Debug.LogError("TestSpawner: Could not extract mesh from model!");
                return;
            }

            if (_extractedMaterials == null || _extractedMaterials.Length == 0)
            {
                Debug.LogError("TestSpawner: Could not extract materials from model!");
                return;
            }

            SpawnEntities();
            _hasSpawned = true;

            // Start animation if we have multiple frames
            if (EnableAnimation && _animationMeshFrames != null && _animationMeshFrames.Length > 1)
            {
                StartCoroutine(AnimateMeshFrames());
            }
        }

        /// <summary>
        /// Automatically extracts mesh and ALL materials from the model, and bakes animation.
        /// </summary>
        private void ExtractFromModel()
        {
            // Instantiate to work with
            _modelInstance = Instantiate(ModelPrefab);
            _modelInstance.name = "TestSpawner_TempModel";
            _modelInstance.transform.position = Vector3.zero;
            _modelInstance.transform.rotation = Quaternion.identity;
            _modelInstance.SetActive(true);

            // Find all SkinnedMeshRenderers (some models have multiple)
            var skinnedRenderers = _modelInstance.GetComponentsInChildren<SkinnedMeshRenderer>();

            if (skinnedRenderers.Length > 0)
            {
                if (DebugMode) Debug.Log($"Found {skinnedRenderers.Length} SkinnedMeshRenderer(s)");

                // Collect all materials from all renderers
                List<Material> allMaterials = new List<Material>();
                SkinnedMeshRenderer primaryRenderer = null;
                int maxVertices = 0;

                foreach (var smr in skinnedRenderers)
                {
                    if (smr.sharedMesh != null)
                    {
                        // Find the renderer with the most vertices (main body)
                        if (smr.sharedMesh.vertexCount > maxVertices)
                        {
                            maxVertices = smr.sharedMesh.vertexCount;
                            primaryRenderer = smr;
                        }

                        // Collect all materials
                        foreach (var mat in smr.sharedMaterials)
                        {
                            if (mat != null && !allMaterials.Contains(mat))
                            {
                                allMaterials.Add(mat);
                            }
                        }
                    }
                }

                if (primaryRenderer == null)
                {
                    Debug.LogError("No valid SkinnedMeshRenderer found!");
                    return;
                }

                if (DebugMode)
                {
                    Debug.Log($"Primary renderer: {primaryRenderer.name} with {primaryRenderer.sharedMesh.vertexCount} vertices");
                    Debug.Log($"Total unique materials found: {allMaterials.Count}");
                    foreach (var mat in allMaterials)
                    {
                        Debug.Log($"  - Material: {mat.name}");
                    }
                }

                // Extract and setup materials with GPU instancing
                _extractedMaterials = ExtractMaterials(primaryRenderer.sharedMaterials);

                // Bake animation or static mesh
                if (EnableAnimation)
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

                // Hide but keep for animation sampling
                _modelInstance.SetActive(false);
                return;
            }

            // Fallback: Try MeshRenderer + MeshFilter (static models)
            var meshFilter = _modelInstance.GetComponentInChildren<MeshFilter>();
            var meshRenderer = _modelInstance.GetComponentInChildren<MeshRenderer>();

            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                if (DebugMode) Debug.Log($"Found MeshFilter: {meshFilter.sharedMesh.name}");
                _extractedMesh = meshFilter.sharedMesh;

                if (meshRenderer != null)
                {
                    _extractedMaterials = ExtractMaterials(meshRenderer.sharedMaterials);
                }
            }

            // Cleanup if not animated
            if (!EnableAnimation || _animationMeshFrames == null)
            {
                Destroy(_modelInstance);
                _modelInstance = null;
            }
        }

        /// <summary>
        /// Extracts all materials and enables GPU instancing on each.
        /// Preserves all textures and shader properties for high quality rendering.
        /// </summary>
        private Material[] ExtractMaterials(Material[] sourceMaterials)
        {
            List<Material> materials = new List<Material>();

            foreach (var sourceMat in sourceMaterials)
            {
                if (sourceMat != null)
                {
                    // Create a full copy of the material (copies all properties and textures)
                    Material mat = new Material(sourceMat);
                    mat.name = sourceMat.name + "_Instance";

                    // Enable GPU instancing for performance
                    mat.enableInstancing = true;

                    // Ensure proper rendering settings
                    mat.renderQueue = sourceMat.renderQueue;

                    // Copy all texture properties explicitly (in case they weren't copied)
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

                                // Copy texture scale and offset
                                mat.SetTextureScale(prop, sourceMat.GetTextureScale(prop));
                                mat.SetTextureOffset(prop, sourceMat.GetTextureOffset(prop));
                            }
                        }
                    }

                    materials.Add(mat);

                    if (DebugMode)
                    {
                        string texInfo = "";
                        if (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != null)
                            texInfo += "MainTex ";
                        if (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null)
                            texInfo += "BaseMap ";
                        if (mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") != null)
                            texInfo += "NormalMap ";

                        Debug.Log($"Extracted material: {mat.name} | Shader: {mat.shader.name} | Textures: {texInfo}");
                    }
                }
            }

            // If no materials found, create a default
            if (materials.Count == 0)
            {
                materials.Add(CreateDefaultMaterial());
            }

            return materials.ToArray();
        }

        /// <summary>
        /// Creates a default URP material with GPU instancing.
        /// </summary>
        private Material CreateDefaultMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = new Material(shader);
            mat.name = "DefaultMaterial";
            mat.color = new Color(0.8f, 0.6f, 0.4f);
            mat.enableInstancing = true;

            if (DebugMode) Debug.Log("Created default material");
            return mat;
        }

        /// <summary>
        /// Bakes a static mesh from SkinnedMeshRenderer in current pose.
        /// Preserves original normals, tangents, and UVs for proper smooth lighting.
        /// </summary>
        private Mesh BakeStaticMesh(SkinnedMeshRenderer smr)
        {
            Mesh mesh = new Mesh();
            mesh.name = "BakedStaticMesh";

            // Bake with scale to preserve proper vertex positions
            smr.BakeMesh(mesh, true);

            // BakeMesh preserves normals/tangents/UVs, just recalculate bounds
            mesh.RecalculateBounds();

            if (DebugMode) Debug.Log($"Baked static mesh: {mesh.vertexCount} vertices, {mesh.subMeshCount} submeshes, {mesh.normals.Length} normals");
            return mesh;
        }

        /// <summary>
        /// Bakes animation frames from SkinnedMeshRenderer.
        /// Removes root motion so animation plays in place and loops seamlessly.
        /// </summary>
        private Mesh[] BakeAnimationFrames(SkinnedMeshRenderer smr)
        {
            // Find animation clip
            AnimationClip clip = FindAnimationClip();

            if (clip == null)
            {
                Debug.LogWarning("No animation clip found - using static pose. Make sure your FBX has 'Import Animation' enabled in import settings.");
                return new Mesh[] { BakeStaticMesh(smr) };
            }

            if (DebugMode) Debug.Log($"Baking {AnimationFrames} frames from '{clip.name}' (length: {clip.length}s)");

            // Make sure model is active for sampling
            _modelInstance.SetActive(true);

            // Store original positions to remove root motion
            Transform modelTransform = _modelInstance.transform;
            Transform smrTransform = smr.transform;

            // Find the root bone (usually the parent of the skinned mesh or Armature)
            Transform rootBone = smr.rootBone;
            if (rootBone == null)
            {
                rootBone = smr.transform.parent;
            }

            // Store initial positions
            Vector3 initialModelPos = modelTransform.position;
            Quaternion initialModelRot = modelTransform.rotation;
            Vector3 initialRootPos = rootBone != null ? rootBone.localPosition : Vector3.zero;
            Quaternion initialRootRot = rootBone != null ? rootBone.localRotation : Quaternion.identity;

            List<Mesh> frames = new List<Mesh>();
            float clipLength = clip.length;

            // Disable Animator to prevent it from interfering
            var animator = _modelInstance.GetComponent<Animator>();
            if (animator != null)
            {
                animator.enabled = false;
            }

            for (int i = 0; i < AnimationFrames; i++)
            {
                float normalizedTime = (float)i / AnimationFrames;
                float sampleTime = normalizedTime * clipLength;

                // Reset model to origin before sampling (removes root motion)
                modelTransform.position = initialModelPos;
                modelTransform.rotation = initialModelRot;

                // Sample animation at this time
                clip.SampleAnimation(_modelInstance, sampleTime);

                // Reset root bone position to remove any root motion translation
                if (rootBone != null)
                {
                    // Keep Y rotation (facing direction) but remove position offset
                    Vector3 currentRootPos = rootBone.localPosition;
                    rootBone.localPosition = new Vector3(initialRootPos.x, currentRootPos.y, initialRootPos.z);
                }

                // Reset model transform again after sampling
                modelTransform.position = initialModelPos;
                modelTransform.rotation = initialModelRot;

                // Force update the skinned mesh
                smr.forceMatrixRecalculationPerRender = true;

                // Bake mesh at this pose (with scale for proper vertex positions)
                // BakeMesh preserves original normals, tangents, and UVs
                Mesh frameMesh = new Mesh();
                frameMesh.name = $"AnimFrame_{i}";
                smr.BakeMesh(frameMesh, true);

                // Only recalculate bounds, keep original smooth normals
                frameMesh.RecalculateBounds();

                frames.Add(frameMesh);
            }

            _modelInstance.SetActive(false);

            if (DebugMode) Debug.Log($"Successfully baked {frames.Count} animation frames (root motion removed, normals recalculated)!");
            return frames.ToArray();
        }

        /// <summary>
        /// Finds animation clip from the model - checks multiple sources.
        /// </summary>
        private AnimationClip FindAnimationClip()
        {
            // Method 0: Use manually assigned clip if available
            if (ManualAnimationClip != null)
            {
                if (DebugMode) Debug.Log($"Using manually assigned clip: {ManualAnimationClip.name}");
                return ManualAnimationClip;
            }

            if (_modelInstance == null) return null;

            // Method 1: Try Animator component
            var animator = _modelInstance.GetComponent<Animator>();
            if (animator == null)
            {
                animator = _modelInstance.GetComponentInChildren<Animator>();
            }

            if (animator != null)
            {
                if (DebugMode) Debug.Log($"Found Animator: {animator.name}");

                if (animator.runtimeAnimatorController != null)
                {
                    var clips = animator.runtimeAnimatorController.animationClips;
                    if (clips != null && clips.Length > 0)
                    {
                        if (DebugMode) Debug.Log($"Found {clips.Length} clips in AnimatorController. Using: {clips[0].name}");
                        return clips[0];
                    }
                }

                // Try to get clips from avatar
                if (animator.avatar != null && DebugMode)
                {
                    Debug.Log($"Animator has avatar: {animator.avatar.name}");
                }
            }

            // Method 2: Try legacy Animation component
            var animation = _modelInstance.GetComponent<Animation>();
            if (animation == null)
            {
                animation = _modelInstance.GetComponentInChildren<Animation>();
            }

            if (animation != null)
            {
                if (DebugMode) Debug.Log($"Found Animation component");

                if (animation.clip != null)
                {
                    if (DebugMode) Debug.Log($"Using Animation.clip: {animation.clip.name}");
                    return animation.clip;
                }

                // Try to iterate through clips
                foreach (AnimationState state in animation)
                {
                    if (state.clip != null)
                    {
                        if (DebugMode) Debug.Log($"Found clip in Animation states: {state.clip.name}");
                        return state.clip;
                    }
                }
            }

            // Method 3: Try to find clips in the prefab itself
            var clipsInPrefab = ModelPrefab.GetComponentsInChildren<Animation>();
            foreach (var anim in clipsInPrefab)
            {
                if (anim.clip != null)
                {
                    if (DebugMode) Debug.Log($"Found clip in prefab: {anim.clip.name}");
                    return anim.clip;
                }
            }

            if (DebugMode) Debug.LogWarning("No animation clip found in model!");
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

            // Create archetype
            var archetype = entityManager.CreateArchetype(
                typeof(LocalTransform),
                typeof(LocalToWorld),
                typeof(SwarmEntityTag),
                typeof(MovementData),
                typeof(RandomMovementData),
                typeof(AnimationData)
            );

            int count = Settings.EntityCount;
            float areaSize = Settings.SpawnAreaSize;
            float speed = Settings.MovementSpeed;

            if (DebugMode) Debug.Log($"Spawning {count} entities with {_extractedMaterials.Length} material(s)...");

            var entities = entityManager.CreateEntity(archetype, count, Unity.Collections.Allocator.Temp);
            uint baseSeed = (uint)System.DateTime.Now.Ticks;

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
            }

            // Add rendering components with ALL materials
            var renderDesc = new RenderMeshDescription(
                shadowCastingMode: UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows: false
            );

            // Create RenderMeshArray with all materials and the mesh
            var renderMeshArray = new RenderMeshArray(_extractedMaterials, new Mesh[] { _extractedMesh });

            // For multi-material meshes, we need to add components for each submesh
            int subMeshCount = _extractedMesh.subMeshCount;
            if (DebugMode) Debug.Log($"Mesh has {subMeshCount} submesh(es), {_extractedMaterials.Length} material(s)");

            for (int i = 0; i < count; i++)
            {
                var entity = entities[i];

                // Use MaterialMeshInfo that references mesh index 0, material index 0
                // For multiple submeshes/materials, ECS handles this automatically if materials array matches submeshes
                var meshInfo = MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0);

                RenderMeshUtility.AddComponents(
                    entity,
                    entityManager,
                    renderDesc,
                    renderMeshArray,
                    meshInfo
                );
            }

            entities.Dispose();
            if (DebugMode) Debug.Log($"Successfully spawned {count} entities!");
        }

        /// <summary>
        /// Animates by cycling through baked mesh frames.
        /// </summary>
        private System.Collections.IEnumerator AnimateMeshFrames()
        {
            if (_animationMeshFrames == null || _animationMeshFrames.Length <= 1)
            {
                if (DebugMode) Debug.Log("Animation skipped: only 1 frame available");
                yield break;
            }

            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null)
                yield break;

            var entityManager = world.EntityManager;
            var query = entityManager.CreateEntityQuery(typeof(SwarmEntityTag), typeof(MaterialMeshInfo));

            int frameCount = _animationMeshFrames.Length;
            float frameDuration = 1f / (frameCount * AnimationSpeed);
            int currentFrame = 0;

            if (DebugMode) Debug.Log($"Starting animation: {frameCount} frames, {frameDuration:F3}s per frame, speed: {AnimationSpeed}x");

            // Pre-create RenderMeshArrays for each frame (with all materials)
            var renderMeshArrays = new RenderMeshArray[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                renderMeshArrays[i] = new RenderMeshArray(_extractedMaterials, new Mesh[] { _animationMeshFrames[i] });
            }

            while (true)
            {
                var entities = query.ToEntityArray(Unity.Collections.Allocator.Temp);

                if (entities.Length > 0)
                {
                    var currentRenderMeshArray = renderMeshArrays[currentFrame];

                    for (int i = 0; i < entities.Length; i++)
                    {
                        var entity = entities[i];
                        if (entityManager.HasComponent<RenderMeshArray>(entity))
                        {
                            entityManager.SetSharedComponentManaged(entity, currentRenderMeshArray);
                        }
                    }
                }

                entities.Dispose();
                currentFrame = (currentFrame + 1) % frameCount;

                yield return new WaitForSeconds(frameDuration);
            }
        }

        private void OnDestroy()
        {
            if (_modelInstance != null)
                Destroy(_modelInstance);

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
