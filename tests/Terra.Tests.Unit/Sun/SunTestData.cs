using System;
using System.IO;
using System.Text.Json;

namespace Terra.Tests.Sun;

internal static class SunTestData
{
	public static JsonDocument Load(string name)
	{
		string p = Path.Combine(AppContext.BaseDirectory, "Sun", "Data", name);
		return JsonDocument.Parse(File.ReadAllText(p));
	}

	public static double D(this JsonElement e, string name) => e.GetProperty(name).GetDouble();
}
