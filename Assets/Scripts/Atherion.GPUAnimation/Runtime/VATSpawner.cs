using UnityEngine;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Unity.Rendering;
using Atherion.Core.Runtime;
using System.Collections.Generic;

namespace Atherion.GPUAnimation
{
    /// <summary>
    /// Spawner that creates entities with GPU-based VAT animation.
    /// Animation runs entirely on the GPU via shader - zero CPU cost per entity!
    ///
    /// How it works:
    /// 1. Bakes animation from SkinnedMeshRenderer into VAT textures
    /// 2. Creates a material with the VAT shader
    /// 3. Spawns entities with the baked mesh and VAT material
    /// 4. Each entity has unique time offset for desynchronized animation
    /// 5. Shader samples vertex positions from texture based on time
    /// </summary>
    public class VATSpawner : MonoBehaviour
    {
        [Header("Model Setup")]
        [Tooltip("Animated model to spawn (must have SkinnedMeshRenderer)")]
        public GameObject SourceModel;

        [Tooltip("Animation clip to bake (auto-detected if not set)")]
        public AnimationClip AnimationClip;

        [Header("Spawn Settings")]
        [Tooltip("Number of entities to spawn")]
        public int EntityCount = 1000;

        [Tooltip("Spawn area size")]
        public float SpawnAreaSize = 100f;

        [Tooltip("Entity scale")]
        public float EntityScale = 1f;

        [Header("Movement Settings")]
        [Tooltip("Movement speed")]
        public float MovementSpeed = 5f;

        [Tooltip("Minimum height")]
        public float MinHeight = 0f;

        [Tooltip("Maximum height")]
        public float MaxHeight = 0f;

        [Tooltip("Distance to consider target reached")]
        public float TargetReachedThreshold = 1f;

        [Header("VAT Bake Settings")]
        [Tooltip("Number of animation frames to bake")]
        [Range(4, 120)]
        public int FrameCount = 30;

        [Tooltip("Texture format for VAT")]
        public TextureFormat TextureFormat = TextureFormat.RGBAHalf;

        [Header("Animation Settings")]
        [Tooltip("Animation playback speed")]
        public float AnimationSpeed = 1f;

        [Tooltip("Randomize animation start time")]
        public bool RandomizeTimeOffset = true;

        [Header("Base Material")]
        [Tooltip("Optional: Base material to copy textures from")]
        public Material BaseMaterial;

        [Header("Debug")]
        public bool DebugMode = true;

        [Header("Runtime Output")]
        [SerializeField] private VATData _bakedVATData;
        [SerializeField] private Material _vatMaterial;
        [SerializeField] private int _spawnedCount;

        private bool _hasSpawned = false;

        private void Start()
        {
            if (_hasSpawned) return;

            if (SourceModel == null)
            {
                Debug.LogError("VATSpawner: SourceModel is not assigned!");
                return;
            }

            // Step 1: Bake animation into VAT
            _bakedVATData = BakeAnimation();
            if (_bakedVATData == null)
            {
                Debug.LogError("VATSpawner: Failed to bake animation!");
                return;
            }

            // Step 2: Create VAT material
            _vatMaterial = CreateVATMaterial(_bakedVATData);
            if (_vatMaterial == null)
            {
                Debug.LogError("VATSpawner: Failed to create VAT material!");
                return;
            }

            // Step 3: Spawn entities
            SpawnEntities();

            _hasSpawned = true;

            if (DebugMode)
            {
                Debug.Log($"VATSpawner: Successfully spawned {_spawnedCount} entities with GPU animation!");
                Debug.Log($"VATSpawner: VAT texture size: {FrameCount}x{_bakedVATData.VertexCount}");
            }
        }

