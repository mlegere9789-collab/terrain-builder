using System.Collections.Generic;
using Terra.Core;

namespace Terra.Pipeline;

public static class Budgets
{
	public static long MemoryBudgetBytes(LimitsOptions l)
	{
		if (l.MemoryBudgetMB > 0)
		{
			return l.MemoryBudgetMB * 1048576;
		}
		long num = Compat.TotalAvailableMemoryBytes();
		if (num <= 0)
		{
			return 4294967296L;
		}
		return (long)((double)num * 0.7);
	}

	public static BuildGuard MakeGuard(LimitsOptions l)
	{
		return new BuildGuard
		{
			MaxManagedBytes = MemoryBudgetBytes(l),
			MaxSeconds = l.TimeBudgetSeconds
		};
	}

	public static List<Msg> Check(BuildEstimate est, SurfaceOptions surface, LimitsOptions limits, bool adaptive)
	{
		List<Msg> list = new List<Msg>();
		long num = MemoryBudgetBytes(limits);
		double num2 = (est.Exact ? 1.0 : 1.25);
		if ((double)est.PeakMemoryBytes > (double)num * num2)
		{
			list.Add(TinMessages.E185(est.MemoryMB, (double)num / 1048576.0));
		}
		else if ((double)est.PeakMemoryBytes > (double)num * 0.8)
		{
			list.Add(TinMessages.W321(est.MemoryMB, (double)num / 1048576.0));
		}
		if (est.TopFaces > surface.FaceBudget)
		{
			if (!adaptive)
			{
				list.Add(Messages.E140(est.TopFaces, surface.FaceBudget));
			}
			else
			{
				list.Add(Messages.W309((double)est.TopFaces / 1000000.0, (double)surface.FaceBudget / 1000000.0));
			}
		}
		if (limits.TimeBudgetSeconds > 0.0 && est.Seconds > limits.TimeBudgetSeconds)
		{
			list.Add(TinMessages.W322(est.Seconds, limits.TimeBudgetSeconds));
		}
		else if (est.Seconds > 300.0)
		{
			list.Add(TinMessages.W325(est.Seconds, 300.0));
		}
		return list;
	}
}
