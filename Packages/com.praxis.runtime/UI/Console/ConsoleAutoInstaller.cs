using Praxis.Unity;
using UnityEngine;

namespace Praxis.Ui
{
    /// <summary>Installs the console when PraxisServiceConfig.InstallConsole is set.</summary>
    internal static class ConsoleAutoInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            PraxisService.OnStarted += config =>
            {
                if (config.InstallConsole)
                    PraxisConsole.Install();
            };
            if (PraxisService.IsRunning && PraxisService.CurrentConfig?.InstallConsole == true)
                PraxisConsole.Install();
        }
    }
}