        private VATData BakeAnimation()
        {
            // Instantiate model for baking
            GameObject modelInstance = Instantiate(SourceModel);
            modelInstance.name = "VATSpawner_TempBake";
            modelInstance.transform.position = Vector3.zero;
            modelInstance.transform.rotation = Quaternion.identity;
            modelInstance.SetActive(true);

            // Find SkinnedMeshRenderer
            SkinnedMeshRenderer smr = modelInstance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null)
            {
                Debug.LogError("VATSpawner: No SkinnedMeshRenderer found!");
                Destroy(modelInstance);
                return null;
            }

            // Find animation clip
            AnimationClip clip = AnimationClip;
            if (clip == null)
            {
                clip = FindAnimationClip(modelInstance);
            }

            if (clip == null)
            {
                Debug.LogError("VATSpawner: No animation clip found!");
                Destroy(modelInstance);
                return null;
            }

            // Disable animator
            Animator animator = modelInstance.GetComponent<Animator>();
            if (animator != null) animator.enabled = false;

            // Get vertex count
            Mesh sharedMesh = smr.sharedMesh;
            int vertexCount = sharedMesh.vertexCount;

            if (DebugMode)
            {
                Debug.Log($"VATSpawner: Baking {FrameCount} frames, {vertexCount} vertices from '{clip.name}'");
            }

            // Create textures
            Texture2D positionTex = new Texture2D(FrameCount, vertexCount, TextureFormat, false);
            positionTex.name = "VAT_Position";
            positionTex.filterMode = FilterMode.Point;
            positionTex.wrapMode = TextureWrapMode.Clamp;

            Texture2D normalTex = new Texture2D(FrameCount, vertexCount, TextureFormat, false);
            normalTex.name = "VAT_Normal";
            normalTex.filterMode = FilterMode.Point;
            normalTex.wrapMode = TextureWrapMode.Clamp;

            // Initialize bounds
            Vector3 boundsMin = Vector3.one * float.MaxValue;
            Vector3 boundsMax = Vector3.one * float.MinValue;

            // Store initial root position for root motion removal
            Transform rootBone = smr.rootBone ?? smr.transform.parent;
            Vector3 initialRootPos = rootBone != null ? rootBone.localPosition : Vector3.zero;

            // Bake each frame
            float clipLength = clip.length;
            Mesh bakedMesh = new Mesh();

            for (int frame = 0; frame < FrameCount; frame++)
            {
                float normalizedTime = (float)frame / FrameCount;
                float sampleTime = normalizedTime * clipLength;

                // Reset position to remove root motion
                modelInstance.transform.position = Vector3.zero;
                modelInstance.transform.rotation = Quaternion.identity;

                // Sample animation
                clip.SampleAnimation(modelInstance, sampleTime);

                // Remove root motion translation
                if (rootBone != null)
                {
                    Vector3 currentPos = rootBone.localPosition;
                    rootBone.localPosition = new Vector3(initialRootPos.x, currentPos.y, initialRootPos.z);
                }

                // Bake mesh at this frame
                smr.BakeMesh(bakedMesh, true);

                Vector3[] vertices = bakedMesh.vertices;
                Vector3[] normals = bakedMesh.normals;

                // Write vertex data to textures
                for (int v = 0; v < vertexCount; v++)
                {
                    Vector3 pos = vertices[v];
                    Vector3 normal = v < normals.Length ? normals[v] : Vector3.up;

                    // Update bounds
                    boundsMin = Vector3.Min(boundsMin, pos);
                    boundsMax = Vector3.Max(boundsMax, pos);

                    // Store position (x, y, z in RGB)
                    positionTex.SetPixel(frame, v, new Color(pos.x, pos.y, pos.z, 1f));

                    // Store normal (packed into RGB, 0-1 range)
                    normalTex.SetPixel(frame, v, new Color(
                        normal.x * 0.5f + 0.5f,
                        normal.y * 0.5f + 0.5f,
                        normal.z * 0.5f + 0.5f,
                        1f
                    ));
                }
            }

            // Apply textures
            positionTex.Apply(false, false);
            normalTex.Apply(false, false);

