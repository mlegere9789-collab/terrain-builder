namespace Terra.Core;

public sealed record PanelSummary(bool HasTerrain, string JobId, string Name, string Mode, string MaxError, string Exaggeration, PanelBadge Badge, string BadgeWord, int BadgeColor, string HashShort, int Faces, double AreaM2, int Parts);
