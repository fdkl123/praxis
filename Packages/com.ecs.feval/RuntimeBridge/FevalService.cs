using UnityEngine;

namespace Ecs.Feval.Unity
{
    /// <summary>
    /// Static facade for the embedded runtime service.
    /// M0 skeleton: full TCP service arrives with the M1 slice.
    /// </summary>
    public static class FevalService
    {
        private static FevalServiceBehaviour s_instance;

        public static bool IsRunning => s_instance != null;

        public static FevalServiceBehaviour Start(FevalServiceConfig config = null)
        {
            config ??= new FevalServiceConfig();

            if (!Debug.isDebugBuild && !Application.isEditor && !config.ForceEnable)
            {
                Debug.LogWarning("[Feval2] Refusing to start in a non-development build. Set FevalServiceConfig.ForceEnable to override.");
                return null;
            }

            if (s_instance != null)
                return s_instance;

            var go = new GameObject("[Feval2]");
            Object.DontDestroyOnLoad(go);
            s_instance = go.AddComponent<FevalServiceBehaviour>();
            s_instance.Configure(config);
            return s_instance;
        }

        public static void Stop()
        {
            if (s_instance == null) return;
            Object.Destroy(s_instance.gameObject);
            s_instance = null;
        }
    }
}
