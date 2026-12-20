using System.Collections.Generic;

namespace Terra.Core;

public sealed record BlockHelp(string Code, IReadOnlyList<BlockFix> Fixes);
