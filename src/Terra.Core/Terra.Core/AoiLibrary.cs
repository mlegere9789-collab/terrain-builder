using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terra.Core;

public static class AoiLibrary
{
	private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
	{
		Converters = { (JsonConverter)new JsonStringEnumConverter() },
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
	};

	public static IReadOnlyList<NamedAoi> List(Job job)
	{
		return job.DataOps.SavedAois.OrderBy<NamedAoi, string>((NamedAoi a) => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
	}

	public static NamedAoi? Find(Job job, string name)
	{
		string name2 = name;
		return job.DataOps.SavedAois.FirstOrDefault((NamedAoi a) => a.Name.Equals(name2.Trim(), StringComparison.OrdinalIgnoreCase));
	}

	public static Aoi Clone(Aoi a, string? name = null)
	{
		Aoi aoi = JsonSerializer.Deserialize<Aoi>(JsonSerializer.Serialize(a, Opts), Opts);
		if (name != null)
		{
			return Rename(aoi, name);
		}
		return aoi;
	}

	private static Aoi Rename(Aoi a, string name)
	{
		return new Aoi
		{
			Shape = a.Shape,
			XMin = a.XMin,
			YMin = a.YMin,
			XMax = a.XMax,
			YMax = a.YMax,
			PolygonXY = a.PolygonXY,
			CenterX = a.CenterX,
			CenterY = a.CenterY,
			Radius = a.Radius,
			Name = name
		};
	}

	public static NamedAoi Add(Job job, string name, Aoi aoi, string note = "", bool replace = false)
	{
		name = name?.Trim() ?? "";
		if (name.Length == 0)
		{
			throw new ArgumentException("an AOI needs a name");
		}
		NamedAoi namedAoi = Find(job, name);
		if (namedAoi != null && !replace)
		{
			throw new InvalidOperationException("An AOI named '" + namedAoi.Name + "' already exists; remove it or choose replace.");
		}
		if (namedAoi != null)
		{
			job.DataOps.SavedAois.Remove(namedAoi);
		}
		NamedAoi namedAoi2 = new NamedAoi
		{
			Name = name,
			Aoi = Clone(aoi, name),
			Note = note
		};
		job.DataOps.SavedAois.Add(namedAoi2);
		return namedAoi2;
	}

	public static bool Remove(Job job, string name)
	{
		NamedAoi namedAoi = Find(job, name);
		if (namedAoi != null)
		{
			return job.DataOps.SavedAois.Remove(namedAoi);
		}
		return false;
	}

	public static Aoi Recall(Job job, string name)
	{
		NamedAoi namedAoi = Find(job, name) ?? throw new KeyNotFoundException("No saved AOI named '" + name + "'. Saved: " + string.Join(", ", job.DataOps.SavedAois.Select((NamedAoi a) => a.Name)));
		job.Aoi = Clone(namedAoi.Aoi, namedAoi.Name);
		return job.Aoi;
	}

	public static NamedAoi SaveCurrent(Job job, string name, string note = "", bool replace = false)
	{
		return Add(job, name, job.Aoi ?? throw new InvalidOperationException("The job has no current area to save."), note, replace);
	}
}
