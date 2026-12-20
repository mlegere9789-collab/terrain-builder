using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;

namespace Terra.Flora;

public enum FloraKind
{
	Tree,
	Lawn
}

/// <summary>What the Rhino shell has to do after an edit.</summary>
public enum EditEffect
{
	/// <summary>Nothing changed.</summary>
	None,
	/// <summary>Only position/rotation (and a scale inside the same block's tolerance): move the instance.</summary>
	Transform,
	/// <summary>A different block definition is needed (species, height class, season, detail ...): regenerate and swap.</summary>
	Block,
	/// <summary>Lawn: only colours change (stripes, season colours): recolour the mesh.</summary>
	Recolour,
	/// <summary>Lawn: the mesh must be rebuilt (outline, detail, ground).</summary>
	Rebuild,
	/// <summary>Lawn: only the care plan numbers change (mowing, irrigation); no geometry change.</summary>
	PlanOnly
}

/// <summary>The data stored in an object's user strings so TerrainFloraEdit can rebuild or change it later. Format version 1.</summary>
public sealed class FloraRecord
{
	public const int CurrentVersion = 1;

	public const string UserKeyKind = "Terra.Flora.Kind";

	public const string UserKeyData = "Terra.Flora.Data";

	public int Version = CurrentVersion;

	public FloraKind Kind;

	// tree
	public string Species = "quercus-robur";

	public double Height = 10;

	public ulong Seed = 1;

	public string Season = "auto";

	public string Date = "";

	public double Latitude = double.NaN;

	public string Detail = "medium";

	public double CrownScale = 1;

	public double Vigour = 1;

	public int Variants = 4;

	public double HeightTolerance = 5;

	public double X;

	public double Y;

	public double Z;

	public double Rotation;

	public string BlockName = "";

	// lawn
	public List<Vec2> Outer = new List<Vec2>();

	public List<List<Vec2>> Holes = new List<List<Vec2>>();

	public string Mix = "";

	public double MowHeight = 40;

	public string Irrigation = "none";

	public double IrrigationTarget = 0.8;

	public double StripeStrength = 0.5;

	public double StripeAngle = 0;

	public double StripeWidth = 1;

	public double MaxEdge = 1;

	public string Zone = "";

	public FloraRecord Clone()
	{
		string json = ToJson();
		return FromJson(json);
	}

	private static void WriteRing(Utf8JsonWriter w, string name, List<Vec2> ring)
	{
		w.WriteStartArray(name);
		foreach (Vec2 p in ring)
		{
			w.WriteStartArray();
			w.WriteNumberValue(p.X);
			w.WriteNumberValue(p.Y);
			w.WriteEndArray();
		}
		w.WriteEndArray();
	}

	public string ToJson()
	{
		using (MemoryStream ms = new MemoryStream())
		{
			using (Utf8JsonWriter w = new Utf8JsonWriter(ms))
			{
				w.WriteStartObject();
				w.WriteNumber("v", Version);
				w.WriteString("kind", Kind == FloraKind.Tree ? "tree" : "lawn");
				if (Kind == FloraKind.Tree)
				{
					w.WriteString("species", Species);
					w.WriteNumber("height", Height);
					w.WriteString("seed", Seed.ToString(CultureInfo.InvariantCulture));
					w.WriteString("season", Season);
					w.WriteString("date", Date);
					w.WriteNumber("lat", FM.Finite(Latitude) ? Latitude : 0.0);
					w.WriteBoolean("latSet", FM.Finite(Latitude));
					w.WriteString("detail", Detail);
					w.WriteNumber("crown", CrownScale);
					w.WriteNumber("vigour", Vigour);
					w.WriteNumber("variants", Variants);
					w.WriteNumber("tol", HeightTolerance);
					w.WriteNumber("x", X);
					w.WriteNumber("y", Y);
					w.WriteNumber("z", Z);
					w.WriteNumber("rot", Rotation);
					w.WriteString("block", BlockName);
				}
				else
				{
					WriteRing(w, "outer", Outer);
					w.WriteStartArray("holes");
					foreach (List<Vec2> h in Holes)
					{
						w.WriteStartArray();
						foreach (Vec2 p in h)
						{
							w.WriteStartArray();
							w.WriteNumberValue(p.X);
							w.WriteNumberValue(p.Y);
							w.WriteEndArray();
						}
						w.WriteEndArray();
					}
					w.WriteEndArray();
					w.WriteString("mix", Mix);
					w.WriteNumber("mow", MowHeight);
					w.WriteString("irrigation", Irrigation);
					w.WriteNumber("irrTarget", IrrigationTarget);
					w.WriteNumber("stripe", StripeStrength);
					w.WriteNumber("stripeAngle", StripeAngle);
					w.WriteNumber("stripeWidth", StripeWidth);
					w.WriteNumber("edge", MaxEdge);
					w.WriteString("zone", Zone);
					w.WriteString("season", Season);
					w.WriteString("date", Date);
					w.WriteNumber("lat", FM.Finite(Latitude) ? Latitude : 0.0);
					w.WriteBoolean("latSet", FM.Finite(Latitude));
					w.WriteString("seed", Seed.ToString(CultureInfo.InvariantCulture));
				}
				w.WriteEndObject();
			}
			return Encoding.UTF8.GetString(ms.ToArray());
		}
	}

