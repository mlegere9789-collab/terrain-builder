using System;
using System.Linq;
using System.Reflection;

namespace Terra.Core;

public static class JobValidator
{
	public static Msg E192(string setting, string value, string allowed)
	{
		return new Msg("E192", Severity.Block, "The setting " + setting + " is outside its allowed range.", $"{setting} = {value} (allowed {allowed})", "Change the value to one inside the range, or leave the feature off.");
	}

	public static void Check(Job job)
	{
		Msg msg = Find(job);
		if ((object)msg != null)
		{
			throw new TerraException(msg);
		}
	}

	public static Msg? Find(Job job)
	{
		foreach (JobOption item in JobOptions.All)
		{
			object obj;
			try
			{
				obj = item.Get(job);
			}
			catch (Exception ex) when (((ex is TargetInvocationException || ex is InvalidOperationException) ? 1 : 0) != 0)
			{
				continue;
			}
			if (obj == null)
			{
				continue;
			}
			Type type = Nullable.GetUnderlyingType(item.Type) ?? item.Type;
			string value = JobOptions.Format(obj);
			if (type.IsEnum)
			{
				if (!Enum.IsDefined(type, obj))
				{
					return E192(item.Path, value, "one of " + string.Join(", ", Enum.GetNames(type)));
				}
				continue;
			}
			if (obj is double d && !Compat.IsFinite(d))
			{
				return E192(item.Path, value, "a finite number");
			}
			if (obj is float f && !Compat.IsFinite(f))
			{
				return E192(item.Path, value, "a finite number");
			}
			if (obj is double[] source && source.Any((double x) => !Compat.IsFinite(x)))
			{
				return E192(item.Path, value, "finite numbers");
			}
			if (!OptionRanges.Check(item.Path, obj, out string error))
			{
				string path = item.Path;
				OptionRange optionRange = OptionRanges.For(item.Path);
				return E192(path, value, ((object)optionRange != null) ? optionRange.Describe() : error);
			}
		}
		if (job.Input.HgtWestLon.HasValue != job.Input.HgtSouthLat.HasValue)
		{
			return E192("Input.HgtWestLon / Input.HgtSouthLat", job.Input.HgtWestLon.HasValue ? "only the west longitude is set" : "only the south latitude is set", "both or neither");
		}
		return RedetailRules.Find(job);
	}
}
