using System.Collections.Generic;

namespace Terra.Core;

public sealed record BlockFix(string Id, string LabelKey, BlockFixAction Action, IReadOnlyList<string> Settings, bool Recommended = false);
