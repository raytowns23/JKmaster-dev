using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace JKplayer.Core;

public sealed class Library
{
	public const string Suffix = ".jkmeta.json";

	public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		WriteIndented = true
	};

	private readonly string directory;

	private readonly ProjectStore? projects;

	private readonly Guid? projectId;

	public LibraryIndex Index { get; private set; } = new LibraryIndex();

	public List<string> Tags { get; private set; } = new List<string>();

	public AppSettings Settings { get; private set; } = new AppSettings();

	public Library(string directory, ProjectStore? projects = null, Guid? projectId = null)
	{
		this.directory = directory;
		this.projects = projects;
		this.projectId = projectId;
	}

	public void Load()
	{
		Index = ReadLocal<LibraryIndex>("index.json") ?? new LibraryIndex();
		Settings = ReadLocal<AppSettings>("settings.json") ?? new AppSettings();
		Tags = ReadLocal<List<string>>("tags.json") ?? new List<string>();
		ValidateIndex(Index);
	}

	internal static void ValidateIndex(LibraryIndex? index)
	{
		if (index == null || index.SchemaVersion != 1 || index.Entries == null || index.ScanRoots == null || index.Entries.Any((IndexEntry e) => e == null || e.Id == Guid.Empty || string.IsNullOrWhiteSpace(e.MetadataPath)) || index.ScanRoots.Any(string.IsNullOrWhiteSpace))
		{
			throw new InvalidDataException("本地索引格式不受支持。请保留文件并重新导入收藏。");
		}
	}

	private T? ReadLocal<T>(string name)
	{
		if (!File.Exists(Path.Combine(directory, name)))
		{
			return default(T);
		}
		return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(directory, name)), Json);
	}

	public void SaveIndex()
	{
		AtomicWrite(Path.Combine(directory, "index.json"), Index);
	}

	public void SaveSettings()
	{
		AtomicWrite(Path.Combine(directory, "settings.json"), Settings);
	}

	public static void AtomicWrite<T>(string path, T value)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
		string text = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			using (FileStream fileStream = new FileStream(text, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
			{
				JsonSerializer.Serialize(fileStream, value, Json);
				fileStream.Flush(flushToDisk: true);
			}
			if (File.Exists(path))
			{
				File.Replace(text, path, path + ".bak", ignoreMetadataErrors: true);
			}
			else
			{
				File.Move(text, path);
			}
		}
		finally
		{
			if (File.Exists(text))
			{
				File.Delete(text);
			}
		}
	}

	public static string ResolveVideo(string metadataPath, string relative)
	{
		if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative))
		{
			throw new InvalidDataException("视频路径必须是相对路径。");
		}
		string directoryName = Path.GetDirectoryName(Path.GetFullPath(metadataPath));
		string fullPath = Path.GetFullPath(Path.Combine(directoryName, relative));
		if (!fullPath.StartsWith(directoryName + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidDataException("视频路径不能指向附属文件目录之外。");
		}
		return fullPath;
	}

	private static string Digest(byte[] bytes)
	{
		return Convert.ToHexString(SHA256.HashData(bytes));
	}

	public static MediaEntry Read(string path)
	{
		byte[] array = File.ReadAllBytes(path);
		MediaData mediaData = JsonSerializer.Deserialize<MediaData>(array, Json) ?? throw new InvalidDataException("空数据。");
		using JsonDocument jsonDocument = JsonDocument.Parse((ReadOnlyMemory<byte>)array, default(JsonDocumentOptions));
		string[] array2 = new string[4] { "format", "schemaVersion", "id", "media" };
		foreach (string text in array2)
		{
			if (!jsonDocument.RootElement.TryGetProperty(text, out var _))
			{
				throw new InvalidDataException("缺少字段：" + text);
			}
		}
		bool flag = mediaData.Format != "jkplayer.media" || mediaData.SchemaVersion != 1 || mediaData.Id == Guid.Empty || mediaData.Media == null || mediaData.Tags == null || mediaData.Tags.Any((string t) => t == null) || mediaData.Playback == null || mediaData.Title == null || mediaData.Review == null || !double.IsFinite(mediaData.Playback.PositionSeconds) || mediaData.Playback.PositionSeconds < 0.0;
		if (!flag)
		{
			int i = mediaData.Playback.RotationDegrees;
			bool flag2 = ((i < 0 || i > 359) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new InvalidDataException("数据格式或版本不受支持。");
		}
		ResolveVideo(path, mediaData.Media.RelativePath);
		if (string.IsNullOrWhiteSpace(mediaData.Cover))
		{
			mediaData.Cover = null;
		}
		if (mediaData.Cover != null)
		{
			ResolveCover(path, mediaData.Cover);
		}
		return new MediaEntry
		{
			MetadataPath = Path.GetFullPath(path),
			Data = mediaData,
			Revision = Digest(array)
		};
	}

	public ProjectOwnership? Ownership()
	{
		Guid? guid = projectId;
		if (guid.HasValue)
		{
			Guid valueOrDefault = guid.GetValueOrDefault();
			return projects?.Ownership(valueOrDefault);
		}
		return null;
	}

	public bool CanAutoImport(MediaEntry entry)
	{
		Guid? guid = projectId;
		if (guid.HasValue && entry.Data.ProjectId.HasValue)
		{
			guid = entry.Data.ProjectId;
			Guid? guid2 = projectId;
			if (guid.HasValue != guid2.HasValue)
			{
				return false;
			}
			if (!guid.HasValue)
			{
				return true;
			}
			return guid.GetValueOrDefault() == guid2.GetValueOrDefault();
		}
		return true;
	}

	public void EnsureAvailable(string video, MediaEntry? entry = null, ProjectOwnership? ownership = null)
	{
		(ownership ?? Ownership())?.EnsureAvailable(video, entry);
	}

	public void Track(MediaEntry entry, ProjectOwnership? ownership = null)
	{
		EnsureAvailable(entry.VideoPath, entry, ownership);
		Guid? guid = projectId;
		if (guid.HasValue)
		{
			Guid valueOrDefault = guid.GetValueOrDefault();
			if (entry.Data.ProjectId != valueOrDefault)
			{
				entry.Data.ProjectId = valueOrDefault;
				Save(entry);
			}
		}
		IndexEntry indexEntry = Index.Entries.FirstOrDefault((IndexEntry e) => string.Equals(e.MetadataPath, entry.MetadataPath, StringComparison.OrdinalIgnoreCase));
		if (indexEntry == null)
		{
			Index.Entries.Add(new IndexEntry
			{
				Id = entry.Data.Id,
				MetadataPath = entry.MetadataPath,
				MediaPath = entry.VideoPath
			});
		}
		else
		{
			indexEntry.Id = entry.Data.Id;
			indexEntry.MediaPath = entry.VideoPath;
		}
	}

	public MediaEntry Collect(string video)
	{
		video = Path.GetFullPath(video);
		if (!File.Exists(video))
		{
			throw new FileNotFoundException("视频不存在。", video);
		}
		string path = video + ".jkmeta.json";
		ProjectOwnership ownership = Ownership();
		EnsureAvailable(video, null, ownership);
		MediaEntry mediaEntry;
		if (File.Exists(path))
		{
			mediaEntry = Read(path);
		}
		else
		{
			MediaData value = new MediaData
			{
				ProjectId = projectId,
				Title = Path.GetFileNameWithoutExtension(video),
				Media = new MediaReference
				{
					RelativePath = Path.GetFileName(video),
					Size = new FileInfo(video).Length
				}
			};
			AtomicWrite(path, value);
			mediaEntry = Read(path);
		}
		EnsureAvailable(video, mediaEntry, ownership);
		mediaEntry.Data.Favorite = true;
		DiscoverCover(mediaEntry);
		Save(mediaEntry);
		Track(mediaEntry, ownership);
		SaveIndex();
		return mediaEntry;
	}

	public static void Save(MediaEntry entry)
	{
		if (!File.Exists(entry.MetadataPath) || Digest(File.ReadAllBytes(entry.MetadataPath)) != entry.Revision)
		{
			throw new IOException("附属数据已被外部修改或移走。请先刷新并核对内容，本次未覆盖原文件。");
		}
		entry.Data.UpdatedAt = DateTimeOffset.UtcNow;
		AtomicWrite(entry.MetadataPath, entry.Data);
		entry.Revision = Digest(File.ReadAllBytes(entry.MetadataPath));
	}

	public void Delete(MediaEntry entry)
	{
		if (File.Exists(entry.MetadataPath) && Digest(File.ReadAllBytes(entry.MetadataPath)) != entry.Revision)
		{
			throw new IOException("附属数据已被外部修改。请刷新核对后再删除。");
		}
		List<IndexEntry> entries = Index.Entries;
		Index.Entries = entries.Where((IndexEntry e) => !string.Equals(e.MetadataPath, entry.MetadataPath, StringComparison.OrdinalIgnoreCase)).ToList();
		try
		{
			SaveIndex();
		}
		catch
		{
			Index.Entries = entries;
			throw;
		}
		try
		{
			File.Delete(entry.MetadataPath);
		}
		catch
		{
			Index.Entries = entries;
			SaveIndex();
			throw;
		}
	}

	public static string ResolveCover(string metadataPath, string name)
	{
		bool flag = string.IsNullOrWhiteSpace(name);
		if (!flag)
		{
			bool flag2 = ((name == "." || name == "..") ? true : false);
			flag = flag2;
		}
		if (flag || Path.GetFileName(name) != name || name.IndexOfAny(new char[3] { '/', '\\', ':' }) >= 0)
		{
			throw new InvalidDataException("封面必须是视频同目录下的图片文件名。");
		}
		return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(metadataPath)), name);
	}

	public static bool DiscoverCover(MediaEntry entry)
	{
		if (MediaFormats.IsImage(entry.VideoPath))
		{
			return false;
		}
		if (!string.IsNullOrWhiteSpace(entry.Data.Cover))
		{
			return false;
		}
		try
		{
			string directoryName = Path.GetDirectoryName(entry.VideoPath);
			if (!directoryName.Equals(Path.GetDirectoryName(entry.MetadataPath), StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			string stem = Path.GetFileNameWithoutExtension(entry.VideoPath);
			string[] extensions = new string[8] { ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif", ".tif", ".tiff" };
			string text = (from p in Directory.EnumerateFiles(directoryName, "*", SearchOption.TopDirectoryOnly)
				where Path.GetFileNameWithoutExtension(p).Equals(stem, StringComparison.OrdinalIgnoreCase)
				orderby Array.FindIndex(extensions, (string e) => e.Equals(Path.GetExtension(p), StringComparison.OrdinalIgnoreCase))
				select p).FirstOrDefault((string p) => extensions.Contains<string>(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0);
			if (text == null)
			{
				return false;
			}
			entry.Data.Cover = Path.GetFileName(text);
			return true;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	public void MergeTags(IEnumerable<MediaEntry> entries)
	{
		List<string> list = Tags.Concat(entries.SelectMany((MediaEntry e) => e.Data.Tags)).Distinct<string>(StringComparer.Ordinal).ToList();
		if (!list.SequenceEqual(Tags))
		{
			AtomicWrite(Path.Combine(directory, "tags.json"), list);
			Tags = list;
		}
	}

	public void AddTag(string tag)
	{
		tag = tag.Trim();
		if (tag.Length == 0)
		{
			throw new InvalidDataException("标签不能为空。");
		}
		if (!Tags.Contains(tag))
		{
			List<string> list = Tags.Append(tag).ToList();
			AtomicWrite(Path.Combine(directory, "tags.json"), list);
			Tags = list;
		}
	}

	public void DeleteTags(IEnumerable<string> tags)
	{
		HashSet<string> removed = tags.ToHashSet<string>(StringComparer.Ordinal);
		List<MediaEntry> list = (from e in Index.Entries
			select Read(e.MetadataPath) into e
			where e.Data.Tags.Any(removed.Contains)
			select e).ToList();
		ProjectOwnership ownership = Ownership();
		foreach (MediaEntry item in list)
		{
			EnsureAvailable(item.VideoPath, item, ownership);
		}
		foreach (MediaEntry item2 in list)
		{
			item2.Data.Tags.RemoveAll(removed.Contains);
			Save(item2);
		}
		List<string> list2 = Tags.Where((string t) => !removed.Contains(t)).ToList();
		AtomicWrite(Path.Combine(directory, "tags.json"), list2);
		Tags = list2;
	}

	public static ScanResult Scan(string root)
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		Stack<string> stack = new Stack<string>();
		stack.Push(Path.GetFullPath(root));
		string result;
		while (stack.TryPop(out result))
		{
			try
			{
				list.AddRange(Directory.GetFiles(result, "*.jkmeta.json"));
				string[] directories = Directory.GetDirectories(result);
				foreach (string text in directories)
				{
					if ((File.GetAttributes(text) & FileAttributes.ReparsePoint) == 0)
					{
						stack.Push(text);
					}
				}
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				list2.Add(result + "：" + ex.Message);
			}
		}
		return new ScanResult(list, list2);
	}
}
