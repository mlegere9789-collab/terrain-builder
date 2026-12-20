namespace Terra.Pipeline;

public sealed record FuzzFailure(string Reader, int Iteration, string Kind, string Detail, string SavedAs);
