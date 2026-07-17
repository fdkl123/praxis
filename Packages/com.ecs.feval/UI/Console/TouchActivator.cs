using UnityEngine;

namespace Ecs.Feval.Ui
{
    /// <summary>
    /// Console toggle gestures: backquote key on desktop/editor, three-finger hold
    /// (0.5 s, deliberate enough to avoid gameplay accidents) on touch devices.
    /// </summary>
    public sealed class TouchActivator : MonoBehaviour
    {
        public KeyCode ToggleKey = KeyCode.BackQuote;
        public int TouchCount = 3;
        public float HoldSeconds = 0.5f;

        private float _touchHeldSince = -1f;
        private bool _fired;

        private void Update()
        {
            if (Input.GetKeyDown(ToggleKey))
            {
                FevalConsole.Toggle();
                return;
            }

            if (Input.touchCount >= TouchCount)
            {
                if (_touchHeldSince < 0f)
                {
                    _touchHeldSince = Time.unscaledTime;
                    _fired = false;
                }
                else if (!_fired && Time.unscaledTime - _touchHeldSince >= HoldSeconds)
                {
                    _fired = true;
                    FevalConsole.Toggle();
                }
            }
            else
            {
                _touchHeldSince = -1f;
                _fired = false;
            }
        }
    }
}
