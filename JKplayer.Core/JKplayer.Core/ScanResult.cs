using System.Collections.Generic;

namespace JKplayer.Core;

public sealed record ScanResult(List<string> Paths, List<string> Errors);
