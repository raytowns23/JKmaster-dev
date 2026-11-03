using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace JKplayer.Core;

public sealed class ProjectOwnership
{
	private readonly Dictionary<Guid, ProjectInfo> projects;

	private readonly Dictionary<Guid, ProjectInfo> ids = new Dictionary<Guid, ProjectInfo>();

	private readonly Dictionary<string, ProjectInfo> paths = new Dictionary<string, ProjectInfo>(StringComparer.OrdinalIgnoreCase);

	internal ProjectOwnership(IEnumerable<ProjectInfo> projects)
	{
		this.projects = projects.ToDictionary((ProjectInfo p) => p.Id);
	}

	internal void Add(IndexEntry entry, ProjectInfo project)
	{
		ids.TryAdd(entry.Id, project);
		paths.TryAdd(Path.GetFullPath(entry.MetadataPath), project);
		if (entry.MediaPath != null)
		{
			AddMedia(entry.MediaPath, project);
		}
	}

	internal void AddMedia(string path, ProjectInfo project)
	{
		paths.TryAdd(Path.GetFullPath(path), project);
	}

	public void EnsureAvailable(string video, MediaEntry? entry = null)
	{
		if (!paths.TryGetValue(Path.GetFullPath(video), out ProjectInfo value) && !paths.TryGetValue(Path.GetFullPath(video) + ".jkmeta.json", out value))
		{
			if (entry == null)
			{
				return;
			}
			if (!paths.TryGetValue(entry.MetadataPath, out value) && !ids.TryGetValue(entry.Data.Id, out value))
			{
				Guid? projectId = entry.Data.ProjectId;
				if (!projectId.HasValue)
				{
					return;
				}
				Guid valueOrDefault = projectId.GetValueOrDefault();
				if (!projects.TryGetValue(valueOrDefault, out value))
				{
					return;
				}
			}
		}
		throw new ProjectConflictException("该文件已在项目“" + value.Name + "”中，无法添加到当前项目。请切换到该项目管理。");
	}
}
