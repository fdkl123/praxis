using System;
using Ecs.Feval.Evaluation;
using Ecs.Feval.Pipeline;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ecs.Feval.Unity
{
    /// <summary>
    /// Static facade for the embedded runtime service. API-shape parity with the old
    /// EvaluationService for easy migration: Start/Stop/Evaluate/RegisterDumper.
    /// </summary>
    public static class FevalService
    {
        private static FevalServiceBehaviour s_instance;

        public static bool IsRunning => s_instance != null;
        public static FevalRuntime Runtime => s_instance?.Runtime;
        public static FevalServiceConfig CurrentConfig => s_instance?.Config;

        /// <summary>Raised after the service starts (higher layers hook auto-install here).</summary>
        public static event Action<FevalServiceConfig> OnStarted;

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

            RegisterUnityDefaults(s_instance.Runtime);
            OnStarted?.Invoke(config);
            return s_instance;
        }

        public static void Stop()
        {
            if (s_instance == null) return;
            Object.Destroy(s_instance.gameObject);
            s_instance = null;
        }

        /// <summary>Direct local evaluation on the shared session. Main thread only.</summary>
        public static EvaluationResult Evaluate(string expression, EvaluationOptions options = null)
        {
            if (s_instance == null)
                throw new InvalidOperationException("[Feval2] service not started — call FevalService.Start() first");
            return s_instance.Runtime.Evaluate(expression, options);
        }

        /// <summary>Compatibility shim for the old RegisterDumper API.</summary>
        public static void RegisterDumper(Func<object, string> dumper) =>
            s_instance?.Runtime.Runtime.RegisterDumper(dumper);

        private static void RegisterUnityDefaults(FevalRuntime runtime)
        {
            runtime.MainSession.Imports.Add("UnityEngine");
            runtime.Runtime.Formatters.Register(new UnityObjectFormatter());
        }
    }

    /// <summary>Friendly rendering for common Unity types (destroyed-object aware).</summary>
    internal sealed class UnityObjectFormatter : Formatting.IFormatter
    {
        public string Format(object value, Formatting.FormatterChain chain)
        {
            switch (value)
            {
                case Object unityObject when !unityObject:
                    return $"{value.GetType().Name} (destroyed)";
                case GameObject go:
                    return $"GameObject '{go.name}' (active={go.activeInHierarchy}, components={go.GetComponents<Component>().Length})";
                case Transform t:
                    return $"Transform '{t.name}' pos={t.position} rot={t.rotation.eulerAngles} scale={t.localScale}";
                case Vector2 v2: return v2.ToString("F3");
                case Vector3 v3: return v3.ToString("F3");
                case Vector4 v4: return v4.ToString("F3");
                case Quaternion q: return $"{q.ToString("F3")} (euler {q.eulerAngles.ToString("F1")})";
                case Color c: return $"RGBA({c.r:F3}, {c.g:F3}, {c.b:F3}, {c.a:F3})";
                default:
                    return null;
            }
        }
    }
}
