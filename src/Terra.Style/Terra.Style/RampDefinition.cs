using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Style;

public sealed class RampDefinition
{
	public const int SchemaVersion = 1;

	public const int MaxStops = 256;

	public const int MaxJsonBytes = 65536;

	private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
	{
		WriteIndented = true,
		Converters = { (JsonConverter)new JsonStringEnumConverter() },
		NumberHandling = JsonNumberHandling.Strict,
		MaxDepth = 8
	};

	[JsonPropertyName("schema")]
	public int Schema { get; init; } = 1;


	[JsonPropertyName("name")]
	public string Name { get; init; } = "Custom";


	[JsonPropertyName("interpolation")]
	public RampInterpolation Interpolation { get; init; } = RampInterpolation.Oklab;


	[JsonPropertyName("mode")]
	public RampPositionMode Mode { get; init; }

	[JsonPropertyName("stops")]
	public List<RampStopDef> Stops { get; init; } = new List<RampStopDef>();


	public RampDefinition()
	{
	}

	public RampDefinition(string name, RampPositionMode mode, RampInterpolation interp, IEnumerable<RampStopDef> stops)
	{
		Name = name;
		Mode = mode;
		Interpolation = interp;
		Stops = Sorted(stops);
	}

	private static List<RampStopDef> Sorted(IEnumerable<RampStopDef> s)
	{
		return (from t in s.Select((RampStopDef x, int i) => (x: x, i: i))
			orderby t.x.At, t.i
			select t.x).ToList();
	}

