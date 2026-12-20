namespace Terra.IO;

public sealed record XyzReport(char Delimiter, string ColumnOrder, double Step, int Cols, int Rows, long Points, long Missing, long Duplicates, bool HasHeader, string FastAxis, bool XDescending, bool YDescending);
