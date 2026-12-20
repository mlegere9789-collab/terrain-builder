namespace Terra.IO;

/// <summary>A point-cloud file whose coordinate system counts in a unit other than the metre: it is presented in metres (<see cref="UnitScaledPointCloud"/>). Metres per original unit of the plan coordinates and of the heights, and the coordinate system the file was in.</summary>
public sealed record CloudUnits(string Path, double Horizontal, double Vertical, string OriginalCrs);
