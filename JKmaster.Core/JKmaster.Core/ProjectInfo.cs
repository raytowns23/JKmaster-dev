using System;

namespace JKmaster.Core;

public sealed class ProjectInfo
{
	public Guid Id { get; set; } = Guid.NewGuid();

	public string Name { get; set; } = "";

	public bool LegacyDirectory { get; set; }

	public override string ToString()
	{
		return Name;
	}
}
