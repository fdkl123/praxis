using UnityEngine;
using UnityEngine.UI;

namespace Praxis.Ui
{
    /// <summary>
    /// Facade for the in-game console overlay. Install() once (or set
    /// PraxisServiceConfig.InstallConsole = true). Opens via: an always-visible corner
    /// button, the backquote key (desktop), or a three-finger hold (mobile, if the
    /// legacy Input backend is enabled).
    /// </summary>
    public static class PraxisConsole
    {
        private static ConsoleView s_view;
        private static GameObject s_root;

        public static bool IsInstalled => s_root != null;
        public static bool IsVisible => s_view != null && s_view.IsVisible;

        /// <summary>Creates the (hidden) console overlay, toggle button, and gesture listener.</summary>
        public static void Install()
        {
            if (s_root != null)
                return;
            s_root = new GameObject("[Praxis2Console]");
            Object.DontDestroyOnLoad(s_root);
            s_root.AddComponent<TouchActivator>();

            s_view = ConsoleView.Create(s_root.transform);
            var controller = s_root.AddComponent<ConsoleController>();
            controller.Attach(s_view);
            s_view.SetVisible(false);

            BuildToggleButton(s_root.transform);
        }

        /// <summary>
        /// Always-tappable corner button on its own overlay canvas — the reliable console
        /// entry point that works regardless of the active input backend or touch config.
        /// </summary>
        private static void BuildToggleButton(Transform parent)
        {
            var canvasGo = new GameObject("PraxisToggle", typeof(RectTransform));
            canvasGo.transform.SetParent(parent, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30001; // above the console panel itself
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var buttonGo = new GameObject("Button", typeof(RectTransform));
            buttonGo.transform.SetParent(canvasGo.transform, false);
            var rect = (RectTransform)buttonGo.transform;
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-16f, -16f);
            rect.sizeDelta = new Vector2(120f, 90f);

            var image = buttonGo.AddComponent<Image>();
            image.color = new Color(0.16f, 0.5f, 0.36f, 0.85f);
            var button = buttonGo.AddComponent<Button>();
            button.onClick.AddListener(Toggle);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(buttonGo.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var label = labelGo.AddComponent<UnityEngine.UI.Text>();
            label.font = ConsoleView.BuiltinFont();
            label.text = ">_";
            label.fontSize = 40;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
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
