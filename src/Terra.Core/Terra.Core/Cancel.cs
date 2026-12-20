using System;
using System.Threading;

namespace Terra.Core;

public static class Cancel
{
	public sealed class State
	{
		public CancellationToken Token;

		public BuildGuard? Guard;
	}

	public sealed class Captured
	{
		private sealed class Rest : IDisposable
		{
			private readonly State? _o;

			public Rest(State? o)
			{
				_o = o;
			}

			public void Dispose()
			{
				Current.Value = _o;
			}
		}

		internal State? S;

		public IDisposable Restore()
		{
			State? value = Current.Value;
			Current.Value = S;
			return new Rest(value);
		}
	}

	private sealed class Scoped : IDisposable
	{
		private readonly State? _old;

		private bool _d;

		public Scoped(State? old)
		{
			_old = old;
		}

		public void Dispose()
		{
			if (!_d)
			{
				_d = true;
				Current.Value = _old;
			}
		}
	}

	private static readonly AsyncLocal<State?> Current = new AsyncLocal<State>();

	public static CancellationToken Token => Current.Value?.Token ?? default(CancellationToken);

	public static BuildGuard? Guard => Current.Value?.Guard;

	public static Captured Capture()
	{
		return new Captured
		{
			S = Current.Value
		};
	}

	public static IDisposable Scope(CancellationToken ct, BuildGuard? guard = null)
	{
		State value = Current.Value;
		CancellationToken token = ct;
		if (!token.CanBeCanceled && value != null)
		{
			token = value.Token;
		}
		Current.Value = new State
		{
			Token = token,
			Guard = (guard ?? value?.Guard)
		};
		return new Scoped(value);
	}

	public static void Poll()
	{
		State value = Current.Value;
		if (value != null)
		{
			value.Token.ThrowIfCancellationRequested();
			value.Guard?.Check();
		}
	}

	public static void Stage(string name)
	{
		State value = Current.Value;
		if (value?.Guard != null)
		{
			value.Guard.Stage = name;
		}
		Poll();
	}
}
