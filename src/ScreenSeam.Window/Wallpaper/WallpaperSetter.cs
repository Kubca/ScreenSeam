using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ScreenSeam.Control;
using ScreenSeam.Desk;
using ScreenSeam.Settings;
using ScreenSeam.Wallpaper;

namespace ScreenSeam.Ui.Wallpaper;

internal static class WallpaperSetter
{
    private static readonly string Folder = Path.Combine(SettingsFile.UserFolder, "wallpaper");
    private static readonly string StatePath = Path.Combine(Folder, "applied.json");

    public static Task<bool> ApplyWallpaper(bool chosen) => Task.Run(() =>
    {
        using var only = new Mutex(false, @"Local\ScreenSeamWallpaper");
        try
        {
            only.WaitOne();
        }
        catch (AbandonedMutexException)
        {
        }

        try
        {
            return SetWallpaper(chosen);
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException or ControlException || SeamClient.IsConnectionProblem(ex))
        {
            return false;
        }
        finally
        {
            only.ReleaseMutex();
        }
    });

    private static bool SetWallpaper(bool chosen)
    {
        string picture = (string)AskProgram("wallpaper")["picture"]!;
        var desktop = new DesktopWallpaper();
        Dictionary<string, PixelArea> monitors = desktop.ReadMonitors();
        Applied? applied = ReadState();
        bool ours = monitors.Keys.Any(m => IsOurs(desktop.GetPicture(m)));

        if (picture.Length == 0)
        {
            if (applied is not null && ours)
            {
                RestoreWallpaper(desktop, monitors.Keys, applied);
            }

            DeletePictures([]);
            File.Delete(StatePath);
            return true;
        }

        if (!chosen && applied?.Picture == picture && !ours)
        {
            AskProgram("wallpaper", "off");
            DeletePictures([]);
            File.Delete(StatePath);
            return true;
        }

        DisplayItem[] displays = ProgramLink.ParseDisplays(AskProgram("displays"));
        Dictionary<string, string>? cuts = CutPicture(picture, displays);
        if (cuts is null)
        {
            if (chosen)
            {
                AskProgram("wallpaper", applied is { Picture: { } last } && last != picture ? last : "off");
            }

            return false;
        }

        applied = applied is not null && ours
            ? applied with { Picture = picture }
            : new Applied(picture, desktop.Position, monitors.Keys.ToDictionary(m => m, desktop.GetPicture));
        File.WriteAllText(StatePath, JsonSerializer.Serialize(applied));

        if (desktop.Position != DesktopWallpaper.Fill)
        {
            desktop.Position = DesktopWallpaper.Fill;
        }

        foreach ((string monitor, PixelArea pixels) in monitors)
        {
            if (displays.FirstOrDefault(d => d.Pixels == pixels) is { } display && desktop.GetPicture(monitor) != cuts[display.Id])
            {
                desktop.SetPicture(monitor, cuts[display.Id]);
            }
        }

        DeletePictures(cuts.Values.Concat(monitors.Keys.Select(desktop.GetPicture)));
        return true;
    }

    private static Dictionary<string, string>? CutPicture(string path, DisplayItem[] displays)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
        {
            return null;
        }

        Directory.CreateDirectory(Folder);
        string desk = string.Join(' ', displays.Select(d => d.Desk));
        Dictionary<string, string> cuts = displays.ToDictionary(d => d.Id, d => Path.Combine(Folder, GetName($"{path} {file.Length} {file.LastWriteTimeUtc.Ticks} {desk} {d.Desk} {d.Pixels}")));
        DisplayItem[] missing = displays.Where(d => !File.Exists(cuts[d.Id])).ToArray();
        if (missing.Length == 0)
        {
            return cuts;
        }

        if (PictureFile.LoadPicture(path) is not { } whole)
        {
            return null;
        }

        byte[] pixels = whole.CopyPixels();
        PicturePlan plan = PicturePlan.CoverDesk(displays.Select(d => d.Desk).ToArray(), whole.Width, whole.Height);
        foreach (DisplayItem display in missing)
        {
            byte[] cut = PictureCutter.CutPicture(pixels, whole.Width, whole.Height, plan.GetPart(display.Desk), display.Pixels.Width, display.Pixels.Height);
            PictureFile.SavePicture(cuts[display.Id], cut, display.Pixels.Width, display.Pixels.Height);
        }

        return cuts;
    }

    private static void RestoreWallpaper(DesktopWallpaper desktop, IEnumerable<string> monitors, Applied applied)
    {
        desktop.Position = applied.Position;
        foreach (string monitor in monitors)
        {
            string before = applied.Before.GetValueOrDefault(monitor) ?? applied.Before.Values.FirstOrDefault() ?? string.Empty;
            desktop.SetPicture(monitor, File.Exists(before) ? before : string.Empty);
        }
    }

    private static void DeletePictures(IEnumerable<string> kept)
    {
        if (!Directory.Exists(Folder))
        {
            return;
        }

        foreach (string file in Directory.EnumerateFiles(Folder, "*.png").Except(kept, StringComparer.OrdinalIgnoreCase))
        {
            File.Delete(file);
        }
    }

    private static Applied? ReadState()
    {
        try
        {
            return File.Exists(StatePath) ? JsonSerializer.Deserialize<Applied>(File.ReadAllText(StatePath)) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsOurs(string picture) => picture.StartsWith(Folder + "\\", StringComparison.OrdinalIgnoreCase);

    private static string GetName(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..20].ToLowerInvariant() + ".png";

    private static JsonNode AskProgram(string command, params string[] values)
    {
        Reply reply = SeamClient.SendCommand(command, values).GetAwaiter().GetResult();
        return reply.Ok ? reply.Data! : throw new ControlException(reply.Code, reply.Error!);
    }

    private sealed record Applied(string Picture, int Position, Dictionary<string, string> Before);
}
