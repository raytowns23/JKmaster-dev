using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class Program
{
    private const int Width = 320;
    private const int Height = 180;
    private const int FramesPerSecond = 12;
    private const int FrameCount = 96;

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Supply the fixture output directory.");
        var root = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(root);

        var frames = Enumerable.Range(0, FrameCount).Select(RenderFrame).ToArray();
        WritePng(Path.Combine(root, "sample-image.png"), frames[0]);
        WriteAvi(Path.Combine(root, "sample-video.avi"), frames);
        WriteWave(Path.Combine(root, "sample-audio.wav"));
        Console.WriteLine(root);
    }

    private static BitmapSource RenderFrame(int index)
    {
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(new SolidColorBrush(Color.FromRgb(24, 30, 52)), null, new Rect(0, 0, Width, Height));
            drawing.DrawRectangle(new SolidColorBrush(Color.FromRgb(254, 98, 142)), null, new Rect(12 + index % 100, 45, 78, 75));
            drawing.DrawEllipse(new SolidColorBrush(Color.FromRgb(80, 190, 255)), null, new Point(260 - index % 80, 90), 24, 24);
        }

        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static void WritePng(string path, BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(path);
        encoder.Save(output);
    }

    private static byte[] EncodeJpeg(BitmapSource bitmap)
    {
        var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }

    private static void WriteAvi(string path, IReadOnlyList<BitmapSource> bitmaps)
    {
        var frames = bitmaps.Select(EncodeJpeg).ToArray();
        var maximumFrameSize = frames.Max(frame => frame.Length);

        var mainHeader = Build(writer =>
        {
            writer.Write(1_000_000 / FramesPerSecond);
            writer.Write(maximumFrameSize * FramesPerSecond);
            writer.Write(0);
            writer.Write(0x10);
            writer.Write(FrameCount);
            writer.Write(0);
            writer.Write(1);
            writer.Write(maximumFrameSize);
            writer.Write(Width);
            writer.Write(Height);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
        });

        var streamHeader = Build(writer =>
        {
            writer.Write(Encoding.ASCII.GetBytes("vids"));
            writer.Write(Encoding.ASCII.GetBytes("MJPG"));
            writer.Write(0);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write(0);
            writer.Write(1);
            writer.Write(FramesPerSecond);
            writer.Write(0);
            writer.Write(FrameCount);
            writer.Write(maximumFrameSize);
            writer.Write(uint.MaxValue);
            writer.Write(0);
            writer.Write((short)0);
            writer.Write((short)0);
            writer.Write((short)Width);
            writer.Write((short)Height);
        });

        var streamFormat = Build(writer =>
        {
            writer.Write(40);
            writer.Write(Width);
            writer.Write(Height);
            writer.Write((ushort)1);
            writer.Write((ushort)24);
            writer.Write(Encoding.ASCII.GetBytes("MJPG"));
            writer.Write(Width * Height * 3);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
        });

        var header = List("hdrl",
            Chunk("avih", mainHeader),
            List("strl", Chunk("strh", streamHeader), Chunk("strf", streamFormat)));

        using var movie = new MemoryStream();
        using var index = new MemoryStream();
        using var indexWriter = new BinaryWriter(index, Encoding.ASCII, leaveOpen: true);
        foreach (var frame in frames)
        {
            indexWriter.Write(Encoding.ASCII.GetBytes("00dc"));
            indexWriter.Write(0x10);
            indexWriter.Write(4 + checked((int)movie.Length));
            indexWriter.Write(frame.Length);
            var frameChunk = Chunk("00dc", frame);
            movie.Write(frameChunk);
        }

        var payload = Concat(Encoding.ASCII.GetBytes("AVI "), header, List("movi", movie.ToArray()), Chunk("idx1", index.ToArray()));
        using var output = new BinaryWriter(File.Create(path), Encoding.ASCII);
        output.Write(Encoding.ASCII.GetBytes("RIFF"));
        output.Write(payload.Length);
        output.Write(payload);
    }

    private static void WriteWave(string path)
    {
        const int sampleRate = 44_100;
        const int seconds = 4;
        var sampleCount = sampleRate * seconds;
        var dataSize = sampleCount * sizeof(short);

        using var writer = new BinaryWriter(File.Create(path), Encoding.ASCII);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataSize);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((ushort)1);
        writer.Write((ushort)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * sizeof(short));
        writer.Write((ushort)sizeof(short));
        writer.Write((ushort)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataSize);
        for (var index = 0; index < sampleCount; index++)
        {
            writer.Write((short)(3000 * Math.Sin(2 * Math.PI * 440 * index / sampleRate)));
        }
    }

    private static byte[] Build(Action<BinaryWriter> write)
    {
        using var output = new MemoryStream();
        using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true)) write(writer);
        return output.ToArray();
    }

    private static byte[] Chunk(string kind, byte[] data)
    {
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes(kind));
        writer.Write(data.Length);
        writer.Write(data);
        if ((data.Length & 1) != 0) writer.Write((byte)0);
        return output.ToArray();
    }

    private static byte[] List(string kind, params byte[][] parts) =>
        Chunk("LIST", Concat(Encoding.ASCII.GetBytes(kind), parts.SelectMany(part => part).ToArray()));

    private static byte[] Concat(params byte[][] parts)
    {
        using var output = new MemoryStream();
        foreach (var part in parts) output.Write(part);
        return output.ToArray();
    }
}
