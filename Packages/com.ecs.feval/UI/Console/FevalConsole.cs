using UnityEngine;

namespace Ecs.Feval.Ui
{
    /// <summary>
    /// Facade for the in-game console overlay. Install() once (or set
    /// FevalServiceConfig.InstallConsole = true); toggle with backquote / three-finger hold.
    /// </summary>
    public static class FevalConsole
    {
        private static ConsoleView s_view;
        private static GameObject s_root;

        public static bool IsInstalled => s_root != null;
        public static bool IsVisible => s_view != null && s_view.IsVisible;

        /// <summary>Creates the (hidden) console overlay and its toggle gesture listener.</summary>
        public static void Install()
        {
            if (s_root != null)
                return;
            s_root = new GameObject("[Feval2Console]");
            Object.DontDestroyOnLoad(s_root);
            s_root.AddComponent<TouchActivator>();

            s_view = ConsoleView.Create(s_root.transform);
            var controller = s_root.AddComponent<ConsoleController>();
            controller.Attach(s_view);
            s_view.SetVisible(false);
        }

        public static void Show()
        {
            Install();
            s_view.SetVisible(true);
            s_view.FocusInput();
        }

        public static void Hide() => s_view?.SetVisible(false);

        public static void Toggle()
        {
            if (IsVisible) Hide();
            else Show();
        }

        public static void Uninstall()
        {
            if (s_root == null) return;
            Object.Destroy(s_root);
            s_root = null;
            s_view = null;
        }
    }
}
