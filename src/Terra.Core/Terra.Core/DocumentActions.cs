namespace Terra.Core;

public sealed record DocumentActions(bool Group, bool Lock, string Reason);