	private static List<Vec2> ReadRing(JsonElement a)
	{
		List<Vec2> r = new List<Vec2>();
		foreach (JsonElement p in a.EnumerateArray())
		{
			r.Add(new Vec2(p[0].GetDouble(), p[1].GetDouble()));
		}
		return r;
	}

	/// <summary>Reads a record. Throws E1386 for text that is not a flora record and E1389 for a newer format.</summary>
	public static FloraRecord FromJson(string json)
	{
		try
		{
			using (JsonDocument doc = JsonDocument.Parse(json))
			{
				JsonElement e = doc.RootElement;
				int v = e.GetProperty("v").GetInt32();
				if (v > CurrentVersion)
				{
					throw FloraErrors.Of(FloraMessages.NewerFormat(v));
				}
				FloraRecord r = new FloraRecord();
				r.Version = v;
				string kind = e.GetProperty("kind").GetString();
				r.Kind = (kind == "tree") ? FloraKind.Tree : FloraKind.Lawn;
				if (kind != "tree" && kind != "lawn")
				{
					throw FloraErrors.Of(FloraMessages.NotFlora());
				}
				if (r.Kind == FloraKind.Tree)
				{
					r.Species = e.GetProperty("species").GetString();
					r.Height = e.GetProperty("height").GetDouble();
					r.Seed = ulong.Parse(e.GetProperty("seed").GetString(), CultureInfo.InvariantCulture);
					r.Season = e.GetProperty("season").GetString();
					r.Date = e.GetProperty("date").GetString();
					r.Latitude = e.GetProperty("latSet").GetBoolean() ? e.GetProperty("lat").GetDouble() : double.NaN;
					r.Detail = e.GetProperty("detail").GetString();
					r.CrownScale = e.GetProperty("crown").GetDouble();
					r.Vigour = e.GetProperty("vigour").GetDouble();
					r.Variants = e.GetProperty("variants").GetInt32();
					r.HeightTolerance = e.GetProperty("tol").GetDouble();
					r.X = e.GetProperty("x").GetDouble();
					r.Y = e.GetProperty("y").GetDouble();
					r.Z = e.GetProperty("z").GetDouble();
					r.Rotation = e.GetProperty("rot").GetDouble();
					r.BlockName = e.GetProperty("block").GetString();
				}
				else
				{
					r.Outer = ReadRing(e.GetProperty("outer"));
					r.Holes = e.GetProperty("holes").EnumerateArray().Select((JsonElement h) => ReadRing(h)).ToList();
					r.Mix = e.GetProperty("mix").GetString();
					r.MowHeight = e.GetProperty("mow").GetDouble();
					r.Irrigation = e.GetProperty("irrigation").GetString();
					r.IrrigationTarget = e.GetProperty("irrTarget").GetDouble();
					r.StripeStrength = e.GetProperty("stripe").GetDouble();
					r.StripeAngle = e.GetProperty("stripeAngle").GetDouble();
					r.StripeWidth = e.GetProperty("stripeWidth").GetDouble();
					r.MaxEdge = e.GetProperty("edge").GetDouble();
					r.Zone = e.GetProperty("zone").GetString();
					r.Season = e.GetProperty("season").GetString();
					r.Date = e.GetProperty("date").GetString();
					r.Latitude = e.GetProperty("latSet").GetBoolean() ? e.GetProperty("lat").GetDouble() : double.NaN;
					r.Seed = ulong.Parse(e.GetProperty("seed").GetString(), CultureInfo.InvariantCulture);
				}
				return r;
			}
		}
		catch (TerraException)
		{
			throw;
		}
		catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is FormatException || ex is ArgumentException || ex is OverflowException)
		{
			throw FloraErrors.Of(FloraMessages.NotFlora());
		}
	}

	/// <summary>Validates every field; throws the same TerraException messages as the dialogs.</summary>
	public void Validate()
	{
		if (Kind == FloraKind.Tree)
		{
			if (SpeciesLibrary.Find(Species) == null)
			{
				throw FloraErrors.Of(FloraMessages.UnknownSpecies(Species));
			}
			if (!(Height >= 0.5) || Height > 120 || !FM.Finite(Height))
			{
				throw FloraErrors.Of(FloraMessages.BadHeight(Height));
			}
			if (Array.IndexOf(FloraSettings.Seasons, Season) < 0 || Array.IndexOf(FloraSettings.Lods, Detail) < 0)
			{
				throw FloraErrors.Of(FloraMessages.BadSetting("Tree.Season", double.NaN, 0, 4));
			}
		}
		else
		{
			string why = Poly.Validate(Outer, Holes.Select((List<Vec2> h) => (IList<Vec2>)h).ToList());
			if (why != null)
			{
				throw FloraErrors.Of(FloraMessages.BadOutline(why));
			}
			if (Mix.Length > 0)
			{
				string bad = LawnMix.FromText(Mix).Validate();
				if (bad != null)
				{
					throw FloraErrors.Of(FloraMessages.BadMix(bad));
				}
			}
		}
	}
}

