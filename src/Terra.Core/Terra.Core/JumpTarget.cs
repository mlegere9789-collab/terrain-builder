namespace Terra.Core;

public sealed record JumpTarget(StepId Step, string Section, bool InMore, string? Group, string ControlId);
