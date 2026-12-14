using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Lobby
{
    /// <summary>
    /// Adapts CanvasScaler.matchWidthOrHeight between portrait smartphones (match width = 0)
    /// and wider tablet aspect ratios (e.g. 3:4, 2:3 -> match ~0.5) so tall overlay cards
    /// never overflow vertically on tablets or clip horizontally on narrow 20:9 phones.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class LobbyCanvasScalerAdaptiveView : MonoBehaviour
    {
        [Tooltip("Aspect ratios (width / height) above this threshold are treated as tablets.")]
        [SerializeField] private float _tabletAspectThreshold = 0.65f;

        [Tooltip("CanvasScaler match value used on portrait smartphones (9:16, 19.5:9, 20:9).")]
        [SerializeField, Range(0f, 1f)] private float _phoneMatchWidthOrHeight = 0f;

        [Tooltip("CanvasScaler match value used on wider tablet portrait screens (3:4, 2:3).")]
        [SerializeField, Range(0f, 1f)] private float _tabletMatchWidthOrHeight = 0.5f;

        private CanvasScaler _canvasScaler;
        private Vector2Int _lastScreenSize;

        public float TabletAspectThreshold => _tabletAspectThreshold;
        public float PhoneMatchWidthOrHeight => _phoneMatchWidthOrHeight;
        public float TabletMatchWidthOrHeight => _tabletMatchWidthOrHeight;

        private void Awake()
        {
            EnsureScaler();
            ApplyForCurrentScreen(force: true);
        }

        private void OnEnable()
        {
            EnsureScaler();
            ApplyForCurrentScreen(force: true);
        }

        private void Update()
        {
            ApplyForCurrentScreen(force: false);
        }

        public void ApplyForCurrentScreen(bool force = false)
        {
            EnsureScaler();
            if (_canvasScaler == null)
            {
                return;
            }

            Vector2Int screenSize = GetCurrentScreenSize();
            if (screenSize.x <= 0 || screenSize.y <= 0)
            {
                return;
            }

            if (!force && screenSize == _lastScreenSize)
            {
                return;
            }

            _lastScreenSize = screenSize;
            float targetMatch = ComputeMatchForDimensions(screenSize.x, screenSize.y);
            if (!Mathf.Approximately(_canvasScaler.matchWidthOrHeight, targetMatch))
            {
                _canvasScaler.matchWidthOrHeight = targetMatch;
            }
        }

        public float ComputeMatchForDimensions(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                return _phoneMatchWidthOrHeight;
            }

            float aspect = (float)width / height;
            return aspect > _tabletAspectThreshold
                ? _tabletMatchWidthOrHeight
                : _phoneMatchWidthOrHeight;
        }

        private void EnsureScaler()
        {
            if (_canvasScaler == null)
            {
                _canvasScaler = GetComponent<CanvasScaler>();
            }
        }

        private static Vector2Int GetCurrentScreenSize()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                return new Vector2Int(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height);
            }
#endif
            return new Vector2Int(Screen.width, Screen.height);
        }
    }
}
