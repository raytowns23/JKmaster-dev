using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using JKmaster.Core;

namespace JKmaster;

internal static class VideoCover
{
	private struct Size
	{
		public int Width;

		public int Height;
	}

	[ComImport]
	[Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IShellItemImageFactory
	{
		[PreserveSig]
		int GetImage(Size size, uint flags, out nint bitmap);
	}

	private static readonly BlockingCollection<(string Path, TaskCompletionSource<BitmapSource?> Result)> pending;

	private static readonly ConcurrentDictionary<string, Task<BitmapSource?>> cache;

	static VideoCover()
	{
		pending = new BlockingCollection<(string, TaskCompletionSource<BitmapSource>)>();
		cache = new ConcurrentDictionary<string, Task<BitmapSource>>(StringComparer.OrdinalIgnoreCase);
		Thread thread = new Thread((ThreadStart)delegate
		{
			foreach (var item in pending.GetConsumingEnumerable())
			{
				BitmapSource bitmapSource = null;
				IShellItemImageFactory factory = null;
				nint bitmap = IntPtr.Zero;
				try
				{
					if (!MediaFormats.IsImage(item.Path))
					{
						goto IL_0048;
					}
					bitmapSource = MpvPlayer.DecodePreview(item.Path);
					if (bitmapSource == null)
					{
						goto IL_0048;
					}
					goto end_IL_0027;
					IL_0048:
					Guid iid = typeof(IShellItemImageFactory).GUID;
					if (SHCreateItemFromParsingName(item.Path, IntPtr.Zero, ref iid, out factory) >= 0 && factory.GetImage(new Size
					{
						Width = 440,
						Height = 248
					}, 8u, out bitmap) >= 0 && bitmap != IntPtr.Zero)
					{
						bitmapSource = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
						bitmapSource.Freeze();
					}
					end_IL_0027:;
				}
				catch (Exception)
				{
				}
				finally
				{
					if (bitmap != IntPtr.Zero)
					{
						DeleteObject(bitmap);
					}
					if (factory != null)
					{
						Marshal.ReleaseComObject(factory);
					}
					item.Result.TrySetResult(bitmapSource);
				}
			}
		});
		thread.IsBackground = true;
		thread.Name = "JKmaster video covers";
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
	}

	public static async Task<BitmapSource?> LoadAsync(MediaEntry entry)
	{
		if (MediaFormats.IsImage(entry.VideoPath))
		{
			return await LoadThumbnailAsync(entry.VideoPath);
		}
		if (entry.Data.Cover != null)
		{
			try
			{
				string imagePath = Library.ResolveCover(entry.MetadataPath, entry.Data.Cover);
				return await Task.Run(delegate
				{
					using FileStream streamSource = File.OpenRead(imagePath);
					BitmapImage bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.DecodePixelWidth = 440;
					bitmapImage.StreamSource = streamSource;
					bitmapImage.EndInit();
					bitmapImage.Freeze();
					return bitmapImage;
				});
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException) ? 1 : 0) != 0)
			{
			}
		}
		return await LoadThumbnailAsync(entry.VideoPath);
	}

	private static Task<BitmapSource?> LoadThumbnailAsync(string path)
	{
		if (!File.Exists(path))
		{
			return Task.FromResult<BitmapSource>(null);
		}
		string key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks;
		return cache.GetOrAdd(key, delegate
		{
			TaskCompletionSource<BitmapSource> taskCompletionSource = new TaskCompletionSource<BitmapSource>(TaskCreationOptions.RunContinuationsAsynchronously);
			pending.Add((path, taskCompletionSource));
			return taskCompletionSource.Task;
		});
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHCreateItemFromParsingName(string path, nint bindContext, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint value);
}
