using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenSeam.Ui.Parts;

namespace ScreenSeam.Ui.Pages;

internal sealed class ExtrasPage : Page
{
    private const string LockKey = "lockScreen.allDisplays";
    private const string SoundKey = "sound.keep";

    public ExtrasPage(ProgramLink link)
        : base(link, App.Words["extras.title"])
    {
        AddElement(UiFactory.CreateText(App.Words["extras.more"], 15, "Muted", wrap: true).SetMargin(top: -12, bottom: 24));

        Border everyone = CreateNote("extras.lock.everyone", out _);
        Border mainToo = CreateOption("lockScreen.mainToo");
        AddCard(LockKey, "lock", () => link.IsOn(LockKey) || (bool?)link.State["lockScreenPossible"] == true, everyone, mainToo);
        AddRefresh(() =>
        {
            everyone.Visibility = !link.IsOn(LockKey) && (bool?)link.State["lockScreenPossible"] == false ? Visibility.Visible : Visibility.Collapsed;
            mainToo.Visibility = link.IsOn(LockKey) ? Visibility.Visible : Visibility.Collapsed;
        });

        Border kept = CreateNote("extras.sound.none", out TextBlock about);
        AddCard(SoundKey, "sound", () => true, kept);
        AddRefresh(() =>
        {
            string output = (string?)link.State["soundKept"] ?? string.Empty;
            about.Text = output.Length > 0 ? App.Words.FormatText("extras.sound.kept", output) : App.Words["extras.sound.none"];
            kept.Visibility = link.IsOn(SoundKey) ? Visibility.Visible : Visibility.Collapsed;
        });
    }

    private void AddCard(string key, string picture, Func<bool> possible, params Border[] more)
    {
        bool working = false;
        Button install = UiFactory.CreateButton(App.Words["extras.install"], () => Change("on"), "Primary");
        Button remove = UiFactory.CreateButton(App.Words["extras.remove"], () => Change("off"));
        var buttons = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 0, 0, 0), Children = { install, remove } };

        var view = new Image { Source = new BitmapImage(new Uri($"pack://application:,,,/ScreenSeamWindow;component/window/{picture}.png")), Width = 104, Height = 104, Margin = new Thickness(0, 0, 22, 0) };
        RenderOptions.SetBitmapScalingMode(view, BitmapScalingMode.HighQuality);
        StackPanel words = UiFactory.CreateColumn(
            6, UiFactory.CreateText(App.Words["set." + key], 18, strong: true, wrap: true), UiFactory.CreateText(App.Words[$"set.{key}.more"], 13.5, "Muted", wrap: true));
        words.VerticalAlignment = VerticalAlignment.Center;

        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        SetColumn(words, 1);
        SetColumn(buttons, 2);
        head.Children.Add(view);
        head.Children.Add(words);
        head.Children.Add(buttons);

        var card = new Border { CornerRadius = new CornerRadius(26), BorderThickness = new Thickness(1), Padding = new Thickness(22, 20, 26, 20), Child = UiFactory.CreateColumn(0, [head, .. more]) };
        card.SetResourceReference(Border.BackgroundProperty, "Plate");
        card.SetResourceReference(Border.BorderBrushProperty, "PlateRim");
        AddElement(card.SetMargin(bottom: 18));
        AddRefresh(() =>
        {
            bool on = Link.IsOn(key);
            install.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            remove.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            install.IsEnabled = remove.IsEnabled = !working && possible();
        });

        async void Change(string value)
        {
            working = true;
            RefreshPage();
            await Link.SetSetting(key, value, "fail.permission");
            working = false;
            RefreshPage();
        }
    }

    private Border CreateOption(string key)
    {
        OnOff box = CreateSwitch(key);
        box.VerticalAlignment = VerticalAlignment.Center;
        StackPanel words = UiFactory.CreateColumn(3, UiFactory.CreateText(App.Words["set." + key], 15, wrap: true), UiFactory.CreateText(App.Words[$"set.{key}.more"], 13, "Muted", wrap: true));
        words.MaxWidth = 500;
        var row = new DockPanel();
        DockPanel.SetDock(box, Dock.Right);
        row.Children.Add(box);
        row.Children.Add(words.SetAlignment(HorizontalAlignment.Left));
        return CreateFoot(row);
    }

    private static Border CreateNote(string key, out TextBlock text) => CreateFoot(text = UiFactory.CreateText(App.Words[key], 14, "AccentText", wrap: true));

    private static Border CreateFoot(UIElement child)
    {
        var foot = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(4, 16, 0, 0), Padding = new Thickness(0, 14, 0, 0), Child = child };
        foot.SetResourceReference(Border.BorderBrushProperty, "Line");
        return foot;
    }
}
