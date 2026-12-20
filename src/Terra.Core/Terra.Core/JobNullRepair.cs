using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace Terra.Core;

/// <summary>
/// A job file or a request can say <c>null</c> for a group of settings, or put <c>null</c> in a list. The program reads the groups without checking, so a null would end in
/// a NullReferenceException far from the cause. After reading, every setting that is null while a new job holds a value for it gets that default back, and a null entry is dropped from a list.
/// </summary>
internal static class JobNullRepair
{
	public static void Apply(object job)
	{
		Walk(job, Activator.CreateInstance(job.GetType()), 0);
	}

	private static void Walk(object o, object defaults, int depth)
	{
		if (o == null || defaults == null || depth > 12)
		{
			return;
		}
		foreach (PropertyInfo p in o.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
		{
			if (p.GetIndexParameters().Length != 0 || !p.CanRead || !p.CanWrite)
			{
				continue;
			}
			object def = p.GetValue(defaults);
			object v = p.GetValue(o);
			if (v == null)
			{
				if (def != null)
				{
					p.SetValue(o, def);
				}
				continue;
			}
			Type t = p.PropertyType;
			if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t.IsValueType)
			{
				continue;
			}
			if (v is IList list && !list.IsFixedSize)
			{
				for (int i = list.Count - 1; i >= 0; i--)
				{
					if (list[i] == null)
					{
						list.RemoveAt(i);
					}
				}
				foreach (object item in list)
				{
					if (item != null && IsTerraClass(item.GetType()))
					{
						Walk(item, Activator.CreateInstance(item.GetType()), depth + 1);
					}
				}
				continue;
			}
			if (v is IDictionary)
			{
				continue;
			}
			if (IsTerraClass(t) && t.GetConstructor(Type.EmptyTypes) != null)
			{
				Walk(v, def ?? Activator.CreateInstance(t), depth + 1);
			}
		}
	}

	private static bool IsTerraClass(Type t)
	{
		return t.IsClass && t.Namespace != null && t.Namespace.StartsWith("Terra", StringComparison.Ordinal) && t.GetConstructor(Type.EmptyTypes) != null;
	}
}
