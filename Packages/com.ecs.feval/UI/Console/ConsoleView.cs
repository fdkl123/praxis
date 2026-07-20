using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
// Ecs.Feval.Text (SourceText's namespace) shadows the simple name 'Text', so uGUI's
// Text widget is referenced fully-qualified as UnityEngine.UI.Text throughout this file.
using UiText = UnityEngine.UI.Text;

namespace Ecs.Feval.Ui
{
    /// <summary>
    /// Builds the whole terminal hierarchy in code — no prefab, no imported assets. Uses
    /// legacy uGUI Text/InputField with Unity's built-in font (TextMeshPro would need the
    /// "TMP Essentials" font asset imported into the project, which renders blank on device
    /// builds that skip it). Top-half overlay: output (ScrollRect + one rich-text block),
    /// input row (InputField + Run + ▲/▼ history + ✕ close).
    /// </summary>
    public sealed class ConsoleView : MonoBehaviour
    {
        public InputField Input { get; private set; }
        public UiText Output { get; private set; }
        public ScrollRect Scroll { get; private set; }

        public System.Action OnRun;
        public System.Action OnHistoryPrev;
        public System.Action OnHistoryNext;

        private Canvas _canvas;

        public static ConsoleView Create(Transform parent)
        {
            var go = new GameObject("FevalConsoleView");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<ConsoleView>();
            view.Build();
            return view;
        }

        public void SetVisible(bool visible) => _canvas.enabled = visible;
        public bool IsVisible => _canvas != null && _canvas.enabled;

        public void FocusInput()
        {
            Input.ActivateInputField();
            Input.Select();
        }

        public void ScrollToBottom()
        {
            Canvas.ForceUpdateCanvases();
            Scroll.verticalNormalizedPosition = 0f;
        }

        internal static Font BuiltinFont()
        {
            // 2022+ ships "LegacyRuntime.ttf"; older editors "Arial.ttf".
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private void Build()
        {
            EnsureEventSystem();

            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            // top-half panel
            var panel = NewRect("Panel", transform);
            var panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.color = new Color(0f, 0f, 0f, 0.86f);
            panel.anchorMin = new Vector2(0f, 0.5f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;

            const float inputRowHeight = 56f;

            // ----- output area (ScrollRect)
            var scrollRect = NewRect("Output", panel);
            scrollRect.anchorMin = new Vector2(0f, 0f);
            scrollRect.anchorMax = new Vector2(1f, 1f);
            scrollRect.offsetMin = new Vector2(8f, inputRowHeight + 4f);
            scrollRect.offsetMax = new Vector2(-8f, -8f);
            Scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            Scroll.horizontal = false;

            var viewport = NewRect("Viewport", scrollRect);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.01f); // raycast target for drag-scroll
            Scroll.viewport = viewport;

            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Scroll.content = content;

            Output = AddText(content.gameObject, "", 24);
            Output.supportRichText = true;
            Output.horizontalOverflow = HorizontalWrapMode.Wrap;
            Output.verticalOverflow = VerticalWrapMode.Overflow;
            Output.alignment = TextAnchor.LowerLeft;

            // ----- input row
            var row = NewRect("InputRow", panel);
            row.anchorMin = new Vector2(0f, 0f);
            row.anchorMax = new Vector2(1f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.offsetMin = new Vector2(8f, 4f);
            row.offsetMax = new Vector2(-8f, inputRowHeight);

            const float buttonWidth = 64f;
            Input = BuildInputField(row, rightInset: buttonWidth * 4 + 16f);
            BuildButton(row, "Run", 0, buttonWidth, () => OnRun?.Invoke());
            BuildButton(row, "▲", 1, buttonWidth, () => OnHistoryPrev?.Invoke());
            BuildButton(row, "▼", 2, buttonWidth, () => OnHistoryNext?.Invoke());
            BuildButton(row, "✕", 3, buttonWidth, () => FevalConsole.Hide());
        }

        // ---------------------------------------------------------------- widgets

        private InputField BuildInputField(RectTransform row, float rightInset)
        {
            var fieldRect = NewRect("Input", row);
            fieldRect.anchorMin = new Vector2(0f, 0f);
            fieldRect.anchorMax = new Vector2(1f, 1f);
            fieldRect.offsetMin = Vector2.zero;
            fieldRect.offsetMax = new Vector2(-rightInset, 0f);

            var background = fieldRect.gameObject.AddComponent<Image>();
            background.color = new Color(0.12f, 0.12f, 0.12f, 0.95f);

            var field = fieldRect.gameObject.AddComponent<InputField>();

            var textArea = NewRect("TextArea", fieldRect);
            Stretch(textArea, 8f, 4f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var text = AddText(NewRect("Text", textArea).gameObject, "", 26);
            Stretch((RectTransform)text.transform);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.supportRichText = false;

            var placeholder = AddText(NewRect("Placeholder", textArea).gameObject,
                "C# expression…  (:help for commands)", 26);
            Stretch((RectTransform)placeholder.transform);
            placeholder.alignment = TextAnchor.MiddleLeft;
            placeholder.color = new Color(1f, 1f, 1f, 0.25f);
            placeholder.fontStyle = FontStyle.Italic;

            field.textComponent = text;
            field.placeholder = placeholder;
            field.lineType = InputField.LineType.SingleLine;
            field.onEndEdit.AddListener(_ =>
            {
                if (Input.wasCanceled) return;
                // Enter on desktop / keyboard "done" on mobile submits
                if (!Application.isMobilePlatform ||
                    UnityEngine.Input.GetKeyDown(KeyCode.Return) ||
                    UnityEngine.Input.GetKeyDown(KeyCode.KeypadEnter))
                    OnRun?.Invoke();
            });
            return field;
        }

        private void BuildButton(RectTransform row, string label, int slotFromRight, float width,
            UnityEngine.Events.UnityAction onClick)
        {
            var rect = NewRect("Button" + label, row);
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 0.5f);
            var right = -(slotFromRight == 0 ? 0f : slotFromRight * (width + 4f));
            rect.offsetMin = new Vector2(right - width, 0f);
            rect.offsetMax = new Vector2(right, 0f);

            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.22f, 0.28f, 0.38f, 0.95f);
            var button = rect.gameObject.AddComponent<Button>();
            button.onClick.AddListener(onClick);

            var text = AddText(NewRect("Label", rect).gameObject, label, 26);
            Stretch((RectTransform)text.transform);
            text.alignment = TextAnchor.MiddleCenter;
        }

        private static UiText AddText(GameObject go, string content, int size)
        {
            var text = go.AddComponent<UiText>();
            text.font = BuiltinFont();
            text.text = content;
            text.fontSize = Screen.dpi > 350f ? Mathf.RoundToInt(size * 1.25f) : size;
            text.color = Color.white;
            return text;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect, float padX = 0f, float padY = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padX, padY);
            rect.offsetMax = new Vector2(-padX, -padY);
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null)
                return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Object.DontDestroyOnLoad(go);
        }
    }
}
