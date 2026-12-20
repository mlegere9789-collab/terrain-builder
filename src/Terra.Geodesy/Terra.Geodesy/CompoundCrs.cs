using System.Collections.Generic;
using System.Linq;

namespace Terra.Geodesy;

public sealed class CompoundCrs : ICrs
{
	public string Id { get; }

	public string Name { get; }

	public CrsKind Kind => CrsKind.Compound;

	public ICrs Horizontal { get; }

	public VerticalCrs Vertical { get; }

	public string AxisDirections => Horizontal.AxisDirections + Vertical.AxisDirections;

	public IReadOnlyList<string> Notes => Horizontal.Notes.Concat(Vertical.Notes).ToArray();

	public double[]? AreaOfUse => Horizontal.AreaOfUse;

	public CompoundCrs(string id, string name, ICrs horizontal, VerticalCrs vertical)
	{
		CrsKind kind = horizontal.Kind;
		if ((kind != 0 && kind != CrsKind.Projected && kind != CrsKind.Local) || 1 == 0)
		{
			throw new CrsException("A compound CRS needs a horizontal component that is geographic, projected or local.");
		}
		Id = id;
		Name = name;
		Horizontal = horizontal;
		Vertical = vertical;
	}

	public override string ToString()
	{
		return ((Id.Length > 0) ? (Id + " ") : "") + Name + " [compound]";
	}
}
