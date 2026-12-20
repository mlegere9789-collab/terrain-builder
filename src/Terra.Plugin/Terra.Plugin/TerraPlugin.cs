using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Rhino;
using Rhino.ApplicationSettings;
using Rhino.PlugIns;
using Rhino.UI;
using Terra.Core;
using Terra.Pipeline;

namespace Terra.Plugin;

[Guid("20d2f1c0-0f13-4ff2-ae5a-2d995bd4f6e4")]
public sealed class TerraPlugin : PlugIn
{
	public const string PanelIconResource = "Terra.Panel.ico";

	public static string BuildVersion => ProductInfo.Version;

	public static TerraPlugin Instance { get; private set; } = null;


	public override PlugInLoadTime LoadTime => (PlugInLoadTime)1;

	public string? LastDownloadFolder { get; set; }

	public static string RuntimeDescription => $"{RuntimeInformation.FrameworkDescription} ({RhinoApp.ExeVersion}.{RhinoApp.ExeServiceRelease})";

	public IEnumerable<string> PresetNames => ((PlugIn)this).Settings.GetString("presets", "").Split('|', StringSplitOptions.RemoveEmptyEntries);

	public static LogLevel CurrentLogLevel { get; set; } = LogLevel.Information;


	public static bool LogRedact
	{
		get
		{
			return RollingLog.Default.RedactPaths;
		}
		set
		{
			RollingLog.Default.RedactPaths = value;
		}
	}

	public TerraPlugin()
	{
		Instance = this;
	}

	protected override LoadReturnCode OnLoad(ref string errorMessage)
	{
		Terra.Core.Localization.French = AppearanceSettings.LanguageIdentifier == 1036;
		// the one gate in front of every request that is not the site report, place search or the language model: the stored Online data switch (off unless the user switched it on)
		Terra.Core.NetworkGate.SetOnlineDataSource(() => AnyPlaceSettings.OnlineData);
		Accessibility.FontScale = ((PlugIn)this).Settings.GetDouble("uiScale", 1.0);
		try
		{
			string @string = ((PlugIn)this).Settings.GetString("machineSpeed", "");
			if (@string.Length > 0)
			{
				MachineSpeed.Use(JsonSerializer.Deserialize<MachineSpeed>(@string));
			}
		}
		catch (JsonException)
		{
		}
		LogRedact = ((PlugIn)this).Settings.GetBool("logRedact", false);
		CurrentLogLevel = (LogLevel)Compat.Clamp(((PlugIn)this).Settings.GetInteger("logLevel", 2), 0, 3);
		RegisterPanel();
		return (LoadReturnCode)1;
	}

	private void RegisterPanel()
	{
		try
		{
			string text = (Terra.Core.Localization.French ? Terra.Core.Localization.Table("fr")["panel.title"] : Terra.Core.Localization.Table("en")["panel.title"]);
			Panels.RegisterPanel((PlugIn)(object)this, typeof(TerrainPanelView), text, typeof(TerraPlugin).Assembly, "Terra.Panel.ico", (PanelType)1);
		}
		catch (Exception ex)
		{
			Log("the Terrain Builder panel could not be registered: " + ex.Message);
		}
	}

	public Job LoadDefaults()
	{
		string @string = ((PlugIn)this).Settings.GetString("defaults", "");
		if (@string.Length == 0)
		{
			return new Job();
		}
		try
		{
			return Job.FromJson(@string);
		}
		catch (Exception ex) when (((ex is JsonException || ex is TerraException) ? 1 : 0) != 0)
		{
			return new Job();
		}
	}

	public void SaveDefaults(Job j)
	{
		Job job = Job.FromJson(j.ToJson());
		job.Sources.Clear();
		job.Images.Clear();
		job.AcknowledgeAllWarnings = false;
		job.Acknowledged.Clear();
		job.ExpectedHashes = null;
		job.Document.AoiCurveId = "";
		((PlugIn)this).Settings.SetString("defaults", job.ToJson());
	}

	public void SavePreset(string name, Job j)
	{
		string name2 = name;
		name2 = name2.Replace("|", "-").Replace("\n", " ").Trim();
		IEnumerable<string> values = PresetNames.Where((string n) => n != name2).Append(name2);
		((PlugIn)this).Settings.SetString("presets", string.Join("|", values));
		((PlugIn)this).Settings.SetString("preset." + name2, j.ToJson());
	}

	public Job? LoadPreset(string name)
	{
		string @string = ((PlugIn)this).Settings.GetString("preset." + name, "");
		if (@string.Length != 0)
		{
			return Job.FromJson(@string);
		}
		return null;
	}

	public static void Log(string line, bool redact = false, LogLevel level = LogLevel.Error)
	{
		RollingLog.Default.Level = CurrentLogLevel;
		RollingLog.Default.Write(line, level, redact ? new bool?(true) : null);
	}
}
