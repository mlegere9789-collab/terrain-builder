using System;

namespace Terra.Core;

/// <summary>How a coordinate of the job is converted to metres when the data's coordinate system counts in feet (or another unit).</summary>
public enum JobCoordinateKind
{
	/// <summary>A plan coordinate or length (x, y, a radius): multiplied by the horizontal factor.</summary>
	Horizontal,
	/// <summary>A list of x,y pairs: every number multiplied by the horizontal factor.</summary>
	HorizontalPairs,
	/// <summary>An elevation: multiplied by the vertical factor.</summary>
	Vertical,
	/// <summary>A gradient (a height per unit of distance): multiplied by the vertical factor and divided by the horizontal one.</summary>
	Slope,
	/// <summary>x, y, z of one point: the first two numbers by the horizontal factor, the third by the vertical one.</summary>
	Xyz
}

/// <summary>
/// Marks a number of the job that is a coordinate of the DATA's coordinate system (a place named in its units, not a length of the model). <see cref="JobUnits.ToMetres"/> converts every marked property; a guard test walks the
/// types of the whole job and fails when a number is neither marked nor named in its list of numbers that are not coordinates, and it plants a value in every marked property and checks that it was converted,
/// so a coordinate added to the job later cannot be forgotten.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class JobCoordinateAttribute : Attribute
{
	public JobCoordinateKind Kind { get; }

	public JobCoordinateAttribute(JobCoordinateKind kind)
	{
		Kind = kind;
	}
}
