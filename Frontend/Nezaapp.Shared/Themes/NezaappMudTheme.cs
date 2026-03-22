using MudBlazor;

namespace Nezaapp.Shared.Themes;

public static class NezaappMudTheme
{
    public static MudTheme Default { get; } = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0f766e",
            Secondary = "#f97316",
            Background = "#f5efe6",
            Surface = "#fffdf8",
            DrawerBackground = "#082f49",
            DrawerText = "#f8fafc",
            DrawerIcon = "#f59e0b",
            AppbarBackground = "#082f49",
            AppbarText = "#f8fafc",
            TextPrimary = "#0f172a",
            TextSecondary = "#475569",
            Success = "#15803d",
            Warning = "#d97706"
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "6px",
            DrawerWidthLeft = "300px",
            AppbarHeight = "76px"
        }
    };
}
