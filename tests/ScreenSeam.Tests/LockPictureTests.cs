using ScreenSeam.Desk;
using ScreenSeam.LockScreen;

namespace ScreenSeam.Tests;

public class LockPictureTests
{
    private static LockPicture CreatePicture(int left, int width, int height) =>
        new(new PixelArea(left, 0, width, height), Enumerable.Range(0, width * height * LockPicture.BytesPerPixel).Select(i => (byte)(i + left)).ToArray());

    [Fact]
    public void Pictures_survive_the_file()
    {
        LockPicture[] pictures = [CreatePicture(-20, 20, 10), CreatePicture(40, 7, 5)];
        using var file = new MemoryStream();
        LockPicture.WritePictures(file, pictures);
        file.Position = 0;
        LockPicture[] read = LockPicture.ReadPictures(file);
        Assert.Equal(pictures.Select(p => p.Place), read.Select(p => p.Place));
        Assert.All(pictures.Zip(read), pair => Assert.Equal(pair.First.Pixels, pair.Second.Pixels));
    }

    [Fact]
    public void Broken_files_show_nothing()
    {
        using var file = new MemoryStream();
        LockPicture.WritePictures(file, [CreatePicture(0, 20, 10)]);
        byte[] whole = file.ToArray();
        Assert.Empty(LockPicture.ReadPictures(new MemoryStream(whole[..^1])));
        Assert.Empty(LockPicture.ReadPictures(new MemoryStream([])));
        Assert.Empty(LockPicture.ReadPictures(new MemoryStream(new byte[64])));
        BitConverter.GetBytes(int.MaxValue).CopyTo(whole, 16);
        Assert.Empty(LockPicture.ReadPictures(new MemoryStream(whole)));
    }

    [Fact]
    public void Picture_follows_the_place_then_the_size()
    {
        LockPicture[] pictures = [CreatePicture(-20, 20, 10), CreatePicture(40, 20, 10), CreatePicture(80, 7, 5)];
        Assert.Same(pictures[1], LockPicture.FindPicture(pictures, new PixelArea(40, 0, 20, 10)));
        Assert.Same(pictures[0], LockPicture.FindPicture(pictures, new PixelArea(500, 0, 20, 10)));
        Assert.Null(LockPicture.FindPicture(pictures, new PixelArea(500, 0, 21, 10)));
    }
}
