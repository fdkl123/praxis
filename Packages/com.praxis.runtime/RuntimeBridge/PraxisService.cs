using System;
using Praxis.Evaluation;
using Praxis.Pipeline;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Praxis.Unity
{
    /// <summary>
    /// Static facade for the embedded runtime service. API-shape parity with the old
    /// EvaluationService for easy migration: Start/Stop/Evaluate/RegisterDumper.
    /// </summary>
    public static class PraxisService
    {
        private static PraxisServiceBehaviour s_instance;

        public static bool IsRunning => s_instance != null;
        public static PraxisRuntime Runtime => s_instance?.Runtime;
        public static PraxisServiceConfig CurrentConfig => s_instance?.Config;

        /// <summary>Raised after the service starts (higher layers hook auto-install here).</summary>
        public static event Action<PraxisServiceConfig> OnStarted;

        public static PraxisServiceBehaviour Start(PraxisServiceConfig config = null)
        {
            config ??= new PraxisServiceConfig();

            if (!Debug.isDebugBuild && !Application.isEditor && !config.ForceEnable)
            {
                Debug.LogWarning("[Praxis2] Refusing to start in a non-development build. Set PraxisServiceConfig.ForceEnable to override.");
                return null;
            }

            if (s_instance != null)
                return s_instance;

            var go = new GameObject("[Praxis2]");
            Object.DontDestroyOnLoad(go);
            s_instance = go.AddComponent<PraxisServiceBehaviour>();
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
                throw new InvalidOperationException("[Praxis2] service not started — call PraxisService.Start() first");
            return s_instance.Runtime.Evaluate(expression, options);
        }

        /// <summary>Compatibility shim for the old RegisterDumper API.</summary>
        public static void RegisterDumper(Func<object, string> dumper) =>
            s_instance?.Runtime.Runtime.RegisterDumper(dumper);

        private static void RegisterUnityDefaults(PraxisRuntime runtime)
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
