using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JKplayer.Core;

public sealed class MediaData
{
	public string Format { get; set; } = "jkplayer.media";

	public int SchemaVersion { get; set; } = 1;

	public Guid Id { get; set; } = Guid.NewGuid();

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public Guid? ProjectId { get; set; }

	public MediaReference Media { get; set; } = new MediaReference();

	public bool Favorite { get; set; } = true;

	public string Title { get; set; } = "";

	public List<string> Tags { get; set; } = new List<string>();

	public string? Cover { get; set; }

	public string Review { get; set; } = "";

	public PlaybackState Playback { get; set; } = new PlaybackState();

	public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

	[JsonExtensionData]
	public Dictionary<string, JsonElement>? Extra { get; set; }
}