            // Create base mesh (first frame)
            clip.SampleAnimation(modelInstance, 0f);
            Mesh baseMesh = new Mesh();
            baseMesh.name = "VAT_BaseMesh";
            smr.BakeMesh(baseMesh, true);

            // Store vertex index in UV2 for shader
            Vector2[] uv2 = new Vector2[vertexCount];
            for (int v = 0; v < vertexCount; v++)
            {
                uv2[v] = new Vector2((float)v / (vertexCount - 1), 0f);
            }
            baseMesh.uv2 = uv2;
            baseMesh.RecalculateBounds();

            // Cleanup
            Destroy(bakedMesh);
            Destroy(modelInstance);

            // Create VAT data
            return new VATData
            {
                PositionTexture = positionTex,
                NormalTexture = normalTex,
                BaseMesh = baseMesh,
                FrameCount = FrameCount,
                VertexCount = vertexCount,
                BoundsMin = boundsMin,
                BoundsMax = boundsMax,
                AnimationLength = clipLength
            };
        }

        private AnimationClip FindAnimationClip(GameObject model)
        {
            // Try Animator
            Animator animator = model.GetComponent<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                var clips = animator.runtimeAnimatorController.animationClips;
                if (clips != null && clips.Length > 0)
                {
                    return clips[0];
                }
            }

            // Try Animation component
            Animation anim = model.GetComponent<Animation>();
            if (anim != null && anim.clip != null)
            {
                return anim.clip;
            }

