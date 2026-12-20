using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Terra.Core;

public static class JobMigration
{
	public const int Current = 1;

	public static string Migrate(string json, out int fromSchema)
	{
		try
		{
			return MigrateCore(json, out fromSchema);
		}
		catch (ArgumentException ex)
		{
			throw new JsonException("The job file repeats a setting: " + ex.Message, ex);
		}
	}

	private static string MigrateCore(string json, out int fromSchema)
	{
		JsonObject obj = (JsonNode.Parse(json) as JsonObject) ?? throw new JsonException("The job file is not a JSON object.");
		JsonNode jsonNode;
		int num = (fromSchema = ((obj.TryGetPropertyValue("Schema", out jsonNode) && jsonNode != null) ? jsonNode.GetValue<int>() : 0));
		if (num > 1)
		{
			throw new TerraException(new Msg("E180", Severity.Block, $"This job was saved by a newer version of the plug-in (job format {num}; this version reads up to {1}).", "", "Update the plug-in through Rhino's package manager, then open the job again."));
		}
		obj["Schema"] = 1;
		return obj.ToJsonString();
	}
}
