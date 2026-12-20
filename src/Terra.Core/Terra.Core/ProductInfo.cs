namespace Terra.Core;

/// <summary>The product name and version, read from the one place that sets them (the build properties), so About, Help, the self-test and the release notes cannot drift apart.</summary>
public static class ProductInfo
{
	public const string Name = "Terrain Builder";

	/// <summary>The version shown to people, for example 1.0.1 (the build properties' Version without any suffix such as -recovered).</summary>
	public static string Version => ProductVersion.Short;
}
