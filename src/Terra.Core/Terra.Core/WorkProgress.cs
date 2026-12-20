namespace Terra.Core;

public sealed class WorkProgress
{
	public string Step { get; }

	public int Done { get; }

	public int Total { get; }

	public double Seconds { get; }

	public WorkProgress(string step, int done, int total, double seconds)
	{
		Step = step;
		Done = done;
		Total = total;
		Seconds = seconds;
	}
}
