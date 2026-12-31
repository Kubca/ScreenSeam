using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using ScreenSeam.Settings;

namespace ScreenSeam.Ui;

internal static class Appearance
{
    private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private static ResourceDictionary? s_colors;
    private static string s_wanted = "auto";

    public static bool Dark { get; private set; }

    public static bool TransparencyOn { get; } = ReadWindowsValue("EnableTransparency") != 0;

    public static bool Motion => SystemParameters.ClientAreaAnimation;

    public static event Action? Changed;

    public static void SetTheme(string look)
    {
        s_wanted = look;
        bool dark = look.Equals(nameof(ThemeMode.Dark), StringComparison.OrdinalIgnoreCase) ||
            (!look.Equals(nameof(ThemeMode.Light), StringComparison.OrdinalIgnoreCase) && ReadWindowsValue("AppsUseLightTheme") == 0);
        if (s_colors is not null && dark == Dark)
        {
            return;
        }

        Dark = dark;
        ResourceDictionary colors = LoadColors(dark);
        var all = Application.Current.Resources.MergedDictionaries;
        all.Insert(0, colors);
        if (s_colors is not null)
        {
            all.Remove(s_colors);
        }

        s_colors = colors;
        Changed?.Invoke();
    }

    public static ResourceDictionary LoadColors(bool dark) =>
        new() { Source = new Uri($"pack://application:,,,/ScreenSeamWindow;component/Theme/{(dark ? "Dark" : "Light")}.xaml") };

    public static void RefreshTheme() => SetTheme(s_wanted);

    public static Brush GetBrush(string name) => (Brush)Application.Current.Resources[name];

    public static Color GetColor(string name) => ((SolidColorBrush)Application.Current.Resources[name]).Color;

    private static int ReadWindowsValue(string name)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Personalize);
        return key?.GetValue(name) as int? ?? 1;
    }
}
