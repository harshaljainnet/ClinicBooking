using MudBlazor;

namespace ClinicBooking.Web.Components.Layout;

public static class AppTheme
{
    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0F766E",
            Secondary = "#475569",
            AppbarBackground = "#0F766E",
            Background = "#F6F8FA",
            Surface = "#FFFFFF",
            DrawerBackground = "#FFFFFF",
            TextPrimary = "#1E293B",
            Success = "#15803D",
            Error = "#B91C1C"
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "8px" },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = ["Segoe UI", "system-ui", "-apple-system", "Helvetica", "Arial", "sans-serif"] }
        }
    };
}
