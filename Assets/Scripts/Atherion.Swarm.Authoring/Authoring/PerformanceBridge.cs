using UnityEngine;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Collections;
using Unity.Rendering;
using Atherion.Core.Runtime;
using System.Collections.Generic;

namespace Atherion.Swarm.Authoring
{
    /// <summary>
    /// MonoBehaviour bridge that connects Unity systems to ECS.
    /// - Updates camera reference for LOD calculations
    /// - Manages performance settings singleton
    /// - Handles LOD-based mesh swapping for animation
    ///
    /// Add this to a GameObject in your scene (e.g., on the Camera or a Manager object)
    /// </summary>
    public class PerformanceBridge : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Performance configuration asset")]
        public PerformanceConfigSO PerformanceConfig;

        [Tooltip("Camera to use for LOD calculations (auto-finds main camera if not set)")]
        public Camera TargetCamera;

        [Header("Animation Meshes")]
        [Tooltip("Array of baked animation frame meshes (set by TestSpawner)")]
        public Mesh[] AnimationMeshes;

        [Tooltip("Materials for rendering (set by TestSpawner)")]
        public Material[] Materials;

        [Header("Runtime Stats")]
        [SerializeField] private float _currentFPS;
        [SerializeField] private float _performanceMultiplier = 1f;
        [SerializeField] private int _entitiesAtLOD0;
        [SerializeField] private int _entitiesAtLOD1;
        [SerializeField] private int _entitiesAtLOD2;
        [SerializeField] private int _entitiesAtLOD3;

        private EntityManager _entityManager;
        private Entity _cameraEntity;
        private Entity _settingsEntity;
        private bool _initialized;

        // For FPS calculation
        private float _fpsTimer;
        private int _fpsFrameCount;

        // For batched mesh updates
        private EntityQuery _lodQuery;
        private Dictionary<int, RenderMeshArray> _lodRenderMeshArrays;
        private float _meshUpdateTimer;
        private const float MESH_UPDATE_INTERVAL = 0.033f; // ~30 updates per second max

        private void Start()
        {
            // Find camera if not set
            if (TargetCamera == null)
            {
                TargetCamera = Camera.main;
            }

            if (PerformanceConfig == null)
            {
                Debug.LogWarning("PerformanceBridge: No PerformanceConfig assigned! Creating default settings.");
            }

            InitializeECS();
        }

