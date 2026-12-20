using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Geodesy;

public sealed class WktNode
{
	public string Name { get; }

	public List<object> Args { get; } = new List<object>();


	public IEnumerable<WktNode> Children => Args.OfType<WktNode>();

	public WktNode(string name)
	{
		Name = name;
	}

	public WktNode? Child(params string[] names)
	{
		string[] names2 = names;
		return Children.FirstOrDefault((WktNode c) => names2.Contains<string>(c.Name, StringComparer.OrdinalIgnoreCase));
	}

	public IEnumerable<WktNode> ChildrenNamed(params string[] names)
	{
		string[] names2 = names;
		return Children.Where((WktNode c) => names2.Contains<string>(c.Name, StringComparer.OrdinalIgnoreCase));
	}

	public string Text(int i = 0)
	{
		if (Args.Count <= i || !(Args[i] is string result))
		{
			return "";
		}
		return result;
	}

	public double? Number(int i)
	{
		if (Args.Count <= i)
		{
			return null;
		}
		object obj = Args[i];
		if (obj is double)
		{
			return (double)obj;
		}
		return null;
	}

	public string? AuthorityId()
	{
		WktNode wktNode = Child("AUTHORITY", "ID");
		if (wktNode == null || wktNode.Args.Count < 2)
		{
			return null;
		}
		object obj = wktNode.Args[1];
		string text2 = ((obj is string text) ? text : ((!(obj is double num)) ? "" : num.ToString("0", CultureInfo.InvariantCulture)));
		string text3 = text2;
		if (text3.Length != 0)
		{
			return wktNode.Text() + ":" + text3;
		}
		return null;
	}
}
