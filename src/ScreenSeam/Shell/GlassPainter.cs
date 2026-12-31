using System.Drawing;
using System.Drawing.Imaging;

namespace ScreenSeam;

internal static unsafe class GlassPainter
{
    private const int Shrink = 4;

    public static Bitmap DrawGlass(Bitmap behind, int margin, double radius, double scale, bool dark)
    {
        int width = behind.Width;
        int height = behind.Height;
        float[] soft = BlurPicture(behind, out int softWidth, out int softHeight);
        var pane = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        BitmapData bits = pane.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);

        float halfW = (width / 2f) - margin;
        float halfH = (height / 2f) - margin;
        float r = (float)radius;
        float band = (float)(20 * scale);
        float bend = (float)(26 * scale);
        float drop = (float)(7 * scale);
        float spread = (float)(15 * scale);

        float bright = soft.Average() / 255;
        (float tintR, float tintG, float tintB, float tint) = dark ? (28f, 28f, 30f, 0.62f + (0.26f * bright)) : (252f, 252f, 253f, 0.62f + (0.22f * (1 - bright)));

        Parallel.For(0, height, y =>
        {
            byte* row = (byte*)bits.Scan0 + (y * bits.Stride);
            float* color = stackalloc float[3];
            for (int x = 0; x < width; x++, row += 4)
            {
                float px = x + 0.5f - (width / 2f);
                float py = y + 0.5f - (height / 2f);
                float distance = GetEdgeDistance(px, py, halfW, halfH, r, out float nx, out float ny);
                float cover = Math.Clamp(0.5f - distance, 0, 1);

                float fall = Math.Max(0, GetEdgeDistance(px, py - drop, halfW, halfH, r, out _, out _)) / spread;
                float shadow = (dark ? 0.30f : 0.20f) * MathF.Exp(-fall * fall * 1.6f) * (1 - cover);
                if (cover <= 0)
                {
                    row[3] = (byte)(shadow * 255);
                    continue;
                }

                float rim = Math.Clamp(1 + (distance / band), 0, 1);
                float curve = rim * rim * rim * bend;
                ReadPixel(soft, softWidth, softHeight, (x - (nx * curve)) / Shrink, (y - (ny * curve)) / Shrink, color);
                float b = color[0], g = color[1], red = color[2];

                float gray = (red * 0.3f) + (g * 0.59f) + (b * 0.11f);
                red = gray + ((red - gray) * 1.5f);
                g = gray + ((g - gray) * 1.5f);
                b = gray + ((b - gray) * 1.5f);
                float strength = tint - (rim * rim * 0.22f);
                red += (tintR - red) * strength;
                g += (tintG - g) * strength;
                b += (tintB - b) * strength;

                float facing = (nx * -0.55f) + (ny * -0.83f);
                float line = Math.Clamp(1.6f - MathF.Abs(distance + 1f), 0, 1);
                float shine = line * ((facing > 0 ? facing * 0.95f : -facing * 0.55f) + 0.12f) * (dark ? 0.55f : 1f);
                float glow = rim * rim * rim * rim * (dark ? 0.05f : 0.16f);
                float light = Math.Clamp(shine + glow, 0, 1);
                red += (255 - red) * light;
                g += (255 - g) * light;
                b += (255 - b) * light;

                float shade = 1 - (Math.Clamp(1 - MathF.Abs(distance), 0, 1) * (dark ? 0.35f : 0.13f));
                float alpha = cover + shadow;
                row[0] = (byte)Math.Clamp(b * shade * cover, 0, 255);
                row[1] = (byte)Math.Clamp(g * shade * cover, 0, 255);
                row[2] = (byte)Math.Clamp(red * shade * cover, 0, 255);
                row[3] = (byte)Math.Clamp(alpha * 255, 0, 255);
            }
        });

        pane.UnlockBits(bits);
        return pane;
    }

    private static float GetEdgeDistance(float x, float y, float halfW, float halfH, float radius, out float nx, out float ny)
    {
        float qx = MathF.Abs(x) - halfW + radius;
        float qy = MathF.Abs(y) - halfH + radius;
        float ox = Math.Max(qx, 0);
        float oy = Math.Max(qy, 0);
        float length = MathF.Sqrt((ox * ox) + (oy * oy));
        if (length > 0)
        {
            nx = ox / length;
            ny = oy / length;
        }
        else
        {
            nx = qx > qy ? 1 : 0;
            ny = 1 - nx;
        }

        nx = x < 0 ? -nx : nx;
        ny = y < 0 ? -ny : ny;
        return length + Math.Min(Math.Max(qx, qy), 0) - radius;
    }

    private static void ReadPixel(float[] picture, int width, int height, float x, float y, float* color)
    {
        x = Math.Clamp(x - 0.5f, 0, width - 1.001f);
        y = Math.Clamp(y - 0.5f, 0, height - 1.001f);
        int left = (int)x;
        int top = (int)y;
        float fx = x - left;
        float fy = y - top;
        int at = ((top * width) + left) * 3;
        int below = top + 1 < height ? at + (width * 3) : at;
        int right = left + 1 < width ? 3 : 0;
        for (int c = 0; c < 3; c++)
        {
            float upper = picture[at + c] + ((picture[at + right + c] - picture[at + c]) * fx);
            float lower = picture[below + c] + ((picture[below + right + c] - picture[below + c]) * fx);
            color[c] = upper + ((lower - upper) * fy);
        }
    }

    private static float[] BlurPicture(Bitmap source, out int width, out int height)
    {
        width = Math.Max(2, source.Width / Shrink);
        height = Math.Max(2, source.Height / Shrink);
        var small = new float[width * height * 3];
        BitmapData bits = source.LockBits(new Rectangle(0, 0, source.Width, source.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int b = 0, g = 0, r = 0;
                for (int sy = 0; sy < Shrink; sy++)
                {
                    byte* pixel = (byte*)bits.Scan0 + (Math.Min(source.Height - 1, (y * Shrink) + sy) * bits.Stride) + (x * Shrink * 4);
                    for (int sx = 0; sx < Shrink; sx++, pixel += 4)
                    {
                        b += pixel[0];
                        g += pixel[1];
                        r += pixel[2];
                    }
                }

                int at = ((y * width) + x) * 3;
                small[at] = b / (float)(Shrink * Shrink);
                small[at + 1] = g / (float)(Shrink * Shrink);
                small[at + 2] = r / (float)(Shrink * Shrink);
            }
        }

        source.UnlockBits(bits);

        var other = new float[small.Length];
        for (int pass = 0; pass < 3; pass++)
        {
            BlurLines(small, other, width, height, 3, width * 3, 4);
            BlurLines(other, small, height, width, width * 3, 3, 4);
        }

        return small;
    }

    private static void BlurLines(float[] from, float[] to, int length, int lines, int step, int nextLine, int reach)
    {
        for (int line = 0; line < lines; line++)
        {
            for (int c = 0; c < 3; c++)
            {
                int start = (line * nextLine) + c;
                float sum = 0;
                for (int i = -reach; i <= reach; i++)
                {
                    sum += from[start + (Math.Clamp(i, 0, length - 1) * step)];
                }

                for (int i = 0; i < length; i++)
                {
                    to[start + (i * step)] = sum / ((reach * 2) + 1);
                    sum += from[start + (Math.Min(i + reach + 1, length - 1) * step)] - from[start + (Math.Max(i - reach, 0) * step)];
                }
            }
        }
    }
}
