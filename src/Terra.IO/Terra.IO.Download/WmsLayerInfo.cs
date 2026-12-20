using System.Collections.Generic;

namespace Terra.IO.Download;

public sealed record WmsLayerInfo(string Name, string Title, IReadOnlyList<string> Crs, string Attribution, double? MinScaleDenominator, double? MaxScaleDenominator);
