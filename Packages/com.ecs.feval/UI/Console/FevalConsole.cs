namespace Ecs.Feval.Ui
{
    /// <summary>
    /// Facade for the in-game console overlay.
    /// M0 skeleton: the terminal UI lands with the M3 milestone.
    /// </summary>
    public static class FevalConsole
    {
        public static bool IsVisible { get; private set; }

        public static void Show() => IsVisible = true;
        public static void Hide() => IsVisible = false;
        public static void Toggle()
        {
            if (IsVisible) Hide();
            else Show();
        }
    }
}
