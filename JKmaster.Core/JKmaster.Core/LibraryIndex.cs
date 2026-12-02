using System.Collections.Generic;

namespace JKmaster.Core;

public sealed class LibraryIndex
{
	public int SchemaVersion { get; set; } = 1;

	public List<string> ScanRoots { get; set; } = new List<string>();

	public List<IndexEntry> Entries { get; set; } = new List<IndexEntry>();
}
