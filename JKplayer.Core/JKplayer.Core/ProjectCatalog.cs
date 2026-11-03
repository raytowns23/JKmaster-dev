using System;
using System.Collections.Generic;

namespace JKplayer.Core;

public sealed class ProjectCatalog
{
	public int SchemaVersion { get; set; } = 1;

	public Guid ActiveProjectId { get; set; }

	public List<ProjectInfo> Projects { get; set; } = new List<ProjectInfo>();
}
