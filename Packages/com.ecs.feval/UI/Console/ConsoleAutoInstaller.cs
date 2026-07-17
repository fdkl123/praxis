using Ecs.Feval.Unity;
using UnityEngine;

namespace Ecs.Feval.Ui
{
    /// <summary>Installs the console when FevalServiceConfig.InstallConsole is set.</summary>
    internal static class ConsoleAutoInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            FevalService.OnStarted += config =>
            {
                if (config.InstallConsole)
                    FevalConsole.Install();
            };
            if (FevalService.IsRunning && FevalService.CurrentConfig?.InstallConsole == true)
                FevalConsole.Install();
        }
    }
}
