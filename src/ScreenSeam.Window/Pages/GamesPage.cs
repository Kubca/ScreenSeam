using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ScreenSeam.Settings;
using ScreenSeam.Ui.Parts;

namespace ScreenSeam.Ui.Pages;

internal sealed class GamesPage : Page
{
    private static readonly string[] Actions = ["correct", "noWindows", "ignore"];

    private readonly StackPanel _rules = new();
    private readonly TextBox _program = new() { Tag = App.Words["games.program"] };
    private readonly ComboBox _running = new();
    private readonly Button _add;
    private bool _filling;

    public GamesPage(ProgramLink link)
        : base(link, App.Words["games.title"])
    {
        AddSwitch("games.pauseForAntiCheat");
        AddSwitch("games.pauseForFullScreen");
        AddSwitch("games.workInBorderless");

        AddSection(App.Words["games.rules"], App.Words["games.rules.more"]);
        AddElement(_rules);
        _program.SetResourceReference(StyleProperty, "Field");
        _program.SetName(App.Words["games.program"]);
        _program.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                AddRule();
            }
        };
        _program.TextChanged += (_, _) => _add!.IsEnabled = ProgramRule.CleanProgramName(_program.Text).Length > 0;
        _running.SetResourceReference(StyleProperty, "Choices");
        _running.SetName(App.Words["games.running"]);
        _running.DropDownOpened += (_, _) => LoadRunningPrograms();
        _running.SelectionChanged += (_, _) =>
        {
            if (!_filling && _running.SelectedItem is string { Length: > 0 } name && _running.SelectedIndex > 0)
            {
                _program.Text = name;
                _running.SelectedIndex = 0;
            }
        };
        _running.Items.Add(App.Words["games.running"]);
        _running.SelectedIndex = 0;
        _add = UiFactory.CreateButton(App.Words["games.add"], AddRule, "Primary");
        _add.IsEnabled = false;
        var line = new Grid { Margin = new Thickness(0, 16, 0, 0) };
        line.ColumnDefinitions.Add(new ColumnDefinition());
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_running.SetMargin(left: 8), 1);
        Grid.SetColumn(_add.SetMargin(left: 8), 2);
        line.Children.Add(_program);
        line.Children.Add(_running);
        line.Children.Add(_add);
        AddElement(line);

        AddSection(App.Words["games.also"], App.Words["games.also.more"]);
        var also = new TextBox { Margin = new Thickness(0, 8, 0, 0) };
        also.SetResourceReference(StyleProperty, "Field");
        also.SetName(App.Words["games.also"]);
        also.LostKeyboardFocus += async (_, _) => await Save();
        also.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                await Save();
            }
        };
        AddRefresh(() =>
        {
            if (!also.IsKeyboardFocused)
            {
                also.Text = link.GetText("games.alsoAntiCheat");
            }
        });
        AddRefresh(ReadRules);
        AddElement(also);

        async Task Save()
        {
            if (also.Text.Trim() != link.GetText("games.alsoAntiCheat"))
            {
                await link.SetSetting("games.alsoAntiCheat", also.Text);
                also.Text = link.GetText("games.alsoAntiCheat");
            }
        }
    }

    private async void ReadRules()
    {
        if (await Link.SendCommand("rules") is not { } answer)
        {
            return;
        }

        _rules.Children.Clear();
        JsonArray rules = answer["rules"]!.AsArray();
        if (rules.Count == 0)
        {
            _rules.Children.Add(UiFactory.CreateText(App.Words["games.rules.empty"], 14, "Muted", wrap: true).SetMargin(top: 8));
        }

        foreach (JsonNode? rule in rules)
        {
            string program = (string)rule!["program"]!;
            Border action = UiFactory.CreateSegments(
                program, Actions.Select(a => (a, App.Words["games." + a])).ToArray(), async value => await Link.SendCommand("rule-add", program, value), out Action<string> select);
            select((string)rule["action"]!);
            var row = new Grid { Margin = new Thickness(0, 8, 0, 8) };
            row.Children.Add(UiFactory.CreateText(program, 15).SetAlignment(HorizontalAlignment.Left, VerticalAlignment.Center));
            row.Children.Add(UiFactory.CreateRow(4, action, UiFactory.CreateIconButton("\uE711", $"{App.Words["games.remove"]} {program}", async () => await Link.SendCommand("rule-remove", program)))
                .SetAlignment(HorizontalAlignment.Right, VerticalAlignment.Center));
            _rules.Children.Add(row);
        }
    }

    private async void AddRule()
    {
        string program = ProgramRule.CleanProgramName(_program.Text);
        if (program.Length > 0 && await Link.SendCommand("rule-add", program, "ignore") is not null)
        {
            _program.Clear();
        }
    }

    private void LoadRunningPrograms()
    {
        _filling = true;
        _running.Items.Clear();
        _running.Items.Add(App.Words["games.running"]);
        foreach (string name in Process.GetProcesses().Where(p => p.MainWindowHandle != 0 && !p.ProcessName.StartsWith("ScreenSeam", StringComparison.Ordinal))
            .Select(p => p.ProcessName).Distinct().Order(StringComparer.CurrentCultureIgnoreCase))
        {
            _running.Items.Add(name);
        }

        _running.SelectedIndex = 0;
        _filling = false;
    }
}
