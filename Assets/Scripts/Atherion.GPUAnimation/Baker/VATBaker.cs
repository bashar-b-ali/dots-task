using UnityEngine;
using System.Collections.Generic;

namespace Atherion.GPUAnimation
{
    /// <summary>
    /// Vertex Animation Texture (VAT) Baker.
    /// Bakes skeletal animation into textures that can be read by shaders.
    /// This allows animation to run entirely on the GPU with zero CPU cost.
    /// </summary>
    public class VATBaker : MonoBehaviour
    {
        [Header("Model Setup")]
        [Tooltip("The animated model to bake (must have SkinnedMeshRenderer)")]
        public GameObject SourceModel;

        [Tooltip("Animation clip to bake (auto-detected if not set)")]
        public AnimationClip AnimationClip;

        [Header("Bake Settings")]
        [Tooltip("Number of frames to bake")]
        [Range(4, 120)]
        public int FrameCount = 30;

        [Tooltip("Texture format for position data")]
        public TextureFormat PositionFormat = TextureFormat.RGBAHalf;

        [Header("Output")]
        [Tooltip("Baked position texture (vertex positions per frame)")]
        public Texture2D PositionTexture;

        [Tooltip("Baked normal texture (vertex normals per frame)")]
        public Texture2D NormalTexture;

        [Tooltip("The base mesh (T-pose or first frame)")]
        public Mesh BaseMesh;

        [Tooltip("Baked VAT data asset")]
        public VATData BakedVATData;

        [Header("Mesh Bounds")]
        [Tooltip("Minimum bounds of all animation frames")]
        public Vector3 BoundsMin;

        [Tooltip("Maximum bounds of all animation frames")]
        public Vector3 BoundsMax;

        [Header("Debug")]
        public bool DebugMode = true;

        /// <summary>
        /// Bakes the animation into VAT textures.
        /// Call this at runtime or from editor.
        /// </summary>
        public VATData BakeAnimation()
        {
            if (SourceModel == null)
            {
                Debug.LogError("VATBaker: SourceModel is not assigned!");
                return null;
            }

            // Instantiate model for baking
            GameObject modelInstance = Instantiate(SourceModel);
            modelInstance.name = "VATBaker_Temp";
            modelInstance.transform.position = Vector3.zero;
            modelInstance.transform.rotation = Quaternion.identity;
            modelInstance.SetActive(true);

            // Find SkinnedMeshRenderer
            SkinnedMeshRenderer smr = modelInstance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null)
            {
                Debug.LogError("VATBaker: No SkinnedMeshRenderer found!");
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
                Debug.LogError("VATBaker: No animation clip found!");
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
                Debug.Log($"VATBaker: Baking {FrameCount} frames, {vertexCount} vertices from '{clip.name}'");
            }

            // Create textures
            // Width = number of frames, Height = number of vertices
            PositionTexture = new Texture2D(FrameCount, vertexCount, PositionFormat, false);
            PositionTexture.name = "VAT_Position";
            PositionTexture.filterMode = FilterMode.Point; // No interpolation for vertex data
            PositionTexture.wrapMode = TextureWrapMode.Clamp;

            NormalTexture = new Texture2D(FrameCount, vertexCount, PositionFormat, false);
            NormalTexture.name = "VAT_Normal";
            NormalTexture.filterMode = FilterMode.Point;
            NormalTexture.wrapMode = TextureWrapMode.Clamp;

            // Initialize bounds
            BoundsMin = Vector3.one * float.MaxValue;
            BoundsMax = Vector3.one * float.MinValue;

            // Store initial transform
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
                    BoundsMin = Vector3.Min(BoundsMin, pos);
                    BoundsMax = Vector3.Max(BoundsMax, pos);

                    // Store position (x, y, z in RGB, w unused)
                    PositionTexture.SetPixel(frame, v, new Color(pos.x, pos.y, pos.z, 1f));

                    // Store normal (packed into RGB)
                    NormalTexture.SetPixel(frame, v, new Color(
                        normal.x * 0.5f + 0.5f,
                        normal.y * 0.5f + 0.5f,
                        normal.z * 0.5f + 0.5f,
                        1f
                    ));
                }
            }

            // Apply textures
            PositionTexture.Apply(false, false);
            NormalTexture.Apply(false, false);

            // Create base mesh (first frame)
            clip.SampleAnimation(modelInstance, 0f);
            BaseMesh = new Mesh();
            BaseMesh.name = "VAT_BaseMesh";
            smr.BakeMesh(BaseMesh, true);

            // Store UV2 with vertex index for shader
            Vector2[] uv2 = new Vector2[vertexCount];
            for (int v = 0; v < vertexCount; v++)
            {
                // Store vertex index normalized (0 to 1)
                uv2[v] = new Vector2((float)v / (vertexCount - 1), 0f);
            }
            BaseMesh.uv2 = uv2;
            BaseMesh.RecalculateBounds();

            // Cleanup
            Destroy(bakedMesh);
            Destroy(modelInstance);

            // Create VAT data
            BakedVATData = new VATData
            {
                PositionTexture = PositionTexture,
                NormalTexture = NormalTexture,
                BaseMesh = BaseMesh,
                FrameCount = FrameCount,
                VertexCount = vertexCount,
                BoundsMin = BoundsMin,
                BoundsMax = BoundsMax,
                AnimationLength = clipLength
            };

            if (DebugMode)
            {
                Debug.Log($"VATBaker: Bake complete! Texture size: {FrameCount}x{vertexCount}");
                Debug.Log($"VATBaker: Bounds: {BoundsMin} to {BoundsMax}");
            }

            return BakedVATData;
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
    }

    /// <summary>
    /// Data structure holding all VAT baked data.
    /// </summary>
    [System.Serializable]
    public class VATData
    {
        public Texture2D PositionTexture;
        public Texture2D NormalTexture;
        public Mesh BaseMesh;
        public int FrameCount;
        public int VertexCount;
        public Vector3 BoundsMin;
        public Vector3 BoundsMax;
        public float AnimationLength;
    }
}
