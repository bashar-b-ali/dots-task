using UnityEngine;
using UnityEditor;
using Atherion.Swarm.Authoring;
using Atherion.Camera;
using Atherion.UI;

namespace Atherion.Editor
{
    /// <summary>
    /// Editor utility for setting up a swarm simulation scene.
    /// </summary>
    public class SwarmSceneSetup : EditorWindow
    {
        [MenuItem("Atherion/Setup Swarm Scene")]
        public static void ShowWindow()
        {
            GetWindow<SwarmSceneSetup>("Swarm Scene Setup");
        }

        private void OnGUI()
        {
            GUILayout.Label("Swarm Scene Setup", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            EditorGUILayout.HelpBox(
                "This will set up the current scene for the swarm simulation.\n\n" +
                "After setup:\n" +
                "1. Create a SwarmSettings asset (Right-click > Create > Atherion > Swarm Settings)\n" +
                "2. Assign the SwarmSettings to the RuntimeSwarmSpawner\n" +
                "3. Assign a Mesh and Material to the RuntimeSwarmSpawner\n" +
                "4. Press Play!",
                MessageType.Info);

            EditorGUILayout.Space();

            if (GUILayout.Button("Setup Complete Scene", GUILayout.Height(40)))
            {
                SetupScene();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Individual Components", EditorStyles.boldLabel);

            if (GUILayout.Button("Create Ground Plane", GUILayout.Height(30)))
            {
                CreateGroundPlane();
            }

            if (GUILayout.Button("Setup Camera", GUILayout.Height(30)))
            {
                SetupCamera();
            }

            if (GUILayout.Button("Create Runtime Spawner", GUILayout.Height(30)))
            {
                CreateRuntimeSpawner();
            }

            if (GUILayout.Button("Create SwarmSettings Asset", GUILayout.Height(30)))
            {
                CreateSwarmSettingsAsset();
            }
        }

        private static void SetupScene()
        {
            CreateGroundPlane();
            SetupCamera();
            CreateRuntimeSpawner();
            CreateSwarmSettingsAsset();
            Debug.Log("Swarm scene setup complete! Assign SwarmSettings, Mesh, and Material to the RuntimeSwarmSpawner.");
        }

        private static void CreateGroundPlane()
        {
            GameObject existingGround = GameObject.Find("Ground");
            if (existingGround != null)
            {
                Debug.Log("Ground already exists, skipping creation.");
                return;
            }

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(50f, 1f, 50f);

            // Try to use URP Lit shader, fallback to Standard
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            if (shader != null)
            {
                Material groundMat = new Material(shader);
                groundMat.color = new Color(0.3f, 0.5f, 0.3f);
                ground.GetComponent<MeshRenderer>().material = groundMat;
            }

            DestroyImmediate(ground.GetComponent<MeshCollider>());
            Debug.Log("Ground plane created.");
        }

        private static void SetupCamera()
        {
            UnityEngine.Camera mainCamera = UnityEngine.Camera.main;
            if (mainCamera == null)
            {
                GameObject cameraObj = new GameObject("Main Camera");
                mainCamera = cameraObj.AddComponent<UnityEngine.Camera>();
                cameraObj.tag = "MainCamera";
                cameraObj.AddComponent<AudioListener>();
            }

            mainCamera.transform.position = new Vector3(0f, 100f, -50f);
            mainCamera.transform.rotation = Quaternion.Euler(60f, 0f, 0f);

            if (mainCamera.GetComponent<FreeCameraController>() == null)
            {
                mainCamera.gameObject.AddComponent<FreeCameraController>();
            }

            if (mainCamera.GetComponent<PerformanceStatsUI>() == null)
            {
                mainCamera.gameObject.AddComponent<PerformanceStatsUI>();
            }

            mainCamera.farClipPlane = 2000f;
            Debug.Log("Camera setup complete with FreeCameraController and PerformanceStatsUI.");
        }

        private static void CreateRuntimeSpawner()
        {
            RuntimeSwarmSpawner existingSpawner = Object.FindFirstObjectByType<RuntimeSwarmSpawner>();
            if (existingSpawner != null)
            {
                Debug.Log("RuntimeSwarmSpawner already exists, skipping creation.");
                Selection.activeGameObject = existingSpawner.gameObject;
                return;
            }

            GameObject spawner = new GameObject("RuntimeSwarmSpawner");
            var spawnerComponent = spawner.AddComponent<RuntimeSwarmSpawner>();

            // Try to assign a default cube mesh
            GameObject tempCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawnerComponent.EntityMesh = tempCube.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(tempCube);

            Selection.activeGameObject = spawner;
            Debug.Log("RuntimeSwarmSpawner created. Assign SwarmSettings and Material.");
        }

        private static void CreateSwarmSettingsAsset()
        {
            string path = "Assets/ScriptableObjects";
            if (!AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.CreateFolder("Assets", "ScriptableObjects");
            }

            string assetPath = AssetDatabase.GenerateUniqueAssetPath(path + "/SwarmSettings.asset");
            SwarmSettingsSO settings = ScriptableObject.CreateInstance<SwarmSettingsSO>();
            settings.EntityCount = 10000;
            settings.MovementSpeed = 5f;
            settings.SpawnAreaSize = 100f;
            settings.TargetReachedThreshold = 1f;

            AssetDatabase.CreateAsset(settings, assetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
            Debug.Log($"SwarmSettings asset created at {assetPath}");
        }
    }
}
