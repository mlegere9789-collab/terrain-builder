using System.Collections.Generic;
using Terra.Core;

namespace Terra.IO;

public sealed record AoiImportResult(IReadOnlyList<Aoi> Aois, IReadOnlyList<Msg> Messages, string Crs, string Format);
