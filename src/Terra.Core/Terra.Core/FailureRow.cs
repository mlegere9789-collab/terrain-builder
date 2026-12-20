namespace Terra.Core;

public sealed record FailureRow(string File, string Reason, string NextStep)
{
	public string Text => File + ": " + Reason + " " + NextStep;
}
