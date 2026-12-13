using System;
using BlockBlast.Features.GameFlow.Navigation;
using BlockBlast.Features.GameFlow.State;
#if UNITY_EDITOR
using BlockBlast.Features.GameFlow.EditorSupport;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;

public class Bootstrapper : MonoBehaviour
{
    [Header("Scene Configuration")]
    [Tooltip("Logical route destination to load after bootstrap initialization.")]
    [SerializeField] private GameSceneRoute _targetRoute = GameSceneRoute.Intro;

    [Tooltip("Presentation mode for initial scene transition.")]
    [SerializeField] private SceneTransitionPresentation _presentation = SceneTransitionPresentation.None;

    [Tooltip("Minimum visible duration in seconds for the initial transition.")]
    [SerializeField] private float _minimumVisibleDuration = 0f;

    [Header("Visual Clear Configuration")]
    [Tooltip("Clear color used by the bootstrap camera to prevent stale GPU framebuffer artifacts from previous play sessions.")]
    [SerializeField] private Color _clearColor = new Color(0.12f, 0.13f, 0.16f, 1f);

    private Camera _bootstrapCamera;
    private AudioListener _bootstrapAudioListener;
    private bool _bootstrapCameraWasEnabled;
    private bool _bootstrapPresentationSuppressed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeDOTweenCapacity()
    {
        DG.Tweening.DOTween.SetTweensCapacity(1000, 400);
    }

    private void Awake()
    {
        EnsureBootstrapCamera();
        _bootstrapCamera = GetComponentInChildren<Camera>(true);
        _bootstrapAudioListener = GetComponentInChildren<AudioListener>(true);
        SceneManager.sceneLoaded += HandleSceneLoaded;
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
        SyncBootstrapAudioListener();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
    }

    private async void Start()
    {
        try
        {
            GameSceneRoute targetRoute = ResolveTargetRoute();

            if (!ServiceLocator.TryGet<IGameFlowStateService>(out var flowService) || flowService == null)
            {
                Debug.LogError("[Bootstrapper] IGameFlowStateService not found in ServiceLocator. Ensure SceneServices prefab is initialized.", this);
                return;
            }

            if (UsesAdditiveComposition(targetRoute))
            {
                SuppressBootstrapPresentation();
            }

            GameFlowIntent intent = targetRoute switch
            {
                GameSceneRoute.Intro => GameFlowIntent.InitializeIntro,
                GameSceneRoute.Lobby => GameFlowIntent.InitializeLobby,
                GameSceneRoute.Play => GameFlowIntent.InitializePlay,
                _ => GameFlowIntent.InitializeIntro
            };

            var result = await flowService.RequestAsync(intent);
            SyncBootstrapAudioListener();
            if (!result.IsSuccess)
            {
                RestoreBootstrapPresentation();
                Debug.LogError($"[Bootstrapper] Failed to initialize route '{targetRoute}' via intent '{intent}': {result.RejectionReason}", this);
            }
        }
        catch (Exception ex)
        {
            RestoreBootstrapPresentation();
            Debug.LogException(ex, this);
        }
    }

    private static bool UsesAdditiveComposition(GameSceneRoute route)
    {
        return route == GameSceneRoute.Lobby || route == GameSceneRoute.Play;
    }

    private void SuppressBootstrapPresentation()
    {
        if (_bootstrapPresentationSuppressed)
        {
            return;
        }

        if (_bootstrapCamera != null)
        {
            _bootstrapCameraWasEnabled = _bootstrapCamera.enabled;
            _bootstrapCamera.enabled = false;
        }

        SyncBootstrapAudioListener();
        _bootstrapPresentationSuppressed = true;
    }

    private void RestoreBootstrapPresentation()
    {
        if (!_bootstrapPresentationSuppressed)
        {
            return;
        }

        if (_bootstrapCamera != null)
        {
            _bootstrapCamera.enabled = _bootstrapCameraWasEnabled;
        }

        SyncBootstrapAudioListener();
        _bootstrapPresentationSuppressed = false;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SyncBootstrapAudioListener();
    }

    private void HandleSceneUnloaded(Scene scene)
    {
        SyncBootstrapAudioListener();
    }

    private void SyncBootstrapAudioListener()
    {
        if (_bootstrapAudioListener == null || this == null)
        {
            return;
        }

        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        bool hasOtherActiveListener = false;
        for (int i = 0; i < listeners.Length; i++)
        {
            AudioListener listener = listeners[i];
            if (listener != null &&
                listener != _bootstrapAudioListener &&
                listener.enabled &&
                listener.gameObject.activeInHierarchy)
            {
                hasOtherActiveListener = true;
                break;
            }
        }

        _bootstrapAudioListener.enabled = !hasOtherActiveListener;
    }

    private GameSceneRoute ResolveTargetRoute()
    {
#if UNITY_EDITOR
        int rawProfile = UnityEditor.EditorPrefs.GetInt(
            EditorSceneLaunchOverride.ProfilePreferenceKey,
            (int)SceneQuickAccessProfile.FullFlow);
        SceneQuickAccessProfile profile = EditorSceneLaunchOverride.SanitizeProfile(rawProfile);
        return EditorSceneLaunchOverride.ResolveRoute(_targetRoute, profile);
#else
        return _targetRoute;
#endif
    }

    private void EnsureBootstrapCamera()
    {
        if (Camera.main == null && FindAnyObjectByType<Camera>() == null)
        {
            GameObject camObj = new GameObject("Bootstrap Camera");
            camObj.transform.SetParent(transform);
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = _clearColor;
            cam.cullingMask = 0; // Clear framebuffer without rendering any geometry
        }
    }
}
