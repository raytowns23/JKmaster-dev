using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace JKmaster;

public sealed class VideoHost : HwndHost
{
	private struct TrackMouse
	{
		public uint Size;

		public uint Flags;

		public nint Window;

		public uint HoverTime;
	}

	private struct Point
	{
		public int X;

		public int Y;
	}

	private bool tracking;

	private bool captured;

	public nint WindowHandle { get; private set; }

	public event Action<string, int, int, double>? PointerInput;

	protected override HandleRef BuildWindowCore(HandleRef parent)
	{
		WindowHandle = CreateWindowEx(0, "static", "", 1342177536, 0, 0, 640, 360, parent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
		if (WindowHandle == IntPtr.Zero)
		{
			throw new Win32Exception();
		}
		return new HandleRef(this, WindowHandle);
	}

	protected override void DestroyWindowCore(HandleRef hwnd)
	{
		DestroyWindow(hwnd.Handle);
		WindowHandle = IntPtr.Zero;
	}

	protected override nint WndProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
	{
		if (message == 132)
		{
			handled = true;
			return new IntPtr(1);
		}
		short num = (short)(((IntPtr)lParam).ToInt64() & 0xFFFF);
		short num2 = (short)((((IntPtr)lParam).ToInt64() >> 16) & 0xFFFF);
		string text;
		switch (message)
		{
		case 512:
			text = "move";
			break;
		case 513:
			text = "left-down";
			break;
		case 515:
			text = "left-double";
			break;
		case 514:
			text = "left-up";
			break;
		case 516:
		case 518:
			text = "right-down";
			break;
		case 517:
			text = "right-up";
			break;
		case 519:
		case 521:
			text = "middle-down";
			break;
		case 520:
			text = "middle-up";
			break;
		case 522:
			text = "wheel";
			break;
		default:
			text = null;
			break;
		}
		string text2 = text;
		if (text2 != null)
		{
			if (!tracking)
			{
				TrackMouse trackMouse = new TrackMouse
				{
					Size = (uint)Marshal.SizeOf<TrackMouse>(),
					Flags = 2u,
					Window = hwnd
				};
				TrackMouseEvent(ref trackMouse);
				tracking = true;
			}
			if (text2.EndsWith("-down"))
			{
				captured = true;
				SetCapture(hwnd);
			}
			if (text2 == "wheel")
			{
				Point point = new Point
				{
					X = num,
					Y = num2
				};
				ScreenToClient(hwnd, ref point);
				this.PointerInput?.Invoke(text2, point.X, point.Y, (double)(short)((((IntPtr)wParam).ToInt64() >> 16) & 0xFFFF) / 120.0);
			}
			else
			{
				this.PointerInput?.Invoke(text2, num, num2, 0.0);
			}
			if (text2.EndsWith("-up"))
			{
				captured = false;
				ReleaseCapture();
			}
			handled = true;
			return IntPtr.Zero;
		}
		if (message == 675)
		{
			tracking = false;
			this.PointerInput?.Invoke("leave", 0, 0, 0.0);
			handled = true;
		}
		if (message == 533 && captured)
		{
			captured = false;
			this.PointerInput?.Invoke("cancel", 0, 0, 0.0);
		}
		return base.WndProc(hwnd, message, wParam, lParam, ref handled);
	}

	[DllImport("user32.dll")]
	private static extern bool TrackMouseEvent(ref TrackMouse tracking);

	[DllImport("user32.dll")]
	private static extern nint SetCapture(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	private static extern bool ScreenToClient(nint hwnd, ref Point point);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint CreateWindowEx(int ex, string cls, string title, int style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);

	[DllImport("user32.dll")]
	private static extern bool DestroyWindow(nint hwnd);
}
