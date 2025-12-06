using UnityEngine;
using Unity.Entities;
using Unity.Mathematics;
using System.Collections.Generic;

namespace Atherion.GPUAnimation
{
    /// <summary>
    /// Manages VAT animation materials and provides configuration to the ECS world.
    /// Add this to a GameObject in your scene.
    /// </summary>
    public class VATAnimationManager : MonoBehaviour
    {
        [Header("VAT Animation Assets")]
        [Tooltip("Baked VAT data assets")]
        public List<VATData> VATAssets = new List<VATData>();

        [Header("Material Setup")]
        [Tooltip("Base material using Atherion/VATAnimation shader")]
        public Material VATMaterialTemplate;

        [Header("Runtime")]
        [SerializeField] private List<Material> _instancedMaterials = new List<Material>();

        private static VATAnimationManager _instance;
        public static VATAnimationManager Instance => _instance;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Debug.LogWarning("Multiple VATAnimationManager instances found. Destroying duplicate.");
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        /// <summary>
        /// Creates a material instance for the given VAT data.
        /// </summary>
        public Material CreateVATMaterial(VATData vatData, Material baseMaterial = null)
        {
            if (vatData == null)
            {
                Debug.LogError("VATAnimationManager: Cannot create material - VAT data is null!");
                return null;
            }

            Material templateMat = baseMaterial ?? VATMaterialTemplate;
            if (templateMat == null)
            {
                // Create default material with VAT shader
                Shader vatShader = Shader.Find("Atherion/VATAnimation");
                if (vatShader == null)
                {
                    Debug.LogError("VATAnimationManager: Could not find 'Atherion/VATAnimation' shader!");
                    return null;
                }
                templateMat = new Material(vatShader);
            }

            // Create material instance
            Material mat = new Material(templateMat);
            mat.name = $"VAT_Material_{vatData.BaseMesh?.name ?? "Unknown"}";

            // Set VAT textures
            mat.SetTexture("_PositionTex", vatData.PositionTexture);
            mat.SetTexture("_NormalTex", vatData.NormalTexture);

            // Set animation parameters
            mat.SetFloat("_FrameCount", vatData.FrameCount);
            mat.SetFloat("_AnimationLength", vatData.AnimationLength);

            // Set bounds for position reconstruction (if needed)
            mat.SetVector("_BoundsMin", new Vector4(vatData.BoundsMin.x, vatData.BoundsMin.y, vatData.BoundsMin.z, 0));
            mat.SetVector("_BoundsMax", new Vector4(vatData.BoundsMax.x, vatData.BoundsMax.y, vatData.BoundsMax.z, 0));

            // Enable GPU instancing
            mat.enableInstancing = true;

            _instancedMaterials.Add(mat);

            Debug.Log($"VATAnimationManager: Created VAT material with {vatData.FrameCount} frames, {vatData.VertexCount} vertices");

            return mat;
        }

        /// <summary>
        /// Gets or creates a VAT material for the specified index.
        /// </summary>
        public Material GetOrCreateMaterial(int index)
        {
            if (index < 0 || index >= VATAssets.Count)
            {
                Debug.LogError($"VATAnimationManager: Invalid VAT asset index {index}");
                return null;
            }

            // Create material if needed
            while (_instancedMaterials.Count <= index)
            {
                _instancedMaterials.Add(null);
            }

            if (_instancedMaterials[index] == null)
            {
                _instancedMaterials[index] = CreateVATMaterial(VATAssets[index]);
            }

            return _instancedMaterials[index];
        }

        /// <summary>
        /// Adds a VAT asset and returns its index.
        /// </summary>
        public int AddVATAsset(VATData vatData)
        {
            VATAssets.Add(vatData);
            return VATAssets.Count - 1;
        }

        private void OnDestroy()
        {
            // Cleanup instanced materials
            foreach (var mat in _instancedMaterials)
            {
                if (mat != null)
                {
                    Destroy(mat);
                }
            }
            _instancedMaterials.Clear();

            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}
