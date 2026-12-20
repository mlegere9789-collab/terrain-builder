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

	/// <summary>The product version (from the one source, Directory.Build.props, through the assembly).</summary>
	public static string BuildVersion => Terra.Core.ProductVersion.Short;

	public static TerraPlugin Instance { get; private set; } = null;


	public override PlugInLoadTime LoadTime => (PlugInLoadTime)1;

	public string? LastDownloadFolder { get; set; }

	public static string RuntimeDescription => $"{RuntimeInformation.FrameworkDescription} ({RhinoApp.ExeVersion}.{RhinoApp.ExeServiceRelease})";

	public IEnumerable<string> PresetNames => ((PlugIn)this).Settings.GetString("presets", "").Split('|', StringSplitOptions.RemoveEmptyEntries);

	public static LogLevel CurrentLogLevel { get; set; } = LogLevel.Information;


	/// <summary>The settings key of the language choice (auto, en or fr): TerrainSettings, Language.</summary>
	public const string LanguageSetting = "language";

	/// <summary>True when the plug-in speaks French: the stored choice, or Rhino's language when the choice is "auto" (the default).</summary>
	public static bool IsFrench
	{
		get
		{
			string stored = "";
			try
			{
				stored = Instance != null ? ((PlugIn)Instance).Settings.GetString(LanguageSetting, "") : "";
			}
			catch (Exception ex) when (ex is InvalidOperationException || ex is NullReferenceException)
			{
			}
			return LanguagePreference.IsFrench(stored, AppearanceSettings.LanguageIdentifier);
		}
	}

	/// <summary>Sets the language of the string table from <see cref="IsFrench"/>.</summary>
	public static void ApplyLanguage()
	{
		Terra.Core.Localization.French = IsFrench;
	}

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

	/// <summary>
	/// Loads the plug-in. The real work is in <see cref="Initialize"/>, a separate method, so that a library which Windows refuses to load (an App Control policy that allows
	/// only signed code is the likely reason) fails INSIDE the try block below and not while this method is being compiled. The message then says what happened and what to do,
	/// and a short report is written (AUD-2 B-1). This method and the diagnostic use only the base class library and RhinoCommon.
	/// </summary>
	protected override LoadReturnCode OnLoad(ref string errorMessage)
	{
		try
		{
			return Initialize();
		}
		catch (Exception ex) when (Terra.AppControl.LoadDiagnostic.IsLoadFailure(ex))
		{
			System.Reflection.Assembly me = typeof(TerraPlugin).Assembly;
			errorMessage = Terra.AppControl.LoadDiagnostic.Handle(Terra.AppControl.LoadDiagnostic.FolderOf(me), ex, AppearanceSettings.LanguageIdentifier == 1036, Terra.AppControl.LoadDiagnostic.VersionOf(me));
			return LoadReturnCode.ErrorShowDialog;
		}
	}

	/// <summary>The folder the plug-in was loaded from.</summary>
	public static string PluginFolder()
	{
		return Terra.AppControl.LoadDiagnostic.FolderOf(typeof(TerraPlugin).Assembly);
	}

	[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
	private LoadReturnCode Initialize()
	{
		ApplyLanguage();
		// the one gate in front of every request that is not the site report, place search or the language model: the stored Online data switch (off unless the user switched it on)
		Terra.Core.NetworkGate.SetOnlineDataSource(() => AnyPlaceSettings.OnlineData);
		Accessibility.FontScale = ((PlugIn)this).Settings.GetDouble("uiScale", 1.0);
		Terra.Core.ChoiceLists.Register(typeof(Terra.Materials.MaterialChoices).Assembly);
		Terra.Core.ChoiceLists.Register(typeof(Terra.AnyPlace.ProviderChoices).Assembly);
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
		StartupReport.WriteWhenUnsigned(PluginFolder(), Terra.Core.Localization.French);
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
