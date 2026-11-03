using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace JKplayer.Core;

public static class MediaFormats
{
	public const string ImagePattern = "*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.gif;*.webp;*.tif;*.tiff;*.ico;*.psd";

	public const string VideoPattern = "*.mkv;*.mp4;*.avi;*.webm;*.mov;*.wmv;*.flv;*.m4v;*.ts;*.m2ts;*.mpg;*.mpeg";

	private static readonly HashSet<string> images = (from p in "*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.gif;*.webp;*.tif;*.tiff;*.ico;*.psd".Split(';')
		select p.Substring(1, p.Length - 1)).ToHashSet<string>(StringComparer.OrdinalIgnoreCase);

	public static bool IsImage(string? path)
	{
		if (path != null)
		{
			return images.Contains(Path.GetExtension(path));
		}
		return false;
	}
}