            return null;
        }

        private Material CreateVATMaterial(VATData vatData)
        {
            // Find VAT shader
            Shader vatShader = Shader.Find("Atherion/VATAnimation");
            if (vatShader == null)
            {
                Debug.LogError("VATSpawner: Could not find 'Atherion/VATAnimation' shader!");
                return null;
            }

            // Create material
            Material mat = new Material(vatShader);
            mat.name = "VATMaterial_Instance";

            // Copy base textures from source material if available
            if (BaseMaterial != null)
            {
                CopyMaterialTextures(BaseMaterial, mat);
            }
            else
            {
                // Try to find material from source model
                Material sourceMat = FindSourceMaterial();
                if (sourceMat != null)
                {
                    CopyMaterialTextures(sourceMat, mat);
                }
            }

            // Set VAT-specific properties
            mat.SetTexture("_PositionTex", vatData.PositionTexture);
            mat.SetTexture("_NormalTex", vatData.NormalTexture);
            mat.SetFloat("_FrameCount", vatData.FrameCount);
            mat.SetFloat("_AnimationLength", vatData.AnimationLength);
            mat.SetFloat("_AnimationSpeed", AnimationSpeed);
            mat.SetVector("_BoundsMin", new Vector4(vatData.BoundsMin.x, vatData.BoundsMin.y, vatData.BoundsMin.z, 0));
            mat.SetVector("_BoundsMax", new Vector4(vatData.BoundsMax.x, vatData.BoundsMax.y, vatData.BoundsMax.z, 0));

            // Enable GPU instancing
            mat.enableInstancing = true;

            return mat;
        }

        private Material FindSourceMaterial()
        {
            if (SourceModel == null) return null;

            var smr = SourceModel.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null && smr.sharedMaterials.Length > 0)
            {
                return smr.sharedMaterials[0];
            }

            var mr = SourceModel.GetComponentInChildren<MeshRenderer>();
            if (mr != null && mr.sharedMaterials.Length > 0)
            {
                return mr.sharedMaterials[0];
            }

            return null;
        }

        private void CopyMaterialTextures(Material source, Material dest)
        {
            string[] textureProps = { "_MainTex", "_BaseMap", "_BumpMap", "_NormalMap",
                                     "_MetallicGlossMap", "_SpecGlossMap", "_OcclusionMap",
                                     "_EmissionMap" };

            foreach (var prop in textureProps)
            {
                if (source.HasProperty(prop) && dest.HasProperty(prop))
                {
                    Texture tex = source.GetTexture(prop);
                    if (tex != null)
                    {
                        dest.SetTexture(prop, tex);
                    }
                }
            }

            // Copy color if available
            if (source.HasProperty("_Color") && dest.HasProperty("_BaseColor"))
            {
                dest.SetColor("_BaseColor", source.GetColor("_Color"));
            }
            else if (source.HasProperty("_BaseColor") && dest.HasProperty("_BaseColor"))
            {
                dest.SetColor("_BaseColor", source.GetColor("_BaseColor"));
            }
        }

        private void SpawnEntities()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null)
            {
                Debug.LogError("VATSpawner: No default World found!");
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
                typeof(VATAnimationData),
                typeof(VATAnimationTag)
            );

            if (DebugMode) Debug.Log($"VATSpawner: Spawning {EntityCount} entities...");

            var entities = entityManager.CreateEntity(archetype, EntityCount, Unity.Collections.Allocator.Temp);
            uint baseSeed = (uint)System.DateTime.Now.Ticks;

            for (int i = 0; i < EntityCount; i++)
            {
                var entity = entities[i];
                var random = new Unity.Mathematics.Random(baseSeed + (uint)i + 1);

                float3 spawnPos = new float3(
                    random.NextFloat(-SpawnAreaSize, SpawnAreaSize),
                    0f,
                    random.NextFloat(-SpawnAreaSize, SpawnAreaSize)
                );

                float3 targetPos = new float3(
                    random.NextFloat(-SpawnAreaSize, SpawnAreaSize),
                    0f,
                    random.NextFloat(-SpawnAreaSize, SpawnAreaSize)
                );

                float rotation = random.NextFloat(0f, math.PI * 2f);

                entityManager.SetComponentData(entity, new LocalTransform
                {
                    Position = spawnPos,
                    Rotation = quaternion.RotateY(rotation),
                    Scale = EntityScale
                });

                entityManager.SetComponentData(entity, new MovementData { Speed = MovementSpeed });

                entityManager.SetComponentData(entity, new RandomMovementData
                {
                    TargetPosition = targetPos,
                    BoundsMin = new float3(-SpawnAreaSize, MinHeight, -SpawnAreaSize),
                    BoundsMax = new float3(SpawnAreaSize, MaxHeight, SpawnAreaSize),
                    TargetReachedThreshold = TargetReachedThreshold,
                    RandomGenerator = random
                });

                // VAT animation data - animation runs on GPU!
                entityManager.SetComponentData(entity, new VATAnimationData
                {
                    TimeOffset = RandomizeTimeOffset ? random.NextFloat(0f, _bakedVATData.AnimationLength) : 0f,
                    AnimationSpeed = AnimationSpeed,
                    AnimationIndex = 0
                });
            }

            // Add rendering components
            var renderDesc = new RenderMeshDescription(
                shadowCastingMode: UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows: false
            );

            var renderMeshArray = new RenderMeshArray(
                new Material[] { _vatMaterial },
                new Mesh[] { _bakedVATData.BaseMesh }
            );

            var meshInfo = MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0);

            for (int i = 0; i < EntityCount; i++)
            {
                RenderMeshUtility.AddComponents(entities[i], entityManager, renderDesc, renderMeshArray, meshInfo);
            }

            entities.Dispose();
            _spawnedCount = EntityCount;

            if (DebugMode) Debug.Log($"VATSpawner: Done! Animation runs entirely on GPU.");
        }

        private void OnDestroy()
        {
            if (_bakedVATData != null)
            {
                if (_bakedVATData.PositionTexture != null) Destroy(_bakedVATData.PositionTexture);
                if (_bakedVATData.NormalTexture != null) Destroy(_bakedVATData.NormalTexture);
                if (_bakedVATData.BaseMesh != null) Destroy(_bakedVATData.BaseMesh);
            }

            if (_vatMaterial != null) Destroy(_vatMaterial);
        }
    }
}
