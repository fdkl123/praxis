using UnityEditor;
using UnityEngine.UIElements;

namespace Ecs.Feval.Editor
{
    /// <summary>
    /// Editor console window. M0 skeleton: full local/remote console lands with M2.
    /// </summary>
    public sealed class FevalConsoleWindow : EditorWindow
    {
        [MenuItem("Window/Feval Console")]
        public static void Open()
        {
            var window = GetWindow<FevalConsoleWindow>();
            window.titleContent = new UnityEngine.GUIContent("Feval Console");
            window.Show();
        }

        private void CreateGUI()
        {
            rootVisualElement.Add(new Label($"Feval2 {FevalRuntimeInfo.Version} — console UI arrives with milestone M2."));
        }
    }
}
