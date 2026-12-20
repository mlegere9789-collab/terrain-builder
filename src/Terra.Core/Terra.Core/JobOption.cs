using System;
using System.Reflection;

namespace Terra.Core;

public sealed class JobOption
{
	public string Path { get; }

	public string Group
	{
		get
		{
			if (!Path.Contains('.'))
			{
				return "Job";
			}
			return Path.Substring(0, Path.LastIndexOf('.'));
		}
	}

	public string Name
	{
		get
		{
			if (!Path.Contains('.'))
			{
				return Path;
			}
			string path = Path;
			int num = Path.LastIndexOf('.') + 1;
			return path.Substring(num, path.Length - num);
		}
	}

	public Type Type { get; }

	public string TypeName { get; }

	public string[]? Choices { get; }

	internal PropertyInfo[] Chain { get; }

	internal JobOption(string path, PropertyInfo[] chain)
	{
		Path = path;
		Chain = chain;
		Type type = (Type = chain[^1].PropertyType);
		Type type2 = Nullable.GetUnderlyingType(type) ?? type;
		if (type2.IsEnum)
		{
			Choices = Enum.GetNames(type2);
			TypeName = "choice";
		}
		else if (type2 == typeof(bool))
		{
			Choices = new string[2] { "true", "false" };
			TypeName = "yes/no";
		}
		else if (type2 == typeof(string))
		{
			TypeName = "text";
		}
		else if (type2 == typeof(double) || type2 == typeof(float))
		{
			TypeName = "number";
		}
		else if (type2 == typeof(int) || type2 == typeof(long))
		{
			TypeName = "integer";
		}
		else if (type2.IsArray)
		{
			TypeName = "list of numbers or text separated by commas";
		}
		else
		{
			TypeName = type2.Name;
		}
	}

	public object? Get(Job job)
	{
		object obj = job;
		PropertyInfo[] chain = Chain;
		foreach (PropertyInfo propertyInfo in chain)
		{
			if (obj == null)
			{
				return null;
			}
			object obj2 = propertyInfo.GetValue(obj);
			if (obj2 == null && propertyInfo != Chain[^1] && propertyInfo.PropertyType.GetConstructor(System.Type.EmptyTypes) != null)
			{
				obj2 = Activator.CreateInstance(propertyInfo.PropertyType);
			}
			obj = obj2;
		}
		return obj;
	}

	public string GetText(Job job)
	{
		return JobOptions.Format(Get(job));
	}
}
