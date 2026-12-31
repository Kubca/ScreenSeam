using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ScreenSeam.Desk;
using ScreenSeam.Ui.Parts;
using ScreenSeam.Ui.Wallpaper;
using ScreenSeam.Wallpaper;

namespace ScreenSeam.Ui.Pages;

internal sealed class WallpaperPage : Page
{
    private readonly Action<string> _tell;
    private readonly Action<BitmapSource?, Action> _openLines;
    private readonly WallpaperView _view = new();
    private readonly TextBlock _about = UiFactory.CreateText(string.Empty, 13, "Muted", wrap: true);
    private PictureFile? _picture;
    private string _shown = string.Empty;
    private bool _working;

    public WallpaperPage(ProgramLink link, Action<string> tell, Action<BitmapSource?, Action> openLines)
        : base(link, App.Words["wallpaper.title"])
    {
        _tell = tell;
        _openLines = openLines;
        AddElement(_view.SetAlignment(HorizontalAlignment.Center));
        AddElement(_about.SetAlignment(HorizontalAlignment.Center).SetMargin(top: 14, bottom: 20));

        Grid choose = AddRow(App.Words["wallpaper.choose"], App.Words["wallpaper.choose.more"], UiFactory.CreateButton(App.Words["wallpaper.choose.do"], ChoosePicture, "Primary"));
        Grid match = AddRow(App.Words["wallpaper.match"], App.Words["wallpaper.match.more"], UiFactory.CreateButton(App.Words["wallpaper.match.do"], MatchPicture));
        Grid back = AddRow(App.Words["wallpaper.back"], App.Words["wallpaper.back.more"], UiFactory.CreateButton(App.Words["wallpaper.back.do"], RestoreWallpaper));
        SetNeeded(choose, () => !_working);
        SetNeeded(match, () => !_working && _picture is not null && Link.Displays.Length > 1);
        SetNeeded(back, () => !_working && Link.Picture.Length > 0);
        AddRefresh(ShowPicture);
    }

    private async void ShowPicture()
    {
        _view.ShowPicture(Link.Displays, _picture);
        ShowAbout();
        if (_shown == Link.Picture)
        {
            return;
        }

        string path = _shown = Link.Picture;
        PictureFile? loaded = path.Length == 0 ? null : await Task.Run(() => PictureFile.LoadPicture(path, 1600));
        if (path == _shown)
        {
            _picture = loaded;
            RefreshPage();
        }
    }

    private void ShowAbout()
    {
        if (Link.Displays.Length == 0)
        {
            return;
        }

        PixelPoint sharp = PicturePlan.GetSharpSize(Link.Displays.Select(d => (d.Desk, d.Pixels)).ToArray());
        _about.Text =
            _picture is null ? App.Words.FormatText("wallpaper.size", sharp.X, sharp.Y) :
            _picture.Width >= sharp.X * 0.9 && _picture.Height >= sharp.Y * 0.9 ? App.Words.FormatText("wallpaper.about", Path.GetFileName(_picture.Path), _picture.Width, _picture.Height) :
            App.Words.FormatText("wallpaper.about.small", Path.GetFileName(_picture.Path), _picture.Width, _picture.Height, sharp.X, sharp.Y);
    }

    private async void ChoosePicture()
    {
        var dialog = new OpenFileDialog { Filter = $"{App.Words["wallpaper.kinds"]}|{PictureFile.Kinds}" };
        if (Link.Picture.Length > 0 && Path.GetDirectoryName(Link.Picture) is { } folder && Directory.Exists(folder))
        {
            dialog.InitialDirectory = folder;
        }

        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            await SetPicture(dialog.FileName, true);
        }
    }

    private async void RestoreWallpaper() => await SetPicture("off", false);

    private async Task SetPicture(string picture, bool chosen)
    {
        _working = true;
        RefreshPage();
        if (await Link.SendCommand("wallpaper", picture) is not null && !await WallpaperSetter.ApplyWallpaper(chosen))
        {
            _tell(App.Words["wallpaper.failed"]);
        }

        _working = false;
        _shown = string.Empty;
        RefreshPage();
    }

    private async void MatchPicture()
    {
        string path = Link.Picture;
        PictureFile? whole = await Task.Run(() => PictureFile.LoadPicture(path));
        _openLines(whole?.Picture, async () =>
        {
            if (!await WallpaperSetter.ApplyWallpaper(false))
            {
                _tell(App.Words["wallpaper.failed"]);
            }
        });
    }
}
