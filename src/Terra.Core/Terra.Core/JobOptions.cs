using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;

namespace Terra.Core;

public static class JobOptions
{
	private static readonly Lazy<IReadOnlyList<JobOption>> Table = new Lazy<IReadOnlyList<JobOption>>(Build);

	public static IReadOnlyList<JobOption> All => Table.Value;

	public static IEnumerable<string> Groups => All.Select((JobOption o) => o.Group).Distinct();

	public static JobOption? Find(string path)
	{
		string path2 = path;
		JobOption jobOption = All.FirstOrDefault((JobOption o) => o.Path.Equals(path2.Trim(), StringComparison.OrdinalIgnoreCase));
		if (jobOption == null)
		{
			if (All.Count((JobOption o) => o.Name.Equals(path2.Trim(), StringComparison.OrdinalIgnoreCase)) != 1)
			{
				return null;
			}
			jobOption = All.First((JobOption o) => o.Name.Equals(path2.Trim(), StringComparison.OrdinalIgnoreCase));
		}
		return jobOption;
	}

	private static bool IsSimple(Type t)
	{
		t = Nullable.GetUnderlyingType(t) ?? t;
		if (!t.IsPrimitive && !t.IsEnum && !(t == typeof(string)) && !(t == typeof(decimal)))
		{
			if (t.IsArray)
			{
				if (!t.GetElementType().IsPrimitive)
				{
					return t.GetElementType() == typeof(string);
				}
				return true;
			}
			return false;
		}
		return true;
	}

