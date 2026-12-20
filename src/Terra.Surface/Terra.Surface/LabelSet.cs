using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public sealed class LabelSet
{
	public IReadOnlyList<LabelItem> Items { get; init; } = Array.Empty<LabelItem>();


	public double Z { get; init; }

	public double StrokeWidth { get; init; }

	public LabelReading Reading { get; init; }

	public (double x0, double y0, double x1, double y1) Block { get; init; }

	public double TextHeight { get; init; }

	public IEnumerable<IReadOnlyList<(double x, double y, double z)>> AllPolylines => Items.SelectMany((LabelItem i) => i.Polylines);

	public IReadOnlyList<string> Lines => (from i in Items
		where i.Kind == "text"
		select i.Text).ToList();

	public LabelSet Transform(ModelTransform xf)
	{
		ModelTransform xf2 = xf;
		List<LabelItem> items = Items.Select((LabelItem i) => new LabelItem(i.Kind, i.Text, i.TextHeight * xf2.Scale, ((IEnumerable<IReadOnlyList<(double, double, double)>>)i.Polylines).Select((Func<IReadOnlyList<(double, double, double)>, IReadOnlyList<(double, double, double)>>)((IReadOnlyList<(double x, double y, double z)> pl) => pl.Select(((double x, double y, double z) p) => xf2.Apply(p.x, p.y, p.z)).ToList())).ToList())).ToList();
		(double, double, double) tuple = xf2.Apply(Block.x0, Block.y0, Z);
		(double, double, double) tuple2 = xf2.Apply(Block.x1, Block.y1, Z);
		return new LabelSet
		{
			Items = items,
			Z = tuple.Item3,
			StrokeWidth = StrokeWidth * xf2.Scale,
			Reading = Reading,
			Block = (x0: Math.Min(tuple.Item1, tuple2.Item1), y0: Math.Min(tuple.Item2, tuple2.Item2), x1: Math.Max(tuple.Item1, tuple2.Item1), y1: Math.Max(tuple.Item2, tuple2.Item2)),
			TextHeight = TextHeight * xf2.Scale
		};
	}
}
