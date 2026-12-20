using Terra.Core;

namespace Terra.Surface;

public sealed record DiagonalRuleRow(DiagonalRule Rule, double Volume, double Area, double DeltaVolume, double DeltaArea, long CellsDifferent, double FractionDifferent, double MaxDz);
