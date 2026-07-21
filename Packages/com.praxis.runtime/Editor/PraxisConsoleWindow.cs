using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Praxis.Errors;
using Praxis.Pipeline;
using Praxis.Transport.Protocol;
using Praxis.Transport.Tcp;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Praxis.Editor
{
    /// <summary>
    /// Window/Praxis Console — local mode evaluates directly against an in-editor runtime
    /// (works outside Play Mode, no sockets); remote mode drives any praxis endpoint via
    /// the shared PraxisClient.
    /// </summary>
    public sealed class PraxisConsoleWindow : EditorWindow
    {
        private const string HistoryPrefsKey = "ecs.praxis.history";
        private const int MaxHistory = 100;

        private enum Mode
        {
            Local,
            Remote,
        }

        private Mode _mode = Mode.Local;
        private PraxisRuntime _localRuntime;
        private PraxisClient _client;
        private string _remoteEndpoint = "127.0.0.1:9977";

        private ScrollView _output;
        private TextField _input;
        private Label _status;
        private readonly List<string> _history = new List<string>();
        private int _historyIndex = -1;

        [MenuItem("Window/Praxis Console")]
        public static void Open()
        {
            var window = GetWindow<PraxisConsoleWindow>();
            window.titleContent = new GUIContent("Praxis Console");
            window.Show();
        }

        private void CreateGUI()
        {
            LoadHistory();

            var root = rootVisualElement;
            root.style.flexDirection = FlexDirection.Column;

            // toolbar
            var toolbar = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row, flexShrink = 0, marginTop = 2, marginBottom = 2 },
            };
            var modeField = new EnumField(Mode.Local) { style = { width = 90 } };
            modeField.RegisterValueChangedCallback(evt =>
            {
                _mode = (Mode)evt.newValue;
                UpdateStatus();
            });
            toolbar.Add(modeField);

            var endpointField = new TextField { value = _remoteEndpoint, style = { flexGrow = 1 } };
            endpointField.RegisterValueChangedCallback(evt => _remoteEndpoint = evt.newValue);
            toolbar.Add(endpointField);

            var discoverButton = new Button(() => _ = DiscoverAsync()) { text = "Discover" };
            toolbar.Add(discoverButton);
            var connectButton = new Button(() => _ = ConnectAsync()) { text = "Connect" };
            toolbar.Add(connectButton);
            var clearButton = new Button(() => _output.Clear()) { text = "Clear" };
            toolbar.Add(clearButton);
            root.Add(toolbar);

            _status = new Label("local mode — evaluates inside this Editor process")
            {
                style = { unityFontStyleAndWeight = FontStyle.Italic, flexShrink = 0, marginLeft = 4 },
            };
            root.Add(_status);

            // output
            _output = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1 } };
            root.Add(_output);

            // input row
            var inputRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexShrink = 0 } };
            _input = new TextField { multiline = true, style = { flexGrow = 1, minHeight = 40 } };
            _input.RegisterCallback<KeyDownEvent>(OnInputKeyDown, TrickleDown.TrickleDown);
            inputRow.Add(_input);
            var runButton = new Button(() => _ = RunAsync()) { text = "Run", style = { width = 60 } };
            inputRow.Add(runButton);
            root.Add(inputRow);

            AppendLine("Praxis2 " + PraxisRuntimeInfo.Version + " — Enter runs, Shift+Enter for a new line, ↑/↓ history", LineKind.Info);
        }

        private void OnInputKeyDown(KeyDownEvent evt)
        {
            if ((evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) && !evt.shiftKey)
            {
                evt.StopImmediatePropagation();
                evt.PreventDefault();
                _ = RunAsync();
            }
            else if (evt.keyCode == KeyCode.UpArrow && evt.ctrlKey)
            {
                NavigateHistory(-1);
                evt.StopImmediatePropagation();
            }
            else if (evt.keyCode == KeyCode.DownArrow && evt.ctrlKey)
            {
                NavigateHistory(1);
                evt.StopImmediatePropagation();
            }
        }

        private void NavigateHistory(int direction)
        {
            if (_history.Count == 0) return;
            _historyIndex = Mathf.Clamp(_historyIndex + direction, 0, _history.Count - 1);
            _input.value = _history[_historyIndex];
        }

        private async Task RunAsync()
        {
            var text = _input.value;
            if (string.IsNullOrWhiteSpace(text))
                return;

            _input.value = "";
            RememberHistory(text);
            AppendLine("> " + text, LineKind.Input);

            if (_mode == Mode.Local)
                RunLocal(text);
            else
                await RunRemoteAsync(text);
        }

        private void RunLocal(string text)
        {
            _localRuntime ??= CreateLocalRuntime();
            try
            {
                var result = _localRuntime.Evaluate(text, new EvaluationOptions { TimeoutMs = 30000 });
                AppendLine(result.HasValue ? result.Formatted : "(no return value)", LineKind.Result);
            }
            catch (PraxisException ex)
            {
                AppendLine(ex.Render(new Text.SourceText(text)), LineKind.Error);
            }
            catch (Exception ex)
            {
                AppendLine($"{ex.GetType().Name}: {ex.Message}", LineKind.Error);
            }
        }

        private static PraxisRuntime CreateLocalRuntime() =>
            new PraxisRuntime(initialUsings: new[]
            {
                "System", "System.Linq", "System.Collections.Generic", "UnityEngine", "UnityEditor",
            });

        private async Task RunRemoteAsync(string text)
        {
            if (_client == null || !_client.IsConnected)
            {
                if (!await ConnectAsync())
                    return;
            }

            try
            {
                var result = await _client.EvaluateAsync(text, timeoutMs: 30000);
                if (result.Ok)
                    AppendLine(result.HasReturn ? result.Result : "(no return value)", LineKind.Result);
                else
                    AppendLine($"[{result.Error?.Kind}] {result.Error?.Message}", LineKind.Error);
            }
            catch (Exception ex)
            {
                AppendLine($"connection error: {ex.Message}", LineKind.Error);
            }
        }

        private async Task<bool> ConnectAsync()
        {
            var colon = _remoteEndpoint.LastIndexOf(':');
            var host = colon > 0 ? _remoteEndpoint.Substring(0, colon) : _remoteEndpoint;
            var port = colon > 0 && int.TryParse(_remoteEndpoint.Substring(colon + 1), out var p)
                ? p
                : ProtocolConstants.DefaultTcpPort;

            _client?.Dispose();
            _client = new PraxisClient();
            try
            {
                await _client.ConnectAsync(host, port);
                var hello = _client.ServerHello;
                _status.text = $"remote: {hello.App} on {hello.Device} ({hello.Platform}, Unity {hello.UnityVersion})";
                AppendLine($"connected to {host}:{port}", LineKind.Info);
                return true;
            }
            catch (Exception ex)
            {
                AppendLine($"cannot connect to {host}:{port}: {ex.Message}", LineKind.Error);
                return false;
            }
        }

        private async Task DiscoverAsync()
        {
            AppendLine("discovering praxis endpoints…", LineKind.Info);
            var found = await Transport.Discovery.PraxisDiscovery.DiscoverAsync(2000);
            if (found.Count == 0)
            {
                AppendLine("no endpoints found (UDP may be blocked — enter the IP manually)", LineKind.Error);
                return;
            }
            foreach (var announce in found)
                AppendLine($"  {announce.Ip}:{announce.Port}  {announce.Device}  {announce.App} ({announce.Platform})", LineKind.Result);
            _remoteEndpoint = $"{found[0].Ip}:{found[0].Port}";
            rootVisualElement.Q<TextField>().value = _remoteEndpoint;
        }

        private void UpdateStatus()
        {
            _status.text = _mode == Mode.Local
                ? "local mode — evaluates inside this Editor process"
                : $"remote mode — {_remoteEndpoint}";
        }

        // ---------------------------------------------------------------- output & history

        private enum LineKind
        {
            Input,
            Result,
            Error,
            Info,
        }

        private void AppendLine(string text, LineKind kind)
        {
            var label = new Label(text)
            {
                style =
                {
                    whiteSpace = WhiteSpace.Normal,
                    marginLeft = 4,
                    color = kind switch
                    {
                        LineKind.Input => new Color(0.55f, 0.85f, 0.55f),
                        LineKind.Error => new Color(0.95f, 0.45f, 0.45f),
                        LineKind.Info => new Color(0.6f, 0.6f, 0.6f),
                        _ => Color.white,
                    },
                },
            };
            label.selection.isSelectable = true;
            _output.Add(label);
            _output.schedule.Execute(() => _output.ScrollTo(label));
        }

        private void RememberHistory(string text)
        {
            _history.Remove(text);
            _history.Add(text);
            while (_history.Count > MaxHistory)
                _history.RemoveAt(0);
            _historyIndex = _history.Count;
            EditorPrefs.SetString(HistoryPrefsKey, string.Join(HistorySeparator.ToString(), _history));
        }

        private const char HistorySeparator = '';

        private void LoadHistory()
        {
            _history.Clear();
            var stored = EditorPrefs.GetString(HistoryPrefsKey, "");
            if (!string.IsNullOrEmpty(stored))
                _history.AddRange(stored.Split(HistorySeparator));
            _historyIndex = _history.Count;
        }

        private void OnDisable()
        {
            _client?.Dispose();
            _client = null;
        }
    }
}
