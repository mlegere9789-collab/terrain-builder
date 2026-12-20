using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Verify;

public sealed record MachineProfile(string Name, MachineKind Kind, double BuildX, double BuildY, double BuildZ, double MinWall, double MaxOverhangDeg, double MinFeature, double LayerHeight, string Notes = "")
{
	public bool MillsFromTop => Kind == MachineKind.CncRouter;

	public bool Sheets => Kind == MachineKind.LaserCutter;

	public static readonly IReadOnlyList<MachineProfile> Presets = new MachineProfile[7]
	{
		new MachineProfile("Prusa MK4", MachineKind.FdmPrinter, 250.0, 210.0, 220.0, 0.8, 45.0, 0.4, 0.2, "0.4 mm nozzle, two perimeters make a 0.8 mm wall"),
		new MachineProfile("Bambu Lab X1", MachineKind.FdmPrinter, 256.0, 256.0, 256.0, 0.84, 45.0, 0.42, 0.2, "0.4 mm nozzle (0.42 mm line width)"),
		new MachineProfile("Creality Ender-3", MachineKind.FdmPrinter, 220.0, 220.0, 250.0, 0.8, 45.0, 0.4, 0.2, "0.4 mm nozzle"),
		new MachineProfile("Ultimaker S5", MachineKind.FdmPrinter, 330.0, 240.0, 300.0, 0.8, 45.0, 0.4, 0.15, "0.4 mm nozzle"),
		new MachineProfile("Formlabs Form 3 (resin)", MachineKind.ResinPrinter, 145.0, 145.0, 185.0, 0.4, 30.0, 0.15, 0.05, "walls under 0.4 mm are fragile; supports under flat overhangs"),
		new MachineProfile("CNC router 3-axis (3 mm end mill)", MachineKind.CncRouter, 600.0, 400.0, 100.0, 3.0, 90.0, 3.0, 0.0, "tool diameter 3 mm: no gap narrower than 3 mm, no undercut"),
		new MachineProfile("Laser cutter, 3 mm sheets", MachineKind.LaserCutter, 600.0, 400.0, 300.0, 1.5, 90.0, 1.0, 3.0, "sheet thickness 3 mm, kerf about 0.2 mm; layer height is the sheet thickness")
	};

	public static MachineProfile? Find(string name)
	{
		string name2 = name;
		return Presets.FirstOrDefault((MachineProfile p) => string.Equals(p.Name, name2, StringComparison.OrdinalIgnoreCase) || p.Name.StartsWith(name2, StringComparison.OrdinalIgnoreCase));
	}

	public void Validate()
	{
		if (string.IsNullOrWhiteSpace(Name))
		{
			Bad("a name is required");
		}
		if (!(BuildX > 0.0) || !(BuildY > 0.0) || !(BuildZ > 0.0) || !Compat.IsFinite(BuildX + BuildY + BuildZ))
		{
			Bad($"build volume {BuildX} x {BuildY} x {BuildZ} mm must be positive");
		}
		if (!(MinWall > 0.0) || !Compat.IsFinite(MinWall))
		{
			Bad($"minimum wall {MinWall} mm must be positive");
		}
		if (!(MinFeature > 0.0) || !Compat.IsFinite(MinFeature))
		{
			Bad($"minimum feature {MinFeature} mm must be positive");
		}
		if (!(MaxOverhangDeg > 0.0) || !(MaxOverhangDeg <= 90.0))
		{
			Bad($"maximum overhang {MaxOverhangDeg} degrees must be above 0 and at most 90");
		}
		if (!(LayerHeight >= 0.0) || !Compat.IsFinite(LayerHeight))
		{
			Bad($"layer height {LayerHeight} mm must not be negative");
		}
		if (MinFeature > MinWall + 1E-12)
		{
			Bad($"the minimum feature ({MinFeature} mm) cannot exceed the minimum wall ({MinWall} mm)");
		}
		static void Bad(string what)
		{
			throw new TerraException(SolidMessages.E787(what));
		}
	}

	public static MachineProfile FromJson(string json)
	{
		try
		{
			MachineProfile? obj = JsonSerializer.Deserialize<MachineProfile>(json, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true,
				Converters = { (JsonConverter)new JsonStringEnumConverter() }
			}) ?? throw new TerraException(SolidMessages.E787("empty profile"));
			obj.Validate();
			return obj;
		}
		catch (JsonException ex)
		{
			throw new TerraException(SolidMessages.E787("not valid JSON: " + ex.Message));
		}
	}

	public string ToJson()
	{
		return JsonSerializer.Serialize(this, new JsonSerializerOptions
		{
			WriteIndented = true,
			Converters = { (JsonConverter)new JsonStringEnumConverter() }
		});
	}

	public static MachineProfile? FromOptions(PrinterOptions o)
	{
		if (string.IsNullOrWhiteSpace(o.Profile))
		{
			return null;
		}
		if (o.Profile.Equals("custom", StringComparison.OrdinalIgnoreCase))
		{
			return FromJson(o.CustomProfileJson);
		}
		return Find(o.Profile) ?? throw new TerraException(SolidMessages.E787("no preset named '" + o.Profile + "'. Presets: " + string.Join(", ", Presets.Select((MachineProfile p) => p.Name))));
	}

	[CompilerGenerated]
	private MachineProfile(MachineProfile original)
	{
		Name = original.Name;
		Kind = original.Kind;
		BuildX = original.BuildX;
		BuildY = original.BuildY;
		BuildZ = original.BuildZ;
		MinWall = original.MinWall;
		MaxOverhangDeg = original.MaxOverhangDeg;
		MinFeature = original.MinFeature;
		LayerHeight = original.LayerHeight;
		Notes = original.Notes;
	}
}
