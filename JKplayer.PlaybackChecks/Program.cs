using System.Reflection;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using JKplayer;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 2) throw new ArgumentException("Supply fixture directory and result JSON path.");
        var observations = new SortedDictionary<string, object?>();
        void Check(string name, bool pass, object? detail = null)
        {
            if (!pass) throw new InvalidOperationException("FAIL: " + name);
            observations.Add(name, detail ?? true);
            Console.WriteLine("PASS: " + name);
        }
        var flags = BindingFlags.NonPublic | BindingFlags.Static;
        var type = typeof(MpvPlayer);
        var create = type.GetMethod("Create", flags)!;
        var option = type.GetMethod("Option", flags)!;
        var initialize = type.GetMethod("Initialize", flags)!;
        var ctor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(nint), typeof(bool) }, null)!;
        var nativeHandle = (nint)create.Invoke(null, null)!;
        foreach (var pair in new[] { ("vo", "null"), ("ao", "null"), ("config", "no"), ("load-scripts", "no"), ("pause", "yes"), ("keep-open", "yes"), ("image-display-duration", "inf") })
            if ((int)option.Invoke(null, new object[] { nativeHandle, pair.Item1, pair.Item2 })! < 0) throw new Exception("mpv option failed: " + pair.Item1);
        if ((int)initialize.Invoke(null, new object[] { nativeHandle })! < 0) throw new Exception("mpv initialize failed");
        using var player = (MpvPlayer)ctor.Invoke(new object[] { nativeHandle, true });
        var errors = new List<string>();
        var loads = 0;
        player.FileLoaded += () => loads++;
        player.Error += errors.Add;
        void PumpUntil(Func<bool> done)
        {
            var deadline = DateTime.UtcNow.AddSeconds(10);
            do { player.Poll(); if (done()) return; Thread.Sleep(20); } while (DateTime.UtcNow < deadline);
            throw new TimeoutException("mpv check timed out. " + string.Join(";", errors));
        }
        player.Open(Path.Combine(args[0], "recovery-video.avi"));
        PumpUntil(() => player.Loaded);
        Check("video loaded event", loads == 1 && errors.Count == 0);
        Check("video duration", Math.Abs(player.Number("duration")!.Value - 8) < 0.1);
        Check("video decoder", player.Text("video-codec") != null);
        Check("pause property", player.Flag("pause") == true);
        player.Seek(3, absolute: true);
        PumpUntil(() => Math.Abs((player.Number("time-pos") ?? 0) - 3) < 0.15);
        Check("absolute seek", true);
        player.Seek(1);
        PumpUntil(() => Math.Abs((player.Number("time-pos") ?? 0) - 4) < 0.15);
        Check("relative seek", true);
        player.Set("video-rotate", "90");
        Check("rotation property", player.Number("video-rotate") == 90);
        player.Set("volume", "42");
        Check("volume property", player.Number("volume") == 42);
        player.Set("pause", "no");
        PumpUntil(() => (player.Number("time-pos") ?? 0) > 4.2);
        player.Set("pause", "yes");
        Check("resume and pause", player.Flag("pause") == true);
        player.Open(Path.Combine(args[0], "recovery-image.png"));
        PumpUntil(() => player.Loaded && loads == 2);
        Check("image decoder", player.Text("video-codec") != null && errors.Count == 0);
        player.Set("video-zoom", "0.5");
        Check("image zoom property", player.Number("video-zoom") == 0.5);
        player.Open(Path.Combine(args[0], "recovery-audio.wav"));
        PumpUntil(() => player.Loaded && loads == 3);
        Check("audio decoder", player.Text("audio-codec") != null && Math.Abs(player.Number("duration")!.Value - 4) < 0.1);
        player.Open(Path.Combine(args[0], "missing.avi"));
        PumpUntil(() => errors.Count > 0);
        Check("missing media error callback", errors.Count == 1 && !player.Loaded);
        var preview = type.GetMethod("DecodePreview", flags)!;
        foreach (var filename in new[] { "recovery-image.png", "recovery-video.avi" })
        {
            var bitmap = (BitmapSource?)preview.Invoke(null, new object[] { Path.Combine(args[0], filename) });
            Check(filename + " preview", bitmap is not null && bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0);
            var normalized = new FormatConvertedBitmap(bitmap!, PixelFormats.Bgra32, null, 0);
            var stride = normalized.PixelWidth * 4;
            var pixels = new byte[stride * normalized.PixelHeight];
            normalized.CopyPixels(pixels, stride, 0);
            observations.Add(filename + " decoded pixels", Convert.ToHexString(SHA256.HashData(pixels)));
        }
        player.Dispose();
        Check("disposed properties", player.Number("volume") is null && player.Flag("pause") is null && player.Text("path") is null);
        try { player.Set("volume", "0"); throw new Exception("Disposed set succeeded"); }
        catch (ObjectDisposedException) { Check("disposed command rejected", true); }
        File.WriteAllText(args[1], JsonSerializer.Serialize(observations, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{observations.Count} playback observations passed.");
        return 0;
    }
}
