using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Grasshopper.Kernel;
using Rhino;
using Rhino.Collections;
using Rhino.Geometry;
using Terra.Core;

namespace Terra.Gh;

internal static class GhSettings
{
	public enum Kind
	{
		Bool,
		Int,
		Number,
		Text
	}

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static List<JobOption> Pending(string component, params string[] handled)
	{
		string[] handled2 = handled;
		return (from o in ComponentSettings.For(component)
			where !handled2.Contains<string>(o.Path, StringComparer.OrdinalIgnoreCase)
			select o).ToList();
	}

	private static Type Core(JobOption o)
	{
		return Nullable.GetUnderlyingType(o.Type) ?? o.Type;
	}

	public static List<(JobOption option, string nick, string description, Kind kind)> Plan(IReadOnlyList<JobOption> opts)
	{
		Dictionary<string, int> dictionary = opts.GroupBy<JobOption, string>((JobOption o) => o.Name, StringComparer.Ordinal).ToDictionary<IGrouping<string, JobOption>, string, int>((IGrouping<string, JobOption> g) => g.Key, (IGrouping<string, JobOption> g) => g.Count(), StringComparer.Ordinal);
		Job job = new Job();
		List<(JobOption, string, string, Kind)> list = new List<(JobOption, string, string, Kind)>();
		foreach (JobOption opt in opts)
		{
			Type type = Core(opt);
			string value = ((opt.Choices != null && type != typeof(bool)) ? (" One of: " + string.Join(", ", opt.Choices) + ".") : "");
			string item = $"{opt.Path}: {opt.TypeName}. Default {opt.GetText(job)}.{value}{((type.IsArray || type == typeof(List<string>)) ? " Separate the items with commas." : "")} Leave unconnected to keep the value of the job.";
			Kind item2 = ((!(type == typeof(bool))) ? ((type == typeof(int)) ? Kind.Int : ((type == typeof(double) || type == typeof(float) || type == typeof(long)) ? Kind.Number : Kind.Text)) : Kind.Bool);
			list.Add((opt, (dictionary[opt.Name] == 1) ? opt.Name : opt.Path, item, item2));
		}
		return list;
	}

	private static string? Read(IGH_DataAccess da, int index, JobOption o)
	{
		Type type = Core(o);
		if (type == typeof(bool))
		{
			bool flag = false;
			if (!da.GetData<bool>(index, ref flag))
			{
				return null;
			}
			if (!flag)
			{
				return "false";
			}
			return "true";
		}
		if (type == typeof(int))
		{
			int num = 0;
			if (!da.GetData<int>(index, ref num))
			{
				return null;
			}
			return num.ToString(Inv);
		}
		if (type == typeof(double) || type == typeof(float) || type == typeof(long))
		{
			double a = 0.0;
			if (!da.GetData<double>(index, ref a))
			{
				return null;
			}
			if (!(type == typeof(long)))
			{
				return a.ToString("R", Inv);
			}
			return Math.Round(a).ToString("R", Inv);
		}
		string text = "";
		if (!da.GetData<string>(index, ref text) || text == null)
		{
			return null;
		}
		return text;
	}

	public static int Apply(IGH_DataAccess da, int firstIndex, IReadOnlyList<JobOption> opts, Job job, Action<string> error)
	{
		int num = 0;
		for (int i = 0; i < opts.Count; i++)
		{
			string text = Read(da, firstIndex + i, opts[i]);
			if (text != null)
			{
				if (JobOptions.TrySet(job, opts[i].Path, text, out string error2))
				{
					num++;
				}
				else
				{
					error(error2);
				}
			}
		}
		return num;
	}

	public static (double[] xy, bool closed)? Polyline(Curve c, double tolerance)
	{
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		Polyline val = default(Polyline);
		if (!c.TryGetPolyline(ref val))
		{
			PolylineCurve val2 = c.ToPolyline(0, 0, RhinoMath.ToRadians(2.0), 0.0, 0.0, Math.Max(tolerance, 1E-06) * 0.25, 0.0, 0.0, true);
			if (val2 == null || !((Curve)val2).TryGetPolyline(ref val))
			{
				return null;
			}
		}
		List<double> list = new List<double>();
		foreach (Point3d item in (RhinoList<Point3d>)(object)val)
		{
			Point3d current = item;
			list.Add(((Point3d)(ref current)).X);
			list.Add(((Point3d)(ref current)).Y);
		}
		return (list.ToArray(), c.IsClosed);
	}
}
