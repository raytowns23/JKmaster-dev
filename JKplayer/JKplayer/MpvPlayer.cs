// Native interop structures are populated by libmpv through Marshal.PtrToStructure.
#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Media.Imaging;

namespace JKplayer;

public sealed class MpvPlayer : IDisposable
{
	private struct MpvEvent
	{
		public int Id;

		public int Error;

		public ulong UserData;

		public nint Data;
	}

	private struct ClientMessage
	{
		public int Count;

		public nint Arguments;
	}

	private struct LogMessage
	{
		public nint Prefix;

		public nint Level;

		public nint Text;

		public int LogLevel;
	}

	private nint handle;

	private bool pointerInside;

	private const string Dll = "libmpv-2.dll";

	public bool Loaded { get; private set; }

	public string? UoscVersion { get; private set; }

	public List<string> Warnings { get; } = new List<string>();

	public event Action? FileLoaded;

	public event Action? FileEnding;

	public event Action? UoscReady;

	public event Action<string>? Error;

	public event Action<string>? InputAction;

	public MpvPlayer(nint window)
	{
		try
		{
			handle = Create();
			if (handle == IntPtr.Zero)
			{
				throw new InvalidOperationException("无法创建 libmpv 实例。");
			}
			string text = Path.Combine(AppContext.BaseDirectory, "player-config");
			if (!File.Exists(Path.Combine(text, "scripts", "uosc", "main.lua")))
			{
				throw new FileNotFoundException("缺少 uosc，请运行 scripts/install-uosc.ps1 后重新构建。");
			}
			Check(RequestLogs(handle, "warn"));
			Check(Option(handle, "wid", ((IntPtr)window).ToInt64().ToString(CultureInfo.InvariantCulture)));
			Check(Option(handle, "vo", "gpu"));
			Check(Option(handle, "hwdec", "auto-safe"));
			Check(Option(handle, "idle", "yes"));
			Check(Option(handle, "keep-open", "yes"));
			Check(Option(handle, "image-display-duration", "inf"));
			Check(Option(handle, "input-default-bindings", "no"));
			Check(Option(handle, "input-vo-keyboard", "yes"));
			Check(Option(handle, "input-cursor", "yes"));
			Check(Option(handle, "input-ar-delay", "350"));
			Check(Option(handle, "input-ar-rate", "6"));
			Check(Option(handle, "osc", "no"));
			Check(Option(handle, "config-dir", text));
			Check(Option(handle, "input-conf", Path.Combine(text, "input.conf")));
			Check(Option(handle, "config", "yes"));
			Check(Option(handle, "load-scripts", "yes"));
			Check(Option(handle, "sub-fonts-dir", Path.Combine(text, "fonts")));
			Check(Option(handle, "osd-font", "Microsoft YaHei UI"));
			Check(Option(handle, "osd-bar", "no"));
			Check(Option(handle, "force-window", "yes"));
			Check(Initialize(handle));
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	public void Open(string path)
	{
		Loaded = false;
		Command("loadfile", path);
	}

	internal static BitmapSource? DecodePreview(string path)
	{
		nint num = Create();
		if (num == IntPtr.Zero)
		{
			return null;
		}
		string text = Path.Combine(Path.GetTempPath(), "JKplayer-preview-" + Guid.NewGuid().ToString("N"));
		try
		{
			Directory.CreateDirectory(text);
			(string, string)[] array = new(string, string)[10]
			{
				("config", "no"),
				("load-scripts", "no"),
				("audio", "no"),
				("vo", "image"),
				("vo-image-format", "png"),
				("vo-image-outdir", text),
				("vf", "scale=440:-1"),
				("frames", "1"),
				("idle", "yes"),
				("terminal", "no")
			};
			for (int i = 0; i < array.Length; i++)
			{
				var (name, value) = array[i];
				Check(Option(num, name, value));
			}
			Check(Initialize(num));
			using MpvPlayer mpvPlayer = new MpvPlayer(num, preview: true);
			num = IntPtr.Zero;
			mpvPlayer.Open(path);
			DateTime dateTime = DateTime.UtcNow.AddSeconds(15.0);
			while (DateTime.UtcNow < dateTime && Marshal.PtrToStructure<MpvEvent>(WaitEvent(mpvPlayer.handle, 0.1)).Id != 7)
			{
			}
			string text2 = Directory.GetFiles(text, "*.png").FirstOrDefault();
			if (text2 == null)
			{
				return null;
			}
			using FileStream streamSource = File.OpenRead(text2);
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.StreamSource = streamSource;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			return bitmapImage;
		}
		finally
		{
			if (num != IntPtr.Zero)
			{
				Terminate(num);
			}
			if (Directory.Exists(text))
			{
				string[] files = Directory.GetFiles(text);
				for (int i = 0; i < files.Length; i++)
				{
					File.Delete(files[i]);
				}
				Directory.Delete(text);
			}
		}
	}

	private MpvPlayer(nint decoder, bool preview)
	{
		handle = decoder;
	}

	public void Set(string name, string value)
	{
		ObjectDisposedException.ThrowIf(handle == IntPtr.Zero, this);
		Check(SetProperty(handle, name, value));
	}

	public double? Number(string name)
	{
		if (handle == IntPtr.Zero || GetDouble(handle, name, 5, out var value) < 0)
		{
			return null;
		}
		return value;
	}

	public bool? Flag(string name)
	{
		if (handle == IntPtr.Zero || GetFlag(handle, name, 3, out var value) < 0)
		{
			return null;
		}
		return value != 0;
	}

	public string? Text(string name)
	{
		if (handle == IntPtr.Zero)
		{
			return null;
		}
		nint num = GetString(handle, name);
		if (num == IntPtr.Zero)
		{
			return null;
		}
		try
		{
			string text = Marshal.PtrToStringUTF8(num);
			if (name.StartsWith("user-data/", StringComparison.Ordinal) && text != null)
			{
				if (string.IsNullOrWhiteSpace(text))
				{
					return null;
				}
				using JsonDocument jsonDocument = JsonDocument.Parse(text);
				if (jsonDocument.RootElement.ValueKind == JsonValueKind.String)
				{
					return string.IsNullOrEmpty(jsonDocument.RootElement.GetString()) ? null : jsonDocument.RootElement.GetString();
				}
				if (jsonDocument.RootElement.ValueKind == JsonValueKind.Null)
				{
					return null;
				}
			}
			return text;
		}
		finally
		{
			Free(num);
		}
	}

	public void Seek(double seconds, bool absolute = false)
	{
		Command("seek", seconds.ToString("R", CultureInfo.InvariantCulture), absolute ? "absolute+exact" : "relative+exact");
	}

	public void Pointer(string kind, int x, int y, double wheel)
	{
		if (kind == "left-double")
		{
			kind = "left-down";
		}
		if (kind == "cancel")
		{
			Command("keyup", "");
			return;
		}
		if (kind == "leave")
		{
			pointerInside = false;
			Command("keypress", "MOUSE_LEAVE");
			return;
		}
		if (!pointerInside)
		{
			pointerInside = true;
			Command("keypress", "MOUSE_ENTER");
		}
		Command("mouse", x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture));
		string text = (kind.StartsWith("left-") ? "MBTN_LEFT" : (kind.StartsWith("right-") ? "MBTN_RIGHT" : (kind.StartsWith("middle-") ? "MBTN_MID" : null)));
		if (text != null)
		{
			Command(kind.EndsWith("-down") ? "keydown" : "keyup", text);
		}
		if (kind == "wheel")
		{
			Command("keypress", (wheel > 0.0) ? "WHEEL_UP" : "WHEEL_DOWN", Math.Abs(wheel).ToString(CultureInfo.InvariantCulture));
		}
	}

	public void Command(params string[] args)
	{
		ObjectDisposedException.ThrowIf(handle == IntPtr.Zero, this);
		nint[] array = args.Select(Marshal.StringToCoTaskMemUTF8).ToArray();
		nint num = Marshal.AllocHGlobal((array.Length + 1) * IntPtr.Size);
		try
		{
			for (int i = 0; i < array.Length; i++)
			{
				Marshal.WriteIntPtr(num, i * IntPtr.Size, array[i]);
			}
			Marshal.WriteIntPtr(num, array.Length * IntPtr.Size, IntPtr.Zero);
			Check(NativeCommand(handle, num));
		}
		finally
		{
			Marshal.FreeHGlobal(num);
			nint[] array2 = array;
			for (int j = 0; j < array2.Length; j++)
			{
				Marshal.FreeCoTaskMem(array2[j]);
			}
		}
	}

	public void Poll()
	{
		if (handle == IntPtr.Zero)
		{
			return;
		}
		for (int i = 0; i < 100; i++)
		{
			MpvEvent mpvEvent = Marshal.PtrToStructure<MpvEvent>(WaitEvent(handle, 0.0));
			if (mpvEvent.Id == 0)
			{
				break;
			}
			if (mpvEvent.Id == 6)
			{
				Loaded = false;
			}
			if (mpvEvent.Id == 8)
			{
				Loaded = true;
				this.FileLoaded?.Invoke();
			}
			if (mpvEvent.Id == 2 && mpvEvent.Data != IntPtr.Zero)
			{
				LogMessage logMessage = Marshal.PtrToStructure<LogMessage>(mpvEvent.Data);
				Warnings.Add((Marshal.PtrToStringUTF8(logMessage.Prefix) ?? "mpv") + ": " + Marshal.PtrToStringUTF8(logMessage.Text));
				if (Warnings.Count > 100)
				{
					Warnings.RemoveAt(0);
				}
			}
			if (mpvEvent.Id == 16 && mpvEvent.Data != IntPtr.Zero)
			{
				ClientMessage clientMessage = Marshal.PtrToStructure<ClientMessage>(mpvEvent.Data);
				if (clientMessage.Count > 0)
				{
					string text = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(clientMessage.Arguments));
					if (text == "uosc-version" && clientMessage.Count > 1)
					{
						UoscVersion = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(clientMessage.Arguments, IntPtr.Size));
						this.UoscReady?.Invoke();
					}
					if (text != null && text.StartsWith("jkplayer-", StringComparison.Ordinal))
					{
						Action<string>? action = this.InputAction;
						if (action != null)
						{
							string text2 = text;
							action(text2.Substring(9, text2.Length - 9));
						}
					}
				}
			}
			if (mpvEvent.Id == 7 && mpvEvent.Data != IntPtr.Zero)
			{
				if (Loaded)
				{
					this.FileEnding?.Invoke();
				}
				Loaded = false;
				int num = Marshal.ReadInt32(mpvEvent.Data);
				int code = Marshal.ReadInt32(mpvEvent.Data, 4);
				if (num == 4)
				{
					Loaded = false;
					this.Error?.Invoke("播放失败：" + ErrorText(code));
				}
			}
		}
	}

	private static string ErrorText(int code)
	{
		return Marshal.PtrToStringUTF8(ErrorString(code)) ?? code.ToString();
	}

	private static void Check(int result)
	{
		if (result < 0)
		{
			throw new InvalidOperationException(ErrorText(result));
		}
	}

	public void Dispose()
	{
		Loaded = false;
		if (handle != IntPtr.Zero)
		{
			Terminate(handle);
			handle = IntPtr.Zero;
		}
	}

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_create")]
	private static extern nint Create();

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_initialize")]
	private static extern int Initialize(nint h);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_set_option_string")]
	private static extern int Option(nint h, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_set_property_string")]
	private static extern int SetProperty(nint h, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_get_property")]
	private static extern int GetDouble(nint h, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, int format, out double value);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_get_property")]
	private static extern int GetFlag(nint h, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, int format, out int value);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_command")]
	private static extern int NativeCommand(nint h, nint args);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_wait_event")]
	private static extern nint WaitEvent(nint h, double timeout);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_error_string")]
	private static extern nint ErrorString(int error);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_get_property_string")]
	private static extern nint GetString(nint h, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_free")]
	private static extern void Free(nint pointer);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_request_log_messages")]
	private static extern int RequestLogs(nint h, [MarshalAs(UnmanagedType.LPUTF8Str)] string level);

	[DllImport("libmpv-2.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "mpv_terminate_destroy")]
	private static extern void Terminate(nint h);
}

