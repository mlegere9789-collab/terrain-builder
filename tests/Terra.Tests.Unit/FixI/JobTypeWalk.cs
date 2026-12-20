using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terra.Core;

namespace Terra.Tests.FixI;

/// <summary>Walks the type graph of <see cref="Job"/> (every public property of every Terra type reachable from it), with the chain of properties that leads to each.</summary>
internal static class JobTypeWalk
{
	public static List<(List<PropertyInfo> chain, PropertyInfo prop)> All(out List<string> foreign)
	{
		var found = new List<(List<PropertyInfo>, PropertyInfo)>();
		var seen = new HashSet<Type>();
		var ext = new List<string>();
		void Visit(Type t, List<PropertyInfo> chain)
		{
			t = Nullable.GetUnderlyingType(t) ?? t;
			if (t == typeof(string) || t.IsPrimitive || t.IsEnum || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(object))
			{
				return;
			}
			if (t.IsArray)
			{
				Visit(t.GetElementType(), chain);
				return;
			}
			if (t.IsGenericType)
			{
				foreach (Type a in t.GetGenericArguments())
				{
					Visit(a, chain);
				}
				return;
			}
			if (t.Namespace == null || !t.Namespace.StartsWith("Terra", StringComparison.Ordinal))
			{
				ext.Add(t.FullName);
				return;
			}
			if (!seen.Add(t))
			{
				return;
			}
			foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
			{
				if (p.GetIndexParameters().Length != 0)
				{
					continue;
				}
				var next = new List<PropertyInfo>(chain) { p };
				if (p.PropertyType == typeof(object))
				{
					ext.Add(t.Name + "." + p.Name + " (object)");
				}
				found.Add((chain, p));
				Visit(p.PropertyType, next);
			}
		}
		Visit(typeof(Job), new List<PropertyInfo>());
		foreign = ext;
		return found;
	}

	/// <summary>Every property of every type reachable from <see cref="Job"/> on EVERY path that leads to it (the same type reached by two paths appears twice, with its two chains).</summary>
	public static List<(List<PropertyInfo> chain, PropertyInfo prop)> EveryPath(out List<string> foreign)
	{
		var found = new List<(List<PropertyInfo>, PropertyInfo)>();
		var ext = new List<string>();
		void Visit(Type t, List<PropertyInfo> chain, List<Type> open)
		{
			t = Nullable.GetUnderlyingType(t) ?? t;
			if (t == typeof(string) || t.IsPrimitive || t.IsEnum || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(object))
			{
				return;
			}
			if (t.IsArray)
			{
				Visit(t.GetElementType(), chain, open);
				return;
			}
			if (t.IsGenericType)
			{
				foreach (Type a in t.GetGenericArguments())
				{
					Visit(a, chain, open);
				}
				return;
			}
			if (t.Namespace == null || !t.Namespace.StartsWith("Terra", StringComparison.Ordinal))
			{
				if (!ext.Contains(t.FullName))
				{
					ext.Add(t.FullName);
				}
				return;
			}
			if (open.Contains(t))
			{
				return;
			}
			var nowOpen = new List<Type>(open) { t };
			foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
			{
				if (p.GetIndexParameters().Length != 0)
				{
					continue;
				}
				found.Add((chain, p));
				Visit(p.PropertyType, new List<PropertyInfo>(chain) { p }, nowOpen);
			}
		}
		Visit(typeof(Job), new List<PropertyInfo>(), new List<Type>());
		foreign = ext;
		return found;
	}

	public static string Name(PropertyInfo p)
	{
		return p.DeclaringType.Name + "." + p.Name;
	}

	/// <summary>True for a property that holds numbers: double, float, int, long (also nullable) or an array/list of them.</summary>
	public static bool IsNumeric(Type t)
	{
		t = Nullable.GetUnderlyingType(t) ?? t;
		if (t.IsArray)
		{
			t = t.GetElementType();
		}
		else if (t.IsGenericType && typeof(IEnumerable).IsAssignableFrom(t) && t.GetGenericArguments().Length == 1)
		{
			t = t.GetGenericArguments()[0];
		}
		t = Nullable.GetUnderlyingType(t) ?? t;
		return t == typeof(double) || t == typeof(float) || t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(decimal);
	}

	/// <summary>Reads the property at the end of the chain (first element of every list on the way); null when the chain is not populated.</summary>
	public static object Read(Job job, List<PropertyInfo> chain, PropertyInfo prop)
	{
		object cur = job;
		foreach (PropertyInfo step in chain)
		{
			object next = step.GetValue(cur);
			if (next is IList list && next.GetType().IsGenericType)
			{
				if (list.Count == 0)
				{
					return null;
				}
				next = list[0];
			}
			if (next == null)
			{
				return null;
			}
			cur = next;
		}
		return prop.GetValue(cur);
	}

	/// <summary>Creates the objects of the chain (one item in every list on the way) and returns the object that holds the property.</summary>
	public static object Holder(Job job, List<PropertyInfo> chain)
	{
		object cur = job;
		foreach (PropertyInfo step in chain)
		{
			object next = step.GetValue(cur);
			if (next == null)
			{
				next = Activator.CreateInstance(step.PropertyType);
				step.SetValue(cur, next);
			}
			if (next is IList list && next.GetType().IsGenericType)
			{
				if (list.Count == 0)
				{
					list.Add(Activator.CreateInstance(next.GetType().GetGenericArguments()[0]));
				}
				next = list[0];
			}
			cur = next;
		}
		return cur;
	}
}
