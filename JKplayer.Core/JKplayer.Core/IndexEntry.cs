using System;
using System.Text.Json.Serialization;

namespace JKplayer.Core;

public sealed class IndexEntry
{
	public Guid Id { get; set; }

	public string MetadataPath { get; set; } = "";

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? MediaPath { get; set; }
}
