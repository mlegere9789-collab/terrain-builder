using System;
using System.Reflection;

namespace Terra.Core;

/// <summary>The product name and version, read from the one place that sets them (the build properties), so About, Help, the self-test and the release notes cannot drift apart.</summary>
public static class ProductInfo
{
	public const string Name = "Terrain Builder";

	/// <summary>The version shown to people, for example 1.0.1 (the build properties' Version without any suffix such as -recovered).</summary>
	public static string Version { get; } = Compute();

	private static string Compute()
	{
		Assembly asm = typeof(ProductInfo).Assembly;
		string text = null;
		object[] attrs = asm.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
		if (attrs.Length > 0)
		{
			text = ((AssemblyInformationalVersionAttribute)attrs[0]).InformationalVersion;
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			Version v = asm.GetName().Version;
			return (v != null) ? v.ToString(3) : "0.0.0";
		}
		int cut = text.IndexOfAny(new[] { '-', '+' });
		return (cut > 0) ? text.Substring(0, cut) : text;
	}
}
