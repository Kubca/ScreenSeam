using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ScreenSeam.Settings;
using ScreenSeam.Ui.Parts;

namespace ScreenSeam.Ui.Pages;

internal sealed class AppPage : Page
{
    private static readonly Dictionary<string, string> Names = new()
    {
        ["en"] = "English",
        ["cs"] = "Čeština",
        ["de"] = "Deutsch",
        ["pl"] = "Polski",
        ["tr"] = "Türkçe",
    };

    private readonly Action<string> _say;

    public AppPage(ProgramLink link, Action<string> say)
        : base(link, App.Words["app.title"])
    {
        _say = say;
        AddSwitch("app.startWithWindows", "fail.permission");
        AddSwitch("app.asAdministrator", "fail.permission");
        AddSwitch("app.trayIcon");
        AddChoice("app.look");
        AddLanguageRow();
        AddSwitch("app.patience");

        AddSection(App.Words["app.keys"]);
        AddShortcutRow("keys.toggle");
        AddShortcutRow("keys.findCursor");
        AddShortcutRow("keys.nextDisplay");
        AddShortcutRow("keys.wake");

        AddSection(App.Words["app.data"]);
        AddRow(App.Words["app.export"], null, UiFactory.CreateButton(App.Words["app.export.do"], ExportSettings));
        AddRow(App.Words["app.import"], null, UiFactory.CreateButton(App.Words["app.import.do"], ImportSettings));
        AddRow(App.Words["app.log"], null, UiFactory.CreateButton(App.Words["app.log.do"], OpenLogFolder));
        AddSwitch("app.detailedLog");

        TextBlock about = UiFactory.CreateText(string.Empty, 13, "Muted", wrap: true).SetMargin(top: 48);
        AddRefresh(() => about.Text = App.Words.FormatText("app.about", (string?)link.State["version"] ?? string.Empty));
        AddElement(about);
        AddElement(UiFactory.CreateRow(
            4, UiFactory.CreateButton(App.Words["app.licences"], OpenLicences, "Quiet").SetMargin(left: -12), UiFactory.CreateButton(App.Words["app.quit"], async () => await link.SendCommand("quit"), "Risky")).SetMargin(top: 12));
    }

    private void AddLanguageRow()
    {
        var box = new ComboBox();
        box.SetResourceReference(StyleProperty, "Choices");
        box.SetName(App.Words["set.app.language"]);
        string[] all = ["auto", .. Languages.All];
        foreach (string language in all)
        {
            box.Items.Add(Names.GetValueOrDefault(language) ?? App.Words["choice.app.language.auto"]);
        }

        box.SelectionChanged += async (_, _) =>
        {
            if (!Quiet && box.SelectedIndex >= 0)
            {
                await Link.SetSetting("app.language", all[box.SelectedIndex]);
            }
        };
        AddRefresh(() => box.SelectedIndex = Array.IndexOf(all, Link.GetText("app.language")));
        AddRow(App.Words["set.app.language"], null, box);
    }

    private void AddShortcutRow(string key)
    {
        var field = new ShortcutField(App.Words["set." + key]);
        field.Entered += async value => await Link.SetSetting(key, value.Length > 0 ? value : "off");
        TextBlock busy = UiFactory.CreateText(App.Words["app.keys.busy"], 13, "Danger", wrap: true).SetAlignment(HorizontalAlignment.Right).SetMargin(top: 4);
        AddRefresh(() =>
        {
            field.Value = Link.GetText(key);
            bool taken = field.Value.Length > 0 && Link.State["busyKeys"]?.AsArray().Any(k => (string)k! == field.Value) == true;
            busy.Visibility = taken ? Visibility.Visible : Visibility.Collapsed;
        });
        AddRow(App.Words["set." + key], null, UiFactory.CreateColumn(0, field, busy));
    }

    private async void ExportSettings()
    {
        var dialog = new SaveFileDialog { FileName = "ScreenSeam", DefaultExt = ".json", Filter = "JSON|*.json" };
        if (dialog.ShowDialog() != true || await Link.SendCommand("export") is not { } answer)
        {
            return;
        }

        try
        {
            await File.WriteAllTextAsync(dialog.FileName, (string)answer["settings"]!);
            _say(App.Words["app.exported"]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _say(ex.Message);
        }
    }

    private async void ImportSettings()
    {
        var dialog = new OpenFileDialog { Filter = "JSON|*.json" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            string text = await File.ReadAllTextAsync(dialog.FileName);
            if (await Link.TrySendCommand("fail.import", "import", text) is { } answer)
            {
                _say(App.Words[answer["kept"]!.AsArray().Count > 0 ? "app.imported.kept" : "app.imported"]);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _say(ex.Message);
        }
    }

    private static void OpenLogFolder() => Process.Start(new ProcessStartInfo(Path.Combine(SettingsFile.UserFolder, "logs")) { UseShellExecute = true })?.Dispose();

    private void OpenLicences()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "NOTICE.txt");
        if (File.Exists(file))
        {
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true })?.Dispose();
        }
        else
        {
            _say(App.Words["word.failed"]);
        }
    }
}
