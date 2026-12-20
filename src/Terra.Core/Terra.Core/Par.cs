using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Core;

public static class Par
{
	private sealed class Restore : IDisposable
	{
		private readonly int? _old;

		private bool _done;

		public Restore(int? old)
		{
			_old = old;
		}

		public void Dispose()
		{
			if (!_done)
			{
				_done = true;
				Ambient.Value = _old;
			}
		}
	}

	private static readonly AsyncLocal<int?> Ambient = new AsyncLocal<int?>();

	private static int _default;

	private static long _parallelRuns;

	public static long ParallelRuns => Interlocked.Read(ref _parallelRuns);

	public static int DefaultDegree
	{
		get
		{
			return _default;
		}
		set
		{
			_default = Math.Max(0, value);
		}
	}

	public static int Degree
	{
		get
		{
			int num = Ambient.Value ?? _default;
			if (num > 0)
			{
				return num;
			}
			return Math.Max(1, Environment.ProcessorCount);
		}
	}

	public static IDisposable Scope(int maxDegree)
	{
		int? value = Ambient.Value;
		Ambient.Value = Math.Max(0, maxDegree);
		return new Restore(value);
	}

	public static void ForBlocks(long n, int block, Action<long, long> body)
	{
		Action<long, long> body2 = body;
		if (n <= 0)
		{
			return;
		}
		if (block < 1)
		{
			block = 1;
		}
		long num = (n + block - 1) / block;
		int degree = Degree;
		if (degree <= 1 || num <= 1)
		{
			for (long num2 = 0L; num2 < num; num2++)
			{
				Cancel.Poll();
				body2(num2 * block, Math.Min(n, (num2 + 1) * block));
			}
			return;
		}
		Interlocked.Increment(ref _parallelRuns);
		CancellationToken token = Cancel.Token;
		ParallelOptions parallelOptions = new ParallelOptions
		{
			MaxDegreeOfParallelism = degree,
			CancellationToken = token
		};
		Cancel.Captured captured = Cancel.Capture();
		try
		{
			Parallel.For(0L, num, parallelOptions, delegate(long b)
			{
				using (captured.Restore())
				{
					Cancel.Poll();
					body2(b * block, Math.Min(n, (b + 1) * block));
				}
			});
		}
		catch (AggregateException ex)
		{
			ReadOnlyCollection<Exception> innerExceptions = ex.Flatten().InnerExceptions;
			ExceptionDispatchInfo.Capture(innerExceptions.FirstOrDefault((Exception x) => !(x is OperationCanceledException)) ?? innerExceptions[0]).Throw();
		}
	}

	public static void For(long n, int block, Action<long> body)
	{
		Action<long> body2 = body;
		ForBlocks(n, block, delegate(long s, long e)
		{
			for (long num = s; num < e; num++)
			{
				body2(num);
			}
		});
	}

	public static T Reduce<T>(long n, int block, T identity, Func<long, long, T> blockFn, Func<T, T, T> combine)
	{
		Func<long, long, T> blockFn2 = blockFn;
		if (n <= 0)
		{
			return identity;
		}
		if (block < 1)
		{
			block = 1;
		}
		long num = (n + block - 1) / block;
		T[] parts = new T[num];
		ForBlocks(num, 1, delegate(long b0, long b1)
		{
			for (long num3 = b0; num3 < b1; num3++)
			{
				parts[num3] = blockFn2(num3 * block, Math.Min(n, (num3 + 1) * block));
			}
		});
		T val = identity;
		for (long num2 = 0L; num2 < num; num2++)
		{
			val = combine(val, parts[num2]);
		}
		return val;
	}
}
