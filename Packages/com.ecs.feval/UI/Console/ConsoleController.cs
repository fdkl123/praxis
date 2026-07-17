using System;
using Ecs.Feval.Errors;
using Ecs.Feval.Pipeline;
using Ecs.Feval.Unity;
using UnityEngine;

namespace Ecs.Feval.Ui
{
    /// <summary>
    /// Glue between the view, the history, and the embedded runtime. Evaluates on the
    /// shared session (same variables a remote CLI/agent sees — deliberate, for
    /// collaborative debugging). ':'-prefixed input runs meta-commands.
    /// </summary>
    public sealed class ConsoleController : MonoBehaviour
    {
        private ConsoleView _view;
        private OutputBuffer _buffer;
        private InputHistory _history;
        private bool _echoLogs;

        internal void Attach(ConsoleView view)
        {
            _view = view;
            _buffer = new OutputBuffer();
            _history = new InputHistory();

            _buffer.Changed += RefreshOutput;
            _view.OnRun = Run;
            _view.OnHistoryPrev = () => SetInput(_history.Previous());
            _view.OnHistoryNext = () => SetInput(_history.Next());

            _buffer.Append($"Feval2 {FevalRuntimeInfo.Version} — :help for commands", ConsoleLineKind.Info);
        }

        private void OnEnable() => Application.logMessageReceived += OnLogMessage;
        private void OnDisable() => Application.logMessageReceived -= OnLogMessage;

        private void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            if (!_echoLogs || _buffer == null)
                return;
            var kind = type switch
            {
                LogType.Warning => ConsoleLineKind.LogWarning,
                LogType.Error or LogType.Exception or LogType.Assert => ConsoleLineKind.LogError,
                _ => ConsoleLineKind.Log,
            };
            _buffer.Append(condition, kind);
        }

        private void SetInput(string text)
        {
            if (text == null) return;
            _view.Input.text = text;
            _view.Input.caretPosition = text.Length;
            _view.FocusInput();
        }

        private void Run()
        {
            var text = _view.Input.text;
            if (string.IsNullOrWhiteSpace(text))
                return;
            text = text.Trim();

            _view.Input.text = "";
            _history.Remember(text);
            _buffer.Append("> " + text, ConsoleLineKind.Input);

            if (text.StartsWith(":", StringComparison.Ordinal))
            {
                RunMetaCommand(text.Substring(1).Trim());
            }
            else
            {
                Evaluate(text);
            }
            _view.FocusInput();
        }

        private void Evaluate(string text)
        {
            if (!FevalService.IsRunning)
            {
                _buffer.Append("Feval2 service is not running — call FevalService.Start() first", ConsoleLineKind.Error);
                return;
            }

            try
            {
                var result = FevalService.Evaluate(text, new EvaluationOptions { TimeoutMs = 30000 });
                _buffer.Append(result.HasValue ? result.Formatted : "(no return value)", ConsoleLineKind.Result);
            }
            catch (FevalException ex)
            {
                _buffer.Append(ex.Render(new Text.SourceText(text)), ConsoleLineKind.Error);
            }
            catch (Exception ex)
            {
                _buffer.Append($"{ex.GetType().Name}: {ex.Message}", ConsoleLineKind.Error);
            }
        }

        private void RunMetaCommand(string command)
        {
            switch (command)
            {
                case "clear":
                    _buffer.Clear();
                    break;
                case "help":
                    _buffer.Append(":clear      clear the output", ConsoleLineKind.Info);
                    _buffer.Append(":log on|off echo Unity log into the console", ConsoleLineKind.Info);
                    _buffer.Append(":help       this text", ConsoleLineKind.Info);
                    _buffer.Append("anything else is evaluated as C# — vars persist; `expr dumps verbosely", ConsoleLineKind.Info);
                    break;
                case "log on":
                    _echoLogs = true;
                    _buffer.Append("Unity log echo: on", ConsoleLineKind.Info);
                    break;
                case "log off":
                    _echoLogs = false;
                    _buffer.Append("Unity log echo: off", ConsoleLineKind.Info);
                    break;
                default:
                    _buffer.Append($"unknown command ':{command}' — :help lists commands", ConsoleLineKind.Error);
                    break;
            }
        }

        private void RefreshOutput()
        {
            _view.Output.text = _buffer.RenderRichText();
            _view.ScrollToBottom();
        }
    }
}