        private void InitializeECS()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null)
            {
                Debug.LogError("PerformanceBridge: No default World found!");
                return;
            }

            _entityManager = world.EntityManager;

            // Create camera reference singleton
            _cameraEntity = _entityManager.CreateEntity();
            _entityManager.AddComponentData(_cameraEntity, new CameraReference());
            _entityManager.SetName(_cameraEntity, "CameraReference");

            // Create performance settings singleton
            _settingsEntity = _entityManager.CreateEntity();
            _entityManager.AddComponentData(_settingsEntity, CreatePerformanceSettings());
            _entityManager.SetName(_settingsEntity, "PerformanceSettings");

            // Create query for LOD entities
            _lodQuery = _entityManager.CreateEntityQuery(
                typeof(LODAnimationData),
                typeof(SwarmEntityTag)
            );

            _lodRenderMeshArrays = new Dictionary<int, RenderMeshArray>();

            _initialized = true;
            Debug.Log("PerformanceBridge: Initialized successfully!");
        }

        private PerformanceSettings CreatePerformanceSettings()
        {
            if (PerformanceConfig != null)
            {
                return new PerformanceSettings
                {
                    LOD0_DistanceSq = PerformanceConfig.LOD0_Distance * PerformanceConfig.LOD0_Distance,
                    LOD1_DistanceSq = PerformanceConfig.LOD1_Distance * PerformanceConfig.LOD1_Distance,
                    LOD2_DistanceSq = PerformanceConfig.LOD2_Distance * PerformanceConfig.LOD2_Distance,
                    LOD3_DistanceSq = PerformanceConfig.LOD3_StaticDistance * PerformanceConfig.LOD3_StaticDistance,
                    LOD0_Interval = 1f / PerformanceConfig.LOD0_AnimationFPS,
                    LOD1_Interval = 1f / PerformanceConfig.LOD1_AnimationFPS,
                    LOD2_Interval = 1f / PerformanceConfig.LOD2_AnimationFPS,
                    EnableLODAnimation = PerformanceConfig.EnableLODAnimation,
                    EnableFrustumCulling = PerformanceConfig.EnableFrustumCulling,
                    MaxUpdatesPerFrame = PerformanceConfig.MaxAnimationUpdatesPerFrame,
                    AdaptivePerformance = PerformanceConfig.EnableAdaptivePerformance,
                    PerformanceMultiplier = 1f
                };
            }
            else
            {
                // Default settings
                return new PerformanceSettings
                {
                    LOD0_DistanceSq = 50f * 50f,
                    LOD1_DistanceSq = 100f * 100f,
                    LOD2_DistanceSq = 200f * 200f,
                    LOD3_DistanceSq = 300f * 300f,
                    LOD0_Interval = 1f / 30f,
                    LOD1_Interval = 1f / 15f,
                    LOD2_Interval = 1f / 5f,
                    EnableLODAnimation = true,
                    EnableFrustumCulling = true,
                    MaxUpdatesPerFrame = 1000,
                    AdaptivePerformance = true,
                    PerformanceMultiplier = 1f
                };
            }
        }

        private void Update()
        {
            if (!_initialized) return;

            UpdateCameraReference();
            UpdateFPSStats();
            UpdateMeshesBasedOnLOD();
            UpdateDebugStats();
        }

        private void UpdateCameraReference()
        {
            if (TargetCamera == null) return;

            var camRef = new CameraReference
            {
                Position = TargetCamera.transform.position,
                Forward = TargetCamera.transform.forward,
                FieldOfView = TargetCamera.fieldOfView,
                FarClipPlane = TargetCamera.farClipPlane,
                AspectRatio = TargetCamera.aspect
            };

            _entityManager.SetComponentData(_cameraEntity, camRef);
        }

        private void UpdateFPSStats()
        {
            _fpsFrameCount++;
            _fpsTimer += Time.unscaledDeltaTime;

            if (_fpsTimer >= 0.5f)
            {
                _currentFPS = _fpsFrameCount / _fpsTimer;
                _fpsFrameCount = 0;
                _fpsTimer = 0f;

                // Update performance multiplier from ECS
                if (_entityManager.Exists(_settingsEntity))
                {
                    var settings = _entityManager.GetComponentData<PerformanceSettings>(_settingsEntity);
                    _performanceMultiplier = settings.PerformanceMultiplier;
                }
            }
        }

        /// <summary>
        /// Updates entity meshes based on their LOD animation frame.
        /// This is the key optimization - only updates meshes that need changing.
        /// </summary>
        private void UpdateMeshesBasedOnLOD()
        {
            if (AnimationMeshes == null || AnimationMeshes.Length == 0 || Materials == null || Materials.Length == 0)
                return;

            _meshUpdateTimer += Time.deltaTime;
            if (_meshUpdateTimer < MESH_UPDATE_INTERVAL)
                return;

            _meshUpdateTimer = 0f;

            // Ensure we have RenderMeshArrays for each frame
            EnsureRenderMeshArraysCreated();

            var entities = _lodQuery.ToEntityArray(Allocator.Temp);
            var lodDataArray = _lodQuery.ToComponentDataArray<LODAnimationData>(Allocator.Temp);

            int maxUpdates = PerformanceConfig != null ? PerformanceConfig.MaxAnimationUpdatesPerFrame : 500;
            int updateCount = 0;

            // Reset LOD counters
            _entitiesAtLOD0 = 0;
            _entitiesAtLOD1 = 0;
            _entitiesAtLOD2 = 0;
            _entitiesAtLOD3 = 0;

            for (int i = 0; i < entities.Length && updateCount < maxUpdates; i++)
            {
                var entity = entities[i];
                var lodData = lodDataArray[i];

                // Count LOD levels
                switch (lodData.CurrentLODLevel)
                {
                    case 0: _entitiesAtLOD0++; break;
                    case 1: _entitiesAtLOD1++; break;
                    case 2: _entitiesAtLOD2++; break;
                    default: _entitiesAtLOD3++; break;
                }

                // Only update mesh if animation is enabled and we have the component
                if (!lodData.AnimationEnabled || lodData.CurrentLODLevel >= 3)
                    continue;

                int frameIndex = lodData.CurrentFrame % AnimationMeshes.Length;

                if (_entityManager.HasComponent<RenderMeshArray>(entity) &&
                    _lodRenderMeshArrays.ContainsKey(frameIndex))
                {
                    _entityManager.SetSharedComponentManaged(entity, _lodRenderMeshArrays[frameIndex]);
                    updateCount++;
                }
            }

            entities.Dispose();
            lodDataArray.Dispose();
        }

        private void EnsureRenderMeshArraysCreated()
        {
            if (_lodRenderMeshArrays.Count == AnimationMeshes.Length)
                return;

            _lodRenderMeshArrays.Clear();

            for (int i = 0; i < AnimationMeshes.Length; i++)
            {
                if (AnimationMeshes[i] != null)
                {
                    _lodRenderMeshArrays[i] = new RenderMeshArray(Materials, new Mesh[] { AnimationMeshes[i] });
                }
            }

            Debug.Log($"PerformanceBridge: Created {_lodRenderMeshArrays.Count} RenderMeshArrays for animation frames");
        }

        private void UpdateDebugStats()
        {
            if (PerformanceConfig != null && PerformanceConfig.LogPerformanceStats)
            {
                if (Time.frameCount % 60 == 0) // Log every 60 frames
                {
                    Debug.Log($"[Performance] FPS: {_currentFPS:F1} | Multiplier: {_performanceMultiplier:F2} | " +
                             $"LOD0: {_entitiesAtLOD0} | LOD1: {_entitiesAtLOD1} | LOD2: {_entitiesAtLOD2} | LOD3: {_entitiesAtLOD3}");
                }
            }
        }

        /// <summary>
        /// Call this from TestSpawner to set up the animation meshes.
        /// </summary>
        public void SetAnimationData(Mesh[] meshes, Material[] materials)
        {
            AnimationMeshes = meshes;
            Materials = materials;
            _lodRenderMeshArrays?.Clear();
            Debug.Log($"PerformanceBridge: Received {meshes?.Length ?? 0} animation meshes and {materials?.Length ?? 0} materials");
        }

        private void OnDestroy()
        {
            if (_entityManager != null && _entityManager.World != null && _entityManager.World.IsCreated)
            {
                if (_entityManager.Exists(_cameraEntity))
                    _entityManager.DestroyEntity(_cameraEntity);

                if (_entityManager.Exists(_settingsEntity))
                    _entityManager.DestroyEntity(_settingsEntity);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (PerformanceConfig == null || !PerformanceConfig.ShowLODDebug || TargetCamera == null)
                return;

            // Draw LOD distance spheres
            Vector3 camPos = TargetCamera.transform.position;

            Gizmos.color = new Color(0, 1, 0, 0.1f);
            Gizmos.DrawWireSphere(camPos, PerformanceConfig.LOD0_Distance);

            Gizmos.color = new Color(1, 1, 0, 0.1f);
            Gizmos.DrawWireSphere(camPos, PerformanceConfig.LOD1_Distance);

            Gizmos.color = new Color(1, 0.5f, 0, 0.1f);
            Gizmos.DrawWireSphere(camPos, PerformanceConfig.LOD2_Distance);

            Gizmos.color = new Color(1, 0, 0, 0.1f);
            Gizmos.DrawWireSphere(camPos, PerformanceConfig.LOD3_StaticDistance);
        }
    }
}
