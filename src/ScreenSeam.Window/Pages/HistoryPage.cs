using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using ScreenSeam.Ui.Parts;

namespace ScreenSeam.Ui.Pages;

internal sealed class HistoryPage : Page
{
    private readonly StackPanel _list = new();

    public HistoryPage(ProgramLink link)
        : base(link, App.Words["history.title"])
    {
        AddElement(_list);
        AddRefresh(ReadHistory);
    }

    private async void ReadHistory()
    {
        if (await Link.SendCommand("history", "200") is not { } answer)
        {
            return;
        }

        _list.Children.Clear();
        JsonArray events = answer["events"]!.AsArray();
        if (events.Count == 0)
        {
            _list.Children.Add(UiFactory.CreateText(App.Words["history.empty"], 15, "Muted", wrap: true));
        }

        DateTime day = default;
        foreach (JsonNode? happening in events)
        {
            var at = DateTime.ParseExact((string)happening!["at"]!, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            if (at.Date != day)
            {
                day = at.Date;
                string name = day == DateTime.Today ? App.Words["history.today"] : day == DateTime.Today.AddDays(-1) ? App.Words["history.yesterday"] : day.ToString("D", CultureInfo.GetCultureInfo(App.Words.Language));
                _list.Children.Add(UiFactory.CreateText(name, 15, strong: true).SetMargin(top: _list.Children.Count > 0 ? 28 : 0, bottom: 8));
            }

            var row = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            string kind = (string)happening["kind"]!;
            string detail = (string)happening["detail"]!;
            TextBlock text = UiFactory.CreateText(App.Words.FormatText("event." + kind, kind == "paused" ? App.Words.GetStateText(detail) : detail), 15, wrap: true);
            Grid.SetColumn(text, 1);
            row.Children.Add(UiFactory.CreateText(at.ToString("H:mm", CultureInfo.InvariantCulture), 15, "Muted").SetAlignment(HorizontalAlignment.Left, VerticalAlignment.Top).SetMargin(top: 1));
            row.Children.Add(text);
            _list.Children.Add(row);
        }
    }
}
