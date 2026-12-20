using System;
using System.Reflection;

namespace Terra.Core;

/// <summary>
/// The one source of the product version: the informational version of the Terra.Core assembly, which the build takes from Directory.Build.props (the same number the package carries).
/// Every place that prints or stamps a version reads it here. "1.0.1-recovered" is the full text, "1.0.1" the short one.
/// </summary>
public static class ProductVersion
{
	/// <summary>For example "1.0.1-recovered".</summary>
	public static string Full { get; } = Read();

	/// <summary>For example "1.0.1": the number before any suffix.</summary>
	public static string Short { get; } = ShortOf(Full);

	public static string ShortOf(string full)
	{
		if (string.IsNullOrEmpty(full))
		{
			return "0.0.0";
		}
		int cut = full.IndexOfAny(new[] { '-', '+', ' ' });
		return cut > 0 ? full.Substring(0, cut) : full;
	}

	private static string Read()
	{
		try
		{
			object[] attrs = typeof(ProductVersion).Assembly.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
			if (attrs.Length > 0)
			{
				string v = ((AssemblyInformationalVersionAttribute)attrs[0]).InformationalVersion;
				if (!string.IsNullOrEmpty(v))
				{
					return v;
				}
			}
			Version fallback = typeof(ProductVersion).Assembly.GetName().Version;
			return fallback == null ? "0.0.0" : fallback.ToString(3);
		}
		catch (Exception ex) when (ex is TypeLoadException || ex is InvalidOperationException || ex is System.IO.FileLoadException)
		{
			return "0.0.0";
		}
	}
}
