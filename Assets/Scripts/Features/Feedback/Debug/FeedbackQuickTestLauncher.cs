#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace BlockBlast.Features.Feedback.DebugTools
{
    /// <summary>
    /// Spawns the dev-only FeedbackQuickTestOverlay prefab automatically in Editor and Development Builds.
    /// Completely stripped from Release builds.
    /// </summary>
    public static class FeedbackQuickTestLauncher
    {
        private const string OverlayResourcePath = "Debug/FeedbackQuickTestOverlay";
        private static GameObject s_instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void SpawnOverlayIfMissing()
        {
            if (s_instance != null)
            {
                return;
            }

            if (Object.FindAnyObjectByType<FeedbackQuickTestController>(FindObjectsInactive.Include) != null)
            {
                return;
            }

            GameObject prefab = Resources.Load<GameObject>(OverlayResourcePath);
            if (prefab == null)
            {
                Debug.LogWarning($"[FeedbackQuickTestLauncher] Missing overlay prefab at Resources/{OverlayResourcePath}.");
                return;
            }

            s_instance = Object.Instantiate(prefab);
            s_instance.name = "[DEV] FeedbackQuickTestOverlay";
            Object.DontDestroyOnLoad(s_instance);
        }
    }
}
#endif
