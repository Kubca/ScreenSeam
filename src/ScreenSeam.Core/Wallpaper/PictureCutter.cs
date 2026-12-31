using ScreenSeam.Desk;

namespace ScreenSeam.Wallpaper;

public static class PictureCutter
{
    public const int BytesPerPixel = 4;

    private const int Colors = 3;
    private const double Reach = 3;

    public static byte[] CutPicture(byte[] picture, int width, int height, Area part, int toWidth, int toHeight)
    {
        Mix[] columns = CreateMixes(part.Left, part.Width, toWidth, width);
        Mix[] rows = CreateMixes(part.Top, part.Height, toHeight, height);
        int first = rows.Min(r => r.First);
        int last = rows.Max(r => r.First + r.Weights.Length);

        var narrow = new float[last - first][];
        Parallel.For(first, last, y =>
        {
            var line = new float[toWidth * Colors];
            ReadOnlySpan<byte> from = picture.AsSpan(y * width * BytesPerPixel, width * BytesPerPixel);
            for (int x = 0; x < toWidth; x++)
            {
                Mix mix = columns[x];
                float blue = 0;
                float green = 0;
                float red = 0;
                for (int i = 0; i < mix.Weights.Length; i++)
                {
                    int at = (mix.First + i) * BytesPerPixel;
                    float weight = mix.Weights[i];
                    blue += from[at] * weight;
                    green += from[at + 1] * weight;
                    red += from[at + 2] * weight;
                }

                line[x * Colors] = blue;
                line[(x * Colors) + 1] = green;
                line[(x * Colors) + 2] = red;
            }

            narrow[y - first] = line;
        });

        var cut = new byte[toWidth * toHeight * BytesPerPixel];
        Parallel.For(0, toHeight, y =>
        {
            Mix mix = rows[y];
            var sum = new float[toWidth * Colors];
            for (int i = 0; i < mix.Weights.Length; i++)
            {
                float[] line = narrow[mix.First - first + i];
                float weight = mix.Weights[i];
                for (int c = 0; c < sum.Length; c++)
                {
                    sum[c] += line[c] * weight;
                }
            }

            Span<byte> to = cut.AsSpan(y * toWidth * BytesPerPixel, toWidth * BytesPerPixel);
            for (int x = 0; x < toWidth; x++)
            {
                for (int c = 0; c < Colors; c++)
                {
                    to[(x * BytesPerPixel) + c] = (byte)Math.Clamp(sum[(x * Colors) + c] + 0.5f, 0, 255);
                }

                to[(x * BytesPerPixel) + Colors] = 255;
            }
        });
        return cut;
    }

    private static Mix[] CreateMixes(double start, double length, int count, int limit)
    {
        double step = length / count;
        double stretch = Math.Max(1, step);
        double reach = Reach * stretch;
        var mixes = new Mix[count];
        for (int i = 0; i < count; i++)
        {
            double middle = Math.Clamp(start + ((i + 0.5) * step), 0, limit) - 0.5;
            int from = Math.Clamp((int)Math.Ceiling(middle - reach), 0, limit - 1);
            int to = Math.Clamp((int)Math.Floor(middle + reach), from, limit - 1);
            var weights = new float[to - from + 1];
            double sum = 0;
            for (int p = from; p <= to; p++)
            {
                double weight = GetLanczos((p - middle) / stretch);
                weights[p - from] = (float)weight;
                sum += weight;
            }

            for (int w = 0; w < weights.Length; w++)
            {
                weights[w] = (float)(weights[w] / sum);
            }

            mixes[i] = new Mix(from, weights);
        }

        return mixes;
    }

    private static double GetLanczos(double x)
    {
        if (Math.Abs(x) < 1e-9)
        {
            return 1;
        }

        if (Math.Abs(x) >= Reach)
        {
            return 0;
        }

        double angle = Math.PI * x;
        return Reach * Math.Sin(angle) * Math.Sin(angle / Reach) / (angle * angle);
    }

    private readonly record struct Mix(int First, float[] Weights);
}
