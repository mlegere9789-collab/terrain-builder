using System.Text.Json;
using Terra.Core;

namespace Terra.Style;

public static class Presets
{
	public static string Save(StyleOptions o)
	{
		return JsonSerializer.Serialize(o, new JsonSerializerOptions
		{
			WriteIndented = true
		});
	}

	public static StyleOptions Load(string json)
	{
		return JsonSerializer.Deserialize<StyleOptions>(json) ?? new StyleOptions();
	}
}
