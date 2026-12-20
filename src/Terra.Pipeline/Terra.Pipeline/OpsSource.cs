using System;
using Terra.Core;

namespace Terra.Pipeline;

public sealed class OpsSource : IElevationSource
{
	private readonly float[] _v;

	public GridWindow Window { get; }

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public OpsSource(GridInfo info, GridWindow window, float[] values, SourceProvenance prov)
	{
		if (values.LongLength != window.Count)
		{
			throw new ArgumentException("size mismatch");
		}
		Info = info;
		Window = window;
		_v = values;
		Provenance = prov;
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		if (dest.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		dest.Slice(0, (int)w.Count).Fill(Info.NoData);
		GridWindow gridWindow = w.Intersect(Window);
		if (!gridWindow.IsEmpty)
		{
			for (int i = 0; i < gridWindow.Rows; i++)
			{
				_v.AsSpan((gridWindow.Row0 - Window.Row0 + i) * Window.Cols + (gridWindow.Col0 - Window.Col0), gridWindow.Cols).CopyTo(dest.Slice((gridWindow.Row0 - w.Row0 + i) * w.Cols + (gridWindow.Col0 - w.Col0), gridWindow.Cols));
			}
		}
	}
}
