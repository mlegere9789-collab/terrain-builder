namespace Terra.Verify;

public sealed record Metric(string Label, string Value, string Unit = "");
