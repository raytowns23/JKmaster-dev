using System.Collections.Generic;

namespace JKmaster.Core;

public sealed record ScanResult(List<string> Paths, List<string> Errors);
