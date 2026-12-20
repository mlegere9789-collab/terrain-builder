using System;
using System.Collections.Generic;
using System.Threading;
using Terra.Core;

namespace Terra.Pipeline;

public sealed class RedetailCoverage
{
	public sealed class Scope : IDisposable
	{
		private readonly bool _owner;

		public RedetailCoverage Coverage { get; }

		internal Scope(RedetailCoverage c, bool owner)
		{
			Coverage = c;
			_owner = owner;
		}

		public void Finish(Job job)
		{
			if (!_owner)
			{
				return;
			}
			foreach (RedetailRegion redetail in job.Tin.Redetails)
			{
				lock (Coverage._touched)
				{
					if (!Coverage._touched.Contains(redetail.Name.Trim()))
					{
						throw new TerraException(TinMessages.E186("region '" + redetail.Name + "': no triangle of the model has its centre in that region"));
					}
				}
			}
		}

		public void Dispose()
		{
			if (_owner)
			{
				Cur.Value = null;
			}
		}
	}

	private static readonly AsyncLocal<RedetailCoverage?> Cur = new AsyncLocal<RedetailCoverage>();

	private readonly HashSet<string> _touched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	internal void Touch(string name)
	{
		lock (_touched)
		{
			_touched.Add(name.Trim());
		}
	}

	public static Scope Enter()
	{
		RedetailCoverage value = Cur.Value;
		if (value != null)
		{
			return new Scope(value, owner: false);
		}
		RedetailCoverage redetailCoverage = new RedetailCoverage();
		Cur.Value = redetailCoverage;
		return new Scope(redetailCoverage, owner: true);
	}
}
