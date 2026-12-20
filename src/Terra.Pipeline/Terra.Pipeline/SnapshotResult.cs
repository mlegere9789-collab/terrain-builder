using System.Collections.Generic;
using Terra.Core;

namespace Terra.Pipeline;

public sealed record SnapshotResult(byte[] Data, SnapshotInfo Info, IReadOnlyDictionary<string, string> UserText);
