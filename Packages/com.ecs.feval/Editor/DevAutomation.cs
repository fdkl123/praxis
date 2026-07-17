using UnityEditor;

namespace Ecs.Feval.Editor
{
    /// <summary>Headless dev hooks: `Unity -batchmode -executeMethod Ecs.Feval.Editor.DevAutomation.EnterPlay`.</summary>
    public static class DevAutomation
    {
        public static void EnterPlay()
        {
            EditorApplication.EnterPlaymode();
        }
    }
}
