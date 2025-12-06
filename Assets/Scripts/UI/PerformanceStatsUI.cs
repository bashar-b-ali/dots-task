using UnityEngine;
using Unity.Entities;
using Atherion.Core.Runtime;

namespace Atherion.UI
{
    /// <summary>
    /// Displays performance statistics including FPS, entity count, and frame time.
    /// Uses OnGUI for simplicity and minimal overhead.
    /// </summary>
    public class PerformanceStatsUI : MonoBehaviour
    {
        [Header("Display Settings")]
        [Tooltip("Update interval for FPS calculation (seconds)")]
        public float UpdateInterval = 0.5f;

        [Tooltip("Font size for the stats display")]
        public int FontSize = 18;

        [Tooltip("Text color for stats")]
        public Color TextColor = Color.white;

        [Tooltip("Background color for stats panel")]
        public Color BackgroundColor = new Color(0f, 0f, 0f, 0.7f);

        [Header("Position")]
        [Tooltip("Padding from screen edge")]
        public float Padding = 10f;

        private float _fps;
        private float _frameTime;
        private float _minFps = float.MaxValue;
        private float _maxFps = float.MinValue;
        private int _entityCount;

        private float _accumulatedTime;
        private int _frameCount;
        private float _nextUpdateTime;

        private GUIStyle _textStyle;
        private GUIStyle _backgroundStyle;
        private Texture2D _backgroundTexture;

        private EntityQuery _entityQuery;
        private bool _queryInitialized;

        private void Start()
        {
            _nextUpdateTime = Time.realtimeSinceStartup + UpdateInterval;
            CreateStyles();
        }

        private void CreateStyles()
        {
            // Create background texture
            _backgroundTexture = new Texture2D(1, 1);
            _backgroundTexture.SetPixel(0, 0, BackgroundColor);
            _backgroundTexture.Apply();

            _backgroundStyle = new GUIStyle();
            _backgroundStyle.normal.background = _backgroundTexture;

            _textStyle = new GUIStyle();
            _textStyle.fontSize = FontSize;
            _textStyle.normal.textColor = TextColor;
            _textStyle.padding = new RectOffset(10, 10, 5, 5);
        }

        private void Update()
        {
            // Accumulate frame time
            _accumulatedTime += Time.unscaledDeltaTime;
            _frameCount++;

            // Update stats at interval
            if (Time.realtimeSinceStartup >= _nextUpdateTime)
            {
                _fps = _frameCount / _accumulatedTime;
                _frameTime = _accumulatedTime / _frameCount * 1000f; // Convert to ms

                // Track min/max FPS (after warmup)
                if (Time.realtimeSinceStartup > 2f)
                {
                    _minFps = Mathf.Min(_minFps, _fps);
                    _maxFps = Mathf.Max(_maxFps, _fps);
                }

                // Reset counters
                _accumulatedTime = 0f;
                _frameCount = 0;
                _nextUpdateTime = Time.realtimeSinceStartup + UpdateInterval;

                // Update entity count
                UpdateEntityCount();
            }
        }

        private void UpdateEntityCount()
        {
            if (World.DefaultGameObjectInjectionWorld == null)
                return;

            var entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;

            if (!_queryInitialized)
            {
                _entityQuery = entityManager.CreateEntityQuery(typeof(SwarmEntityTag));
                _queryInitialized = true;
            }

            _entityCount = _entityQuery.CalculateEntityCount();
        }

        private void OnGUI()
        {
            if (_textStyle == null)
                CreateStyles();

            // Build stats string
            string statsText = BuildStatsText();

            // Calculate size
            GUIContent content = new GUIContent(statsText);
            Vector2 size = _textStyle.CalcSize(content);
            size.x += 20f;
            size.y += 10f;

            // Draw background
            Rect backgroundRect = new Rect(Padding, Padding, size.x, size.y);
            GUI.Box(backgroundRect, GUIContent.none, _backgroundStyle);

            // Draw text
            Rect textRect = new Rect(Padding, Padding, size.x, size.y);
            GUI.Label(textRect, statsText, _textStyle);

            // Draw controls help at bottom
            DrawControlsHelp();
        }

        private string BuildStatsText()
        {
            // Color code FPS
            string fpsColor = _fps >= 60f ? "#00FF00" : (_fps >= 30f ? "#FFFF00" : "#FF0000");

            string stats = $"<b>Performance Stats</b>\n" +
                          $"FPS: <color={fpsColor}>{_fps:F1}</color>\n" +
                          $"Frame Time: {_frameTime:F2} ms\n" +
                          $"Min/Max FPS: {_minFps:F1} / {_maxFps:F1}\n" +
                          $"Entities: {_entityCount:N0}";

            return stats;
        }

        private void DrawControlsHelp()
        {
            string controlsText = "Controls: WASD - Move | Mouse Right - Look | Scroll - Zoom | Shift - Sprint | Q/E - Up/Down";

            GUIStyle helpStyle = new GUIStyle(_textStyle);
            helpStyle.fontSize = 14;
            helpStyle.alignment = TextAnchor.LowerLeft;

            GUIContent content = new GUIContent(controlsText);
            Vector2 size = helpStyle.CalcSize(content);

            float y = Screen.height - size.y - Padding - 10f;
            Rect backgroundRect = new Rect(Padding, y, size.x + 20f, size.y + 10f);
            GUI.Box(backgroundRect, GUIContent.none, _backgroundStyle);

            Rect textRect = new Rect(Padding, y, size.x + 20f, size.y + 10f);
            GUI.Label(textRect, controlsText, helpStyle);
        }

        private void OnDestroy()
        {
            if (_backgroundTexture != null)
            {
                Destroy(_backgroundTexture);
            }
        }

        /// <summary>
        /// Reset min/max FPS tracking.
        /// </summary>
        public void ResetMinMaxFPS()
        {
            _minFps = float.MaxValue;
            _maxFps = float.MinValue;
        }
    }
}