/// <summary>Works out what an edit changes, so only the needed part of the model is rebuilt.</summary>
public static class FloraEdit
{
	private static bool Same(double a, double b)
	{
		return Math.Abs(a - b) <= 1e-9 * Math.Max(1.0, Math.Max(Math.Abs(a), Math.Abs(b)));
	}

	private static bool SameLat(double a, double b)
	{
		return (double.IsNaN(a) && double.IsNaN(b)) || Same(a, b);
	}

	private static bool SameRing(List<Vec2> a, List<Vec2> b)
	{
		if (a.Count != b.Count)
		{
			return false;
		}
		for (int i = 0; i < a.Count; i++)
		{
			if (!Same(a[i].X, b[i].X) || !Same(a[i].Y, b[i].Y))
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>What has to be redone to go from the old record to the new one. Records must be of the same kind.</summary>
	public static EditEffect Classify(FloraRecord a, FloraRecord b)
	{
		if (a.Kind != b.Kind)
		{
			return (b.Kind == FloraKind.Tree) ? EditEffect.Block : EditEffect.Rebuild;
		}
		if (a.Kind == FloraKind.Tree)
		{
			double ratio = BlockPlanner.BucketRatio(b.HeightTolerance);
			bool sameBlockClass = a.Species == b.Species && a.Seed == b.Seed && a.Season == b.Season && a.Date == b.Date && a.Detail == b.Detail && Same(a.CrownScale, b.CrownScale) && Same(a.Vigour, b.Vigour) && a.Variants == b.Variants && Same(a.HeightTolerance, b.HeightTolerance) && SameLat(a.Latitude, b.Latitude);
			if (!sameBlockClass || BlockPlanner.BucketIndex(a.Height, ratio) != BlockPlanner.BucketIndex(b.Height, ratio))
			{
				return EditEffect.Block;
			}
			if (Same(a.Height, b.Height) && Same(a.X, b.X) && Same(a.Y, b.Y) && Same(a.Z, b.Z) && Same(a.Rotation, b.Rotation))
			{
				return EditEffect.None;
			}
			return EditEffect.Transform;
		}
		bool sameShape = SameRing(a.Outer, b.Outer) && a.Holes.Count == b.Holes.Count && Enumerable.Range(0, a.Holes.Count).All((int i) => SameRing(a.Holes[i], b.Holes[i])) && Same(a.MaxEdge, b.MaxEdge) && a.Seed == b.Seed;
		if (!sameShape)
		{
			return EditEffect.Rebuild;
		}
		bool sameColour = a.Mix == b.Mix && a.Season == b.Season && a.Date == b.Date && Same(a.StripeStrength, b.StripeStrength) && Same(a.StripeAngle, b.StripeAngle) && Same(a.StripeWidth, b.StripeWidth) && a.Irrigation == b.Irrigation && Same(a.IrrigationTarget, b.IrrigationTarget) && Same(a.MowHeight, b.MowHeight) && a.Zone == b.Zone;
		if (sameColour)
		{
			return EditEffect.None;
		}
		// stripes narrower than twice the edge need a finer mesh
		if (!Same(a.StripeWidth, b.StripeWidth) || (a.StripeStrength <= 0) != (b.StripeStrength <= 0))
		{
			return EditEffect.Rebuild;
		}
		bool colourChanged = a.Mix != b.Mix || a.Season != b.Season || a.Date != b.Date || !Same(a.StripeStrength, b.StripeStrength) || !Same(a.StripeAngle, b.StripeAngle) || a.Irrigation != b.Irrigation || !Same(a.IrrigationTarget, b.IrrigationTarget) || a.Zone != b.Zone;
		return colourChanged ? EditEffect.Recolour : EditEffect.PlanOnly;
	}

	public static LawnSpec ToSpec(FloraRecord r, Func<double, double, double> ground, double latitudeFallback, DateTime today)
	{
		FloraSettings s = new FloraSettings();
		LawnSpec l = new LawnSpec();
		l.Outer = r.Outer.ToList();
		l.Holes = r.Holes.Select((List<Vec2> h) => h.ToList()).ToList();
		l.Latitude = FM.Finite(r.Latitude) ? r.Latitude : latitudeFallback;
		l.Zone = r.Zone;
		l.Mix = r.Mix.Length == 0 ? LawnMix.DefaultFor(r.Zone.Length == 0 ? Koppen.FromLatitude(l.Latitude) : r.Zone) : LawnMix.FromText(r.Mix);
		l.Care.MowHeightMm = r.MowHeight;
		l.Care.IrrigationTarget = r.IrrigationTarget;
		l.Care.Irrigation = (IrrigationSystem)Enum.Parse(typeof(IrrigationSystem), r.Irrigation.Length == 0 ? "None" : char.ToUpperInvariant(r.Irrigation[0]) + r.Irrigation.Substring(1));
		l.StripeStrength = r.StripeStrength;
		l.StripeAngleDeg = r.StripeAngle;
		l.StripeWidth = r.StripeWidth;
		l.MaxEdge = r.MaxEdge;
		l.Seed = r.Seed;
		l.Ground = ground;
		l.Date = r.Date.Length > 0 ? DateTime.ParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture) : (r.Season == "auto" ? today : Seasons.RepresentativeDate((Season)Enum.Parse(typeof(Season), char.ToUpperInvariant(r.Season[0]) + r.Season.Substring(1)), l.Latitude, today.Year));
		return l;
	}

	public static TreeSpec ToSpec(FloraRecord r, double latitudeFallback, DateTime today)
	{
		TreeSpec t = new TreeSpec();
		t.SpeciesId = r.Species;
		t.Height = r.Height;
		t.Seed = r.Seed;
		t.Latitude = FM.Finite(r.Latitude) ? r.Latitude : latitudeFallback;
		t.Lod = (TreeLod)Array.IndexOf(FloraSettings.Lods, r.Detail);
		t.CrownScale = r.CrownScale;
		t.Vigour = r.Vigour;
		t.Date = r.Date.Length > 0 ? DateTime.ParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture) : (r.Season == "auto" ? today : Seasons.RepresentativeDate((Season)Enum.Parse(typeof(Season), char.ToUpperInvariant(r.Season[0]) + r.Season.Substring(1)), t.Latitude, today.Year));
		return t;
	}
}
