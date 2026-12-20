using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;
using Terra.Flora;

namespace Terra.Plants;

public enum GardenKind
{
	/// <summary>The ground patch of a bed; it carries the outline and the whole recipe, so the bed can be redone or scheduled later.</summary>
	Bed,
	/// <summary>One plant of a bed (an instance of a shared block).</summary>
	Plant
}

/// <summary>What is stored on a garden object in the document so the work can be read back: for a bed the outline, the plant list and every setting; for a plant its species and size.</summary>
public sealed class GardenRecord
{
	public const int CurrentVersion = 1;

	public const string UserKeyKind = "Terra.Plants.Kind";

	public const string UserKeyData = "Terra.Plants.Data";

	public int Version = CurrentVersion;

	public GardenKind Kind;

	/// <summary>Identifier shared by a bed and the plants made with it.</summary>
	public string BedId = "";

	// bed
	public List<Vec2> Outer = new List<Vec2>();

	public List<List<Vec2>> Holes = new List<List<Vec2>>();

	/// <summary>All settings (the whole recipe) as the JSON of <see cref="PlantsSettings"/>.</summary>
	public string Settings = "";

	public double Latitude = double.NaN;

	public double Longitude = double.NaN;

	public string Climate = "";

	public int Hardiness;

	public string Region = "";

	public ulong Seed = 1;

	public string Date = "";

	// plant
	public string Species = "";

	public double Height;

	public double X;

	public double Y;

	public double Z;

	public double Rotation;

	public int Variant;

	public string BlockName = "";

	public static string KindText(GardenKind k)
	{
		return k == GardenKind.Bed ? "bed" : "plant";
	}

	public string ToJson()
	{
		using (MemoryStream ms = new MemoryStream())
		{
			using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
			{
				w.WriteStartObject();
				w.WriteNumber("version", Version);
				w.WriteString("kind", KindText(Kind));
				w.WriteString("bed", BedId);
				if (Kind == GardenKind.Bed)
				{
					WriteRing(w, "outer", Outer);
					w.WriteStartArray("holes");
					foreach (List<Vec2> h in Holes)
					{
						w.WriteStartArray();
						foreach (Vec2 p in h)
						{
							w.WriteNumberValue(Round(p.X));
							w.WriteNumberValue(Round(p.Y));
						}
						w.WriteEndArray();
					}
					w.WriteEndArray();
					w.WriteString("settings", Settings);
					if (FM.Finite(Latitude))
					{
						w.WriteNumber("lat", Round(Latitude));
					}
					if (FM.Finite(Longitude))
					{
						w.WriteNumber("lon", Round(Longitude));
					}
					w.WriteString("climate", Climate);
					w.WriteNumber("hardiness", Hardiness);
					w.WriteString("region", Region);
					w.WriteString("seed", Seed.ToString(CultureInfo.InvariantCulture));
					w.WriteString("date", Date);
				}
				else
				{
					w.WriteString("species", Species);
					w.WriteNumber("height", Round(Height));
					w.WriteNumber("x", Round(X));
					w.WriteNumber("y", Round(Y));
					w.WriteNumber("z", Round(Z));
					w.WriteNumber("rot", Round(Rotation));
					w.WriteNumber("variant", Variant);
					w.WriteString("block", BlockName);
				}
				w.WriteEndObject();
			}
			return Encoding.UTF8.GetString(ms.ToArray());
		}
	}

	private static double Round(double v)
	{
		return Math.Round(v, 6);
	}

	private static void WriteRing(Utf8JsonWriter w, string name, List<Vec2> ring)
	{
		w.WriteStartArray(name);
		foreach (Vec2 p in ring)
		{
			w.WriteNumberValue(Round(p.X));
			w.WriteNumberValue(Round(p.Y));
		}
		w.WriteEndArray();
	}

	private static List<Vec2> ReadRing(JsonElement e)
	{
		List<double> v = e.EnumerateArray().Select((JsonElement x) => x.GetDouble()).ToList();
		List<Vec2> ring = new List<Vec2>();
		for (int i = 0; i + 1 < v.Count; i += 2)
		{
			ring.Add(new Vec2(v[i], v[i + 1]));
		}
		return ring;
	}

	public static GardenRecord FromJson(string json)
	{
		GardenRecord r = new GardenRecord();
		using (JsonDocument doc = JsonDocument.Parse(json))
		{
			JsonElement root = doc.RootElement;
			r.Version = root.GetProperty("version").GetInt32();
			if (r.Version > CurrentVersion)
			{
				throw PlantsErrors.Of(PlantsMessages.NewerFormat(r.Version));
			}
			string kind = root.GetProperty("kind").GetString();
			if (kind != "bed" && kind != "plant")
			{
				throw PlantsErrors.Of(PlantsMessages.NotGarden());
			}
			r.Kind = kind == "bed" ? GardenKind.Bed : GardenKind.Plant;
			r.BedId = root.GetProperty("bed").GetString();
			if (r.Kind == GardenKind.Bed)
			{
				r.Outer = ReadRing(root.GetProperty("outer"));
				r.Holes = root.GetProperty("holes").EnumerateArray().Select((JsonElement h) => ReadRing(h)).ToList();
				r.Settings = root.GetProperty("settings").GetString();
				JsonElement t;
				r.Latitude = root.TryGetProperty("lat", out t) ? t.GetDouble() : double.NaN;
				r.Longitude = root.TryGetProperty("lon", out t) ? t.GetDouble() : double.NaN;
				r.Climate = root.GetProperty("climate").GetString();
				r.Hardiness = root.GetProperty("hardiness").GetInt32();
				r.Region = root.GetProperty("region").GetString();
				r.Seed = ulong.Parse(root.GetProperty("seed").GetString(), CultureInfo.InvariantCulture);
				r.Date = root.GetProperty("date").GetString();
			}
			else
			{
				r.Species = root.GetProperty("species").GetString();
				r.Height = root.GetProperty("height").GetDouble();
				r.X = root.GetProperty("x").GetDouble();
				r.Y = root.GetProperty("y").GetDouble();
				r.Z = root.GetProperty("z").GetDouble();
				r.Rotation = root.GetProperty("rot").GetDouble();
				r.Variant = root.GetProperty("variant").GetInt32();
				r.BlockName = root.GetProperty("block").GetString();
			}
		}
		return r;
	}

	/// <summary>The settings object of a bed record.</summary>
	public PlantsSettings ReadSettings()
	{
		return PlantsSettings.FromJson(Settings);
	}
}