	private static bool IsRecord(Type t)
	{
		return t.GetMethod("<Clone>$", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null;
	}

	private static IReadOnlyList<JobOption> Build()
	{
		List<JobOption> res = new List<JobOption>();
		Walk(typeof(Job), "", new List<PropertyInfo>(), 0);
		return res;
		void Walk(Type t, string prefix, List<PropertyInfo> chain, int depth)
		{
			foreach (PropertyInfo item in from p in t.GetProperties(BindingFlags.Instance | BindingFlags.Public)
				orderby p.MetadataToken
				select p)
			{
				if (item.GetIndexParameters().Length == 0 && item.CanRead && !(item.SetMethod == null) && item.SetMethod.IsPublic && item.GetCustomAttribute<JsonIgnoreAttribute>() == null)
				{
					bool flag = depth == 0;
					if (flag)
					{
						bool flag2;
						switch (item.Name)
						{
						case "Schema":
						case "Plugin":
						case "Rhino":
							flag2 = true;
							break;
						default:
							flag2 = false;
							break;
						}
						flag = flag2;
					}
					if (!flag)
					{
						List<PropertyInfo> list = new List<PropertyInfo>(chain) { item };
						string text = ((prefix.Length == 0) ? item.Name : (prefix + "." + item.Name));
						if (IsSimple(item.PropertyType))
						{
							res.Add(new JobOption(text, list.ToArray()));
						}
						else
						{
							if (item.PropertyType.IsClass && !typeof(IEnumerable).IsAssignableFrom(item.PropertyType))
							{
								string? @namespace = item.PropertyType.Namespace;
								if (@namespace != null && @namespace.StartsWith("Terra") && depth < 3 && item.PropertyType != typeof(Aoi))
								{
									Walk(item.PropertyType, text, list, depth + 1);
									continue;
								}
							}
							if (IsRecord(item.PropertyType) && depth < 3)
							{
								Walk(item.PropertyType, text, list, depth + 1);
							}
							else if (item.PropertyType == typeof(List<string>))
							{
								res.Add(new JobOption(text, list.ToArray()));
							}
						}
					}
				}
			}
		}
	}

	public static string Format(object? v)
	{
		if (v != null)
		{
			if (!(v is bool))
			{
				if (!(v is double num))
				{
					if (!(v is float num2))
					{
						if (!(v is Array source))
						{
							if (v is List<string> values)
							{
								return string.Join(",", values);
							}
							return Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
						}
						return string.Join(",", source.Cast<object>().Select(Format));
					}
					return num2.ToString("R", CultureInfo.InvariantCulture);
				}
				return num.ToString("R", CultureInfo.InvariantCulture);
			}
			return ((bool)v) ? "true" : "false";
		}
		return "auto";
	}

	public static bool TryParse(Type type, string text, out object? value, out string error)
	{
		string text2 = text;
		error = "";
		value = null;
		text2 = text2.Trim();
		Type underlyingType = Nullable.GetUnderlyingType(type);
		if (underlyingType != null && (text2.Length == 0 || text2.Equals("auto", StringComparison.OrdinalIgnoreCase) || text2.Equals("none", StringComparison.OrdinalIgnoreCase) || text2.Equals("null", StringComparison.OrdinalIgnoreCase)))
		{
			return true;
		}
		Type type2 = underlyingType ?? type;
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		try
		{
			if (type2 == typeof(bool))
			{
				string text3 = text2.ToLowerInvariant();
				if (text3 != null)
				{
					switch (text3.Length)
					{
					case 1:
					{
						char c = text3[0];
						if ((uint)c <= 49u)
						{
							if (c != '0')
							{
								if (c != '1')
								{
									break;
								}
								goto IL_01f2;
							}
						}
						else if (c != 'n')
						{
							if (c != 'y')
							{
								break;
							}
							goto IL_01f2;
						}
						goto IL_0202;
					}
					case 3:
					{
						char c = text3[1];
						if ((uint)c <= 102u)
						{
							if (c == 'e')
							{
								if (!(text3 == "yes"))
								{
									break;
								}
								goto IL_01f2;
							}
							if (c != 'f' || !(text3 == "off"))
							{
								break;
							}
						}
						else
						{
							if (c != 'o')
							{
								if (c != 'u' || !(text3 == "oui"))
								{
									break;
								}
								goto IL_01f2;
							}
							if (!(text3 == "non"))
							{
								break;
							}
						}
						goto IL_0202;
					}
					case 2:
					{
						char c = text3[0];
						if (c != 'n')
						{
							if (c != 'o' || !(text3 == "on"))
							{
								break;
							}
							goto IL_01f2;
						}
						if (!(text3 == "no"))
						{
							break;
						}
						goto IL_0202;
					}
					case 4:
						if (!(text3 == "true"))
						{
							break;
						}
						goto IL_01f2;
					case 5:
						{
							if (!(text3 == "false"))
							{
								break;
							}
							goto IL_0202;
						}
						IL_01f2:
						value = true;
						return true;
						IL_0202:
						value = false;
						return true;
					}
				}
				error = "'" + text2 + "' is not yes/no (use true, false, yes, no, on or off).";
				return false;
			}
			if (type2.IsEnum)
			{
				if (Compat.EnumTryParse(type2, text2, ignoreCase: true, out object result) && Enum.GetNames(type2).Any((string n) => n.Equals(text2, StringComparison.OrdinalIgnoreCase)))
				{
					value = result;
					return true;
				}
				error = $"'{text2}' is not one of: {string.Join(", ", Enum.GetNames(type2))}.";
				return false;
			}
			if (type2 == typeof(string))
			{
				value = text2;
				return true;
			}
			if (type2 == typeof(double))
			{
				if (double.TryParse(text2.Replace(',', '.'), NumberStyles.Float, invariantCulture, out var result2) && Compat.IsFinite(result2))
				{
					value = result2;
					return true;
				}
				error = "'" + text2 + "' is not a number.";
				return false;
			}
			if (type2 == typeof(float))
			{
				if (float.TryParse(text2.Replace(',', '.'), NumberStyles.Float, invariantCulture, out var result3) && Compat.IsFinite(result3))
				{
					value = result3;
					return true;
				}
				error = "'" + text2 + "' is not a number.";
				return false;
			}
			if (type2 == typeof(int))
			{
				if (int.TryParse(text2, NumberStyles.Integer, invariantCulture, out var result4))
				{
					value = result4;
					return true;
				}
				error = "'" + text2 + "' is not a whole number.";
				return false;
			}
			if (type2 == typeof(long))
			{
				if (long.TryParse(text2, NumberStyles.Integer, invariantCulture, out var result5))
				{
					value = result5;
					return true;
				}
				error = "'" + text2 + "' is not a whole number.";
				return false;
			}
			if (type2.IsArray)
			{
				Type elementType = type2.GetElementType();
				if (text2.Equals("auto", StringComparison.OrdinalIgnoreCase))
				{
					text2 = "";
				}
				string[] array = ((text2.Length == 0) ? Array.Empty<string>() : Compat.SplitTrimmed(text2, new char[2] { ',', ';' }, removeEmpty: true));
				Array array2 = Array.CreateInstance(elementType, array.Length);
				for (int i = 0; i < array.Length; i++)
				{
					if (!TryParse(elementType, array[i], out object value2, out error))
					{
						return false;
					}
					array2.SetValue(value2, i);
				}
				value = array2;
				return true;
			}
			if (type2 == typeof(List<string>))
			{
				value = ((text2.Length == 0) ? new List<string>() : Compat.SplitTrimmed(text2, new char[2] { ',', ';' }, removeEmpty: true).ToList());
				return true;
			}
		}
		catch (Exception ex) when (((ex is FormatException || ex is OverflowException) ? 1 : 0) != 0)
		{
			error = ex.Message;
			return false;
		}
		error = "Setting type " + type2.Name + " is not supported.";
		return false;
	}

	public static bool TrySet(Job job, string path, string text, out string error)
	{
		JobOption jobOption = Find(path);
		if (jobOption == null)
		{
			error = "Unknown setting '" + path + "'. Use 'terra options' (or the Rhino command option list) to see all settings.";
			return false;
		}
		if (!TryParse(jobOption.Type, text, out object value, out error))
		{
			error = jobOption.Path + ": " + error;
			return false;
		}
		if (!OptionRanges.Check(jobOption.Path, value, out error))
		{
			error = jobOption.Path + ": " + error;
			return false;
		}
		SetChain(job, jobOption.Chain, 0, value);
		error = "";
		return true;
	}

	public static bool TryApply(Job job, IEnumerable<string> assignments, out string error)
	{
		foreach (string assignment in assignments)
		{
			int num = assignment.IndexOf('=');
			if (num <= 0)
			{
				error = "'" + assignment + "' must look like Setting=value.";
				return false;
			}
			string path = assignment.Substring(0, num);
			string text = assignment;
			int num2 = num + 1;
			if (!TrySet(job, path, text.Substring(num2, text.Length - num2), out error))
			{
				return false;
			}
		}
		error = "";
		return true;
	}

	private static object? SetChain(object obj, PropertyInfo[] chain, int i, object? val)
	{
		PropertyInfo propertyInfo = chain[i];
		if (i == chain.Length - 1)
		{
			object obj2 = (IsRecord(obj.GetType()) ? Clone(obj) : obj);
			propertyInfo.SetValue(obj2, val);
			return obj2;
		}
		object? obj3 = propertyInfo.GetValue(obj) ?? Activator.CreateInstance(propertyInfo.PropertyType);
		object obj4 = SetChain(obj3, chain, i + 1, val);
		if (obj3 == obj4 && propertyInfo.GetValue(obj) != null)
		{
			return obj;
		}
		object obj5 = (IsRecord(obj.GetType()) ? Clone(obj) : obj);
		propertyInfo.SetValue(obj5, obj4);
		return obj5;
	}

	private static object Clone(object o)
	{
		return o.GetType().GetMethod("<Clone>$", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(o, null);
	}

	public static string Describe(Job job)
	{
		StringBuilder stringBuilder = new StringBuilder();
		string text = null;
		foreach (JobOption item in All)
		{
			StringBuilder stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler;
			if (item.Group != text)
			{
				text = item.Group;
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder3 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(2, 1, stringBuilder2);
				handler.AppendLiteral("[");
				handler.AppendFormatted(text);
				handler.AppendLiteral("]");
				stringBuilder3.AppendLine(ref handler);
			}
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(10, 4, stringBuilder2);
			handler.AppendLiteral("  ");
			handler.AppendFormatted(item.Path);
			handler.AppendLiteral(" = ");
			handler.AppendFormatted(item.GetText(job));
			handler.AppendLiteral("   (");
			handler.AppendFormatted(item.TypeName);
			handler.AppendFormatted((item.Choices != null && item.Choices.Length > 2) ? (": " + string.Join("|", item.Choices)) : "");
			handler.AppendLiteral(")");
			stringBuilder4.AppendLine(ref handler);
		}
		return stringBuilder.ToString();
	}
}
