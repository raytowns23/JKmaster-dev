using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace JKplayer.Core;

public sealed class ProjectStore(string directory)
{
	private ProjectCatalog catalog = new ProjectCatalog();

	private string CatalogPath => Path.Combine(directory, "projects.json");

	public IReadOnlyList<ProjectInfo> Projects => catalog.Projects.AsReadOnly();

	public ProjectInfo Active => catalog.Projects.Single((ProjectInfo p) => p.Id == catalog.ActiveProjectId);

	public void Load()
	{
		if (!File.Exists(CatalogPath))
		{
			ProjectInfo projectInfo = new ProjectInfo
			{
				Name = "默认项目",
				LegacyDirectory = true
			};
			ProjectCatalog obj = new ProjectCatalog
			{
				ActiveProjectId = projectInfo.Id
			};
			int num = 1;
			List<ProjectInfo> list = new List<ProjectInfo>(num);
			CollectionsMarshal.SetCount(list, num);
			Span<ProjectInfo> span = CollectionsMarshal.AsSpan(list);
			int index = 0;
			span[index] = projectInfo;
			obj.Projects = list;
			ProjectCatalog value = obj;
			Library.AtomicWrite(CatalogPath, value);
			catalog = value;
		}
		else
		{
			ProjectCatalog loaded = JsonSerializer.Deserialize<ProjectCatalog>(File.ReadAllText(CatalogPath), Library.Json);
			if (loaded == null || loaded.SchemaVersion != 1 || loaded.Projects == null || loaded.Projects.Count == 0 || loaded.Projects.Any((ProjectInfo p) => p == null || p.Id == Guid.Empty || string.IsNullOrWhiteSpace(p.Name)) || loaded.Projects.Select((ProjectInfo p) => p.Id).Distinct().Count() != loaded.Projects.Count || loaded.Projects.Select((ProjectInfo p) => p.Name).Distinct<string>(StringComparer.OrdinalIgnoreCase).Count() != loaded.Projects.Count || loaded.Projects.Count((ProjectInfo p) => p.LegacyDirectory) > 1 || !loaded.Projects.Any((ProjectInfo p) => p.Id == loaded.ActiveProjectId))
			{
				throw new InvalidDataException("项目列表损坏或版本不受支持，请保留 projects.json 并核对备份。");
			}
			catalog = loaded;
		}
	}

	public string DataDirectory(ProjectInfo project)
	{
		if (!project.LegacyDirectory)
		{
			return Path.Combine(directory, "projects", project.Id.ToString("N"));
		}
		return directory;
	}

	public Library Open(Guid id)
	{
		ProjectInfo project = Projects.Single((ProjectInfo p) => p.Id == id);
		Library library = new Library(DataDirectory(project), this, id);
		library.Load();
		return library;
	}

	private void Commit(List<ProjectInfo> projects, Guid active)
	{
		ProjectCatalog value = new ProjectCatalog
		{
			Projects = projects,
			ActiveProjectId = active
		};
		Library.AtomicWrite(CatalogPath, value);
		catalog = value;
	}

	public ProjectInfo Create(string name)
	{
		name = name.Trim();
		if (name.Length == 0 || name.Length > 80)
		{
			throw new InvalidDataException("项目名称请输入 1～80 个字符。");
		}
		if (Projects.Any((ProjectInfo p) => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
		{
			throw new InvalidDataException("已存在同名项目。");
		}
		ProjectInfo projectInfo = new ProjectInfo
		{
			Name = name
		};
		IReadOnlyList<ProjectInfo> projects = Projects;
		int num = 1 + projects.Count;
		List<ProjectInfo> list = new List<ProjectInfo>(num);
		CollectionsMarshal.SetCount(list, num);
		Span<ProjectInfo> span = CollectionsMarshal.AsSpan(list);
		int num2 = 0;
		foreach (ProjectInfo item in projects)
		{
			span[num2] = item;
			num2++;
		}
		span[num2] = projectInfo;
		Commit(list, Active.Id);
		return projectInfo;
	}

	public void Activate(Guid id)
	{
		if (!Projects.Any((ProjectInfo p) => p.Id == id))
		{
			throw new InvalidDataException("项目不存在。");
		}
		Commit(Projects.ToList(), id);
	}

	public void Delete(Guid id)
	{
		if (Projects.Count == 1)
		{
			throw new InvalidDataException("至少需要保留一个项目。");
		}
		if (id == Active.Id)
		{
			throw new InvalidDataException("请先切换项目再删除当前项目。");
		}
		ProjectInfo project = Projects.Single((ProjectInfo p) => p.Id == id);
		Commit(Projects.Where((ProjectInfo p) => p.Id != id).ToList(), Active.Id);
		string[] array = new string[3] { "index.json", "settings.json", "tags.json" };
		foreach (string text in array)
		{
			string[] array2 = new string[2] { "", ".bak" };
			foreach (string text2 in array2)
			{
				string path = Path.Combine(DataDirectory(project), text + text2);
				try
				{
					File.Delete(path);
				}
				catch (IOException)
				{
				}
				catch (UnauthorizedAccessException)
				{
				}
			}
		}
	}

	public ProjectOwnership Ownership(Guid current)
	{
		ProjectOwnership projectOwnership = new ProjectOwnership(Projects.Where((ProjectInfo p) => p.Id != current));
		foreach (ProjectInfo item in Projects.Where((ProjectInfo p) => p.Id != current))
		{
			string path = Path.Combine(DataDirectory(item), "index.json");
			if (!File.Exists(path))
			{
				continue;
			}
			try
			{
				LibraryIndex? libraryIndex = JsonSerializer.Deserialize<LibraryIndex>(File.ReadAllText(path), Library.Json);
				Library.ValidateIndex(libraryIndex);
				foreach (IndexEntry entry in libraryIndex.Entries)
				{
					projectOwnership.Add(entry, item);
					if (entry.MediaPath == null && File.Exists(entry.MetadataPath))
					{
						projectOwnership.AddMedia(Library.Read(entry.MetadataPath).VideoPath, item);
					}
				}
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is JsonException || ex is InvalidDataException) ? 1 : 0) != 0)
			{
				throw new InvalidDataException("无法核对项目“" + item.Name + "”的收藏归属，已停止添加或导入：" + ex.Message, ex);
			}
		}
		return projectOwnership;
	}
}
