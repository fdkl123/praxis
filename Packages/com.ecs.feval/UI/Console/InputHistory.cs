using System.Collections.Generic;
using UnityEngine;

namespace Ecs.Feval.Ui
{
    /// <summary>Command history persisted to PlayerPrefs (last 100, survives restarts).</summary>
    public sealed class InputHistory
    {
        private const string PrefsKey = "ecs.feval.console.history";
        private const char Separator = '';
        private const int MaxEntries = 100;

        private readonly List<string> _entries = new List<string>();
        private int _cursor;

        public InputHistory()
        {
            var stored = PlayerPrefs.GetString(PrefsKey, "");
            if (!string.IsNullOrEmpty(stored))
                _entries.AddRange(stored.Split(Separator));
            _cursor = _entries.Count;
        }

        public void Remember(string command)
        {
            if (string.IsNullOrWhiteSpace(command))
                return;
            _entries.Remove(command);
            _entries.Add(command);
            while (_entries.Count > MaxEntries)
                _entries.RemoveAt(0);
            _cursor = _entries.Count;
            PlayerPrefs.SetString(PrefsKey, string.Join(Separator.ToString(), _entries));
            PlayerPrefs.Save();
        }

        public string Previous()
        {
            if (_entries.Count == 0) return null;
            _cursor = Mathf.Max(0, _cursor - 1);
            return _entries[_cursor];
        }

        public string Next()
        {
            if (_entries.Count == 0) return null;
            _cursor = Mathf.Min(_entries.Count, _cursor + 1);
            return _cursor == _entries.Count ? "" : _entries[_cursor];
        }
    }
}
