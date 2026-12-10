using MudBlazor;

namespace NLDMAP.Server.Components.Shared.Layout;

public static class NldmapTheme
{
    public static MudTheme Create()
    {
        var theme = new MudTheme
        {
            LayoutProperties = new LayoutProperties { DefaultBorderRadius = "12px", DrawerWidthLeft = "264px" },
            PaletteLight = new PaletteLight
            {
                Primary = "#11645D", PrimaryContrastText = "#FFFFFF",
                Secondary = "#48645E", SecondaryContrastText = "#FFFFFF",
                Background = "#F5F7F5", BackgroundGray = "#E8F0EB", Surface = "#FFFFFF",
                TextPrimary = "#192F2D", TextSecondary = "#4C625F",
                AppbarBackground = "#183E38", AppbarText = "#F0F7F3",
                DrawerBackground = "#123D39", DrawerText = "#F0F7F3", DrawerIcon = "#ACCEC3",
                Divider = "#D5E0DA", LinesDefault = "#D5E0DA",
                Success = "#267249", Warning = "#945600", Error = "#AF3135", Info = "#32698A"
            },
            PaletteDark = new PaletteDark
            {
                Primary = "#9BD6C9", PrimaryContrastText = "#102B27",
                Secondary = "#AFCAC2", SecondaryContrastText = "#172E2A",
                Background = "#141F1D", BackgroundGray = "#1C2C28", Surface = "#23312E",
                TextPrimary = "#ECF6F1", TextSecondary = "#B8CDC4",
                AppbarBackground = "#1D3430", AppbarText = "#ECF6F1",
                DrawerBackground = "#1A2F2B", DrawerText = "#ECF6F1", DrawerIcon = "#ACCEC3",
                Divider = "#3B514B", LinesDefault = "#3B514B",
                Success = "#91D2AF", Warning = "#FFD18A", Error = "#FFB2AE", Info = "#A9D3F2"
            }
        };
        theme.Typography.Default.FontFamily = ["system-ui", "-apple-system", "Segoe UI", "sans-serif"];
        return theme;
    }

}