	public static bool TryParseColor(string? s, out Rgb c)
	{
		c = default(Rgb);
		if (string.IsNullOrEmpty(s) || s[0] != '#')
		{
			return false;
		}
		string text = s.Substring(1, s.Length - 1);
		if (text.Length == 3)
		{
			text = string.Concat(text.Select((char ch) => new string(ch, 2)));
		}
		if (text.Length != 6)
		{
			return false;
		}
		if (!byte.TryParse(text.Substring(0, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var result))
		{
			return false;
		}
		if (!byte.TryParse(text.Substring(2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var result2))
		{
			return false;
		}
		if (!byte.TryParse(text.Substring(4, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var result3))
		{
			return false;
		}
		c = new Rgb(result, result2, result3);
		return true;
	}

	public RampValidation Validate()
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		if (Schema != 1)
		{
			list.Add($"schema {Schema} is not supported (this version reads schema {1})");
		}
		if (string.IsNullOrWhiteSpace(Name) || Name.Length > 80)
		{
			list.Add("the name must be 1 to 80 characters");
		}
		if (!Compat.EnumIsDefined(Interpolation))
		{
			list.Add("unknown interpolation space");
		}
		if (!Compat.EnumIsDefined(Mode))
		{
			list.Add("unknown position mode");
		}
		if (Stops == null || Stops.Count < 2)
		{
			list.Add("a ramp needs at least two stops");
		}
		else
		{
			if (Stops.Count > 256)
			{
				list.Add($"at most {256} stops");
			}
			for (int i = 0; i < Stops.Count; i++)
			{
				RampStopDef rampStopDef = Stops[i];
				if (!Compat.IsFinite(rampStopDef.At))
				{
					list.Add($"stop {i + 1}: elevation is not a finite number");
				}
				if (!TryParseColor(rampStopDef.Color, out var _))
				{
					list.Add($"stop {i + 1}: colour '{rampStopDef.Color}' is not #RGB or #RRGGBB");
				}
				if (rampStopDef.Label != null && rampStopDef.Label.Length > 80)
				{
					list.Add($"stop {i + 1}: label longer than 80 characters");
				}
				if (Mode == RampPositionMode.Relative && Compat.IsFinite(rampStopDef.At) && (rampStopDef.At < 0.0 || rampStopDef.At > 1.0))
				{
					list.Add($"stop {i + 1}: a relative position must be between 0 and 1");
				}
			}
			for (int j = 1; j < Stops.Count; j++)
			{
				if (Stops[j].At < Stops[j - 1].At)
				{
					list.Add($"stops {j} and {j + 1} are out of order");
				}
				if (j >= 2 && Stops[j].At == Stops[j - 1].At && Stops[j - 1].At == Stops[j - 2].At)
				{
					list.Add($"stops {j - 1}, {j} and {j + 1} share one elevation (at most two make a hard step)");
				}
			}
			if (Stops.Count >= 2)
			{
				double at = Stops[0].At;
				List<RampStopDef> stops = Stops;
				if (at == stops[stops.Count - 1].At)
				{
					list.Add("all stops are at the same elevation");
				}
			}
			for (int k = 1; k < Stops.Count; k++)
			{
				if (Stops[k].At == Stops[k - 1].At && Stops[k].Color == Stops[k - 1].Color)
				{
					list2.Add($"stops {k} and {k + 1} are identical");
				}
			}
		}
		return new RampValidation(list, list2);
	}

	public void ThrowIfInvalid()
	{
		RampValidation rampValidation = Validate();
		if (!rampValidation.IsValid)
		{
			throw new TerraException(StyleMessages.E701(string.Join("; ", rampValidation.Errors)));
		}
	}

	public string ToJson()
	{
		return JsonSerializer.Serialize(this, Opts);
	}

	public static RampDefinition FromJson(string json)
	{
		if (json == null || Encoding.UTF8.GetByteCount(json) > 65536)
		{
			throw new TerraException(StyleMessages.E701($"larger than {64} KB"));
		}
		RampDefinition rampDefinition;
		try
		{
			rampDefinition = JsonSerializer.Deserialize<RampDefinition>(json, Opts);
		}
		catch (Exception ex) when (((ex is JsonException || ex is NotSupportedException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			throw new TerraException(StyleMessages.E701("not valid ramp JSON: " + ex.Message));
		}
		if (rampDefinition == null)
		{
			throw new TerraException(StyleMessages.E701("empty document"));
		}
		rampDefinition.ThrowIfInvalid();
		return new RampDefinition(rampDefinition.Name, rampDefinition.Mode, rampDefinition.Interpolation, rampDefinition.Stops)
		{
			Schema = rampDefinition.Schema
		};
	}

	public RampDefinition WithName(string name)
	{
		return Copy(name);
	}

	public RampDefinition WithInterpolation(RampInterpolation i)
	{
		return Copy(null, i);
	}

	public RampDefinition WithStop(double at, string color)
	{
		List<RampStopDef> list = Stops.Where((RampStopDef s) => s.At != at).ToList();
		list.Add(new RampStopDef(at, color));
		List<RampStopDef> stops = list;
		return Copy(null, null, null, stops);
	}

	public RampDefinition WithHardStep(double at, string below, string above)
	{
		List<RampStopDef> list = Stops.Where((RampStopDef s) => s.At != at).ToList();
		list.Add(new RampStopDef(at, below));
		list.Add(new RampStopDef(at, above));
		List<RampStopDef> stops = list;
		return Copy(null, null, null, stops);
	}

	public RampDefinition WithSampledStop(double at, double zmin = 0.0, double zmax = 1.0)
	{
		return WithStop(at, ToRamp(zmin, zmax).At((Mode == RampPositionMode.Relative) ? (zmin + at * (zmax - zmin)) : at).Hex);
	}

	public RampDefinition RemoveStop(int index)
	{
		if (index < 0 || index >= Stops.Count)
		{
			throw new ArgumentOutOfRangeException("index");
		}
		List<RampStopDef> list = Stops.ToList();
		list.RemoveAt(index);
		List<RampStopDef> stops = list;
		return Copy(null, null, null, stops);
	}

	public RampDefinition MoveStop(int index, double newAt)
	{
		if (index < 0 || index >= Stops.Count)
		{
			throw new ArgumentOutOfRangeException("index");
		}
		List<RampStopDef> list = Stops.ToList();
		list[index] = list[index]with
		{
			At = newAt
		};
		List<RampStopDef> stops = list;
		return Copy(null, null, null, stops);
	}

	public RampDefinition SetColor(int index, string color)
	{
		if (index < 0 || index >= Stops.Count)
		{
			throw new ArgumentOutOfRangeException("index");
		}
		List<RampStopDef> list = Stops.ToList();
		list[index] = list[index]with
		{
			Color = color
		};
		List<RampStopDef> stops = list;
		return Copy(null, null, null, stops);
	}

	public RampDefinition Reverse()
	{
		double lo = Stops[0].At;
		List<RampStopDef> stops = Stops;
		double hi = stops[stops.Count - 1].At;
		List<RampStopDef> stops2 = Stops.Select((RampStopDef s) => s with
		{
			At = lo + hi - s.At
		}).Reverse().ToList();
		return Copy(null, null, null, stops2);
	}

	public RampDefinition Rescale(double newMin, double newMax)
	{
		double lo = Stops[0].At;
		List<RampStopDef> stops = Stops;
		double hi = stops[stops.Count - 1].At;
		if (hi == lo)
		{
			throw new TerraException(StyleMessages.E701("zero-width ramp"));
		}
		List<RampStopDef> stops2 = Stops.Select((RampStopDef s) => s with
		{
			At = newMin + (s.At - lo) / (hi - lo) * (newMax - newMin)
		}).ToList();
		return Copy(null, null, null, stops2);
	}

	public RampDefinition ToRelative(double zmin, double zmax)
	{
		if (Mode == RampPositionMode.Relative)
		{
			return this;
		}
		if (!(zmax > zmin))
		{
			throw new TerraException(StyleMessages.E701("empty elevation range"));
		}
		RampPositionMode? mode = RampPositionMode.Relative;
		List<RampStopDef> stops = Stops.Select((RampStopDef s) => s with
		{
			At = (s.At - zmin) / (zmax - zmin)
		}).ToList();
		return Copy(null, null, mode, stops);
	}

	public RampDefinition Resolve(double zmin, double zmax)
	{
		if (Mode != 0)
		{
			RampPositionMode? mode = RampPositionMode.Absolute;
			List<RampStopDef> stops = Stops.Select((RampStopDef s) => s with
			{
				At = zmin + s.At * (zmax - zmin)
			}).ToList();
			return Copy(null, null, mode, stops);
		}
		return this;
	}

	private RampDefinition Copy(string? Name = null, RampInterpolation? Interp = null, RampPositionMode? Mode = null, List<RampStopDef>? Stops = null)
	{
		return new RampDefinition(Name ?? this.Name, Mode ?? this.Mode, Interp ?? Interpolation, Stops ?? this.Stops)
		{
			Schema = Schema
		};
	}

	public PerceptualRamp ToRamp(double zmin = 0.0, double zmax = 1.0)
	{
		ThrowIfInvalid();
		RampDefinition rampDefinition = Resolve(zmin, zmax);
		return new PerceptualRamp(rampDefinition.Name, rampDefinition.Interpolation, rampDefinition.Stops.Select(delegate(RampStopDef s)
		{
			TryParseColor(s.Color, out var c);
			return new RampStop(s.At, c);
		}));
	}

	public static RampDefinition FromColorRamp(ColorRamp r, RampInterpolation interp = RampInterpolation.Rgb)
	{
		return new RampDefinition(r.Name, RampPositionMode.Absolute, interp, r.Stops.Select((RampStop s) => new RampStopDef(s.Elevation, s.Color.Hex)));
	}
}
