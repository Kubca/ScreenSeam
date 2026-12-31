using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Markup;
using Microsoft.Win32;
using ScreenSeam.Settings;
using ScreenSeam.Ui.Wallpaper;

namespace ScreenSeam.Ui;

public partial class App : Application
{
    private const string Signal = @"Local\ScreenSeamWindow.Show";

    private Mutex? _only;

    internal static Words Words { get; private set; } = Words.LoadLanguage("en");

    internal static void SetLanguage(string language) => Words = Words.SelectLanguage(language, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));
        Appearance.SetTheme("auto");
        SetLanguage("auto");

        if (e.Args.Contains("--identify"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Desk.NameCard.ShowNames(Shutdown);
            return;
        }

        if (e.Args.Contains("--wallpaper"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            SetWallpaper(e.Args.Contains("--chosen"));
            return;
        }

        if (e.Args.Contains("--lock-screen"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            SaveLockScreen();
            return;
        }

        _only = new Mutex(true, @"Local\ScreenSeamWindow", out bool first);
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, Signal);
        if (!first)
        {
            AllowSetForegroundWindow(-1);
            show.Set();
            Shutdown();
            return;
        }

        SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(Appearance.RefreshTheme);
        DispatcherUnhandledException += (_, problem) =>
        {
            problem.Handled = true;
            WriteProblem(problem.Exception);
            (MainWindow as MainWindow)?.ShowMessage(Words["word.failed"]);
        };
        var window = new MainWindow();
        MainWindow = window;
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => Dispatcher.BeginInvoke(window.BringToFront), null, -1, false);
        window.Show();
    }

    private async void SetWallpaper(bool chosen) => Shutdown(await WallpaperSetter.ApplyWallpaper(chosen) ? 0 : 1);

    private async void SaveLockScreen() => Shutdown(await LockScreenWriter.SavePictures() ? 0 : 1);

    private static void WriteProblem(Exception problem)
    {
        try
        {
            string folder = Path.Combine(SettingsFile.UserFolder, "logs");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "window-problem.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{problem}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _only?.Dispose();
        base.OnExit(e);
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int process);
}
