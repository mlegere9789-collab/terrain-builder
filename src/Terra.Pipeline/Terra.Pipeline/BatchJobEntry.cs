namespace Terra.Pipeline;

public sealed record BatchJobEntry(int Index, string Job, string Name, int ExitCode, string Status, string? ErrorCode, string? Error, double Seconds, string Hash, bool Verified, string LogFile, string OutDir);
