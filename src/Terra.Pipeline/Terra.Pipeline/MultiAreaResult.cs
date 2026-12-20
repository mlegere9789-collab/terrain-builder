using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Pipeline;

public sealed class MultiAreaResult : IDisposable
{
	public List<AreaResult> Areas { get; } = new List<AreaResult>();


	public List<AreaSeamReport> Seams { get; } = new List<AreaSeamReport>();


	public List<Msg> Messages { get; } = new List<Msg>();


	public bool Verified
	{
		get
		{
			if (Areas.Count > 0)
			{
				return Areas.All((AreaResult a) => a.Result.Verified);
			}
			return false;
		}
	}

	public string Hash => string.Join("|", Areas.Select((AreaResult a) => a.Name + "=" + a.Result.Hash));

	public void Dispose()
	{
		foreach (AreaResult area in Areas)
		{
			area.Result.Dispose();
		}
		Areas.Clear();
	}
}
