using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Materials;

/// <summary>Everything that decides how a sky looks. Presets of the sky set are named SkySpecs; the Sun module can build one from a place and a time.</summary>
public sealed class SkySpec
{
	public string Id { get; set; } = "custom";

	public string NameEn { get; set; } = "Custom sky";

	public string NameFr { get; set; } = "Ciel personnalisé";

	/// <summary>Height of the sun above the horizon in degrees; negative below the horizon (twilight and night).</summary>
	public double SunElevationDeg { get; set; } = 45.0;

	/// <summary>Direction of the sun in degrees clockwise from north.</summary>
	public double SunAzimuthDeg { get; set; } = 180.0;

	/// <summary>Atmospheric turbidity, 2 (very clean) to 10 (hazy).</summary>
	public double Turbidity { get; set; } = 2.5;

	/// <summary>0 = cloudless, 1 = completely overcast.</summary>
	public double CloudCover { get; set; }

	/// <summary>Reflectance of the ground below the horizon, 0..1.</summary>
	public double GroundAlbedo { get; set; } = 0.25;

	/// <summary>Multiplier applied to all radiance.</summary>
	public double Exposure { get; set; } = 1.0;

	/// <summary>Seed of the cloud pattern.</summary>
	public int Seed { get; set; } = 1;

	/// <summary>Render the moon instead of the sun (very dim, bluish).</summary>
	public bool Moon { get; set; }

	public string[] KeywordsEn { get; set; } = new string[0];

	public string[] KeywordsFr { get; set; } = new string[0];

	public string Name(bool french)
	{
		return french ? NameFr : NameEn;
	}

	public SkySpec Clone()
	{
		return (SkySpec)MemberwiseClone();
	}

	/// <summary>A copy with every value inside its safe range.</summary>
	public SkySpec Sanitised()
	{
		SkySpec s = Clone();
		s.SunElevationDeg = Mx.Finite(SunElevationDeg) ? Mx.Clamp(SunElevationDeg, -90.0, 90.0) : 45.0;
		s.SunAzimuthDeg = Mx.Finite(SunAzimuthDeg) ? SunAzimuthDeg - 360.0 * Math.Floor(SunAzimuthDeg / 360.0) : 180.0;
		s.Turbidity = Mx.Finite(Turbidity) ? Mx.Clamp(Turbidity, 1.7, 10.0) : 2.5;
		s.CloudCover = Mx.Finite(CloudCover) ? Mx.Sat(CloudCover) : 0.0;
		s.GroundAlbedo = Mx.Finite(GroundAlbedo) ? Mx.Sat(GroundAlbedo) : 0.25;
		s.Exposure = Mx.Finite(Exposure) ? Mx.Clamp(Exposure, 0.01, 50.0) : 1.0;
		return s;
	}
}

/// <summary>The sky set: ready-made skies, generated on demand (no download, CC0 by construction).</summary>
public static class SkyLibrary
{
	private static readonly Lazy<IReadOnlyList<SkySpec>> Table = new Lazy<IReadOnlyList<SkySpec>>(Build);

	public static IReadOnlyList<SkySpec> All
	{
		get
		{
			return Table.Value;
		}
	}

	public static SkySpec Find(string id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return null;
		}
		string t = id.Trim().ToLowerInvariant();
		return All.FirstOrDefault(s => s.Id == t);
	}

	public static SkySpec Get(string id)
	{
		SkySpec s = Find(id);
		if (s == null)
		{
			throw new KeyNotFoundException("No sky with the id '" + id + "'.");
		}
		return s;
	}

	private static SkySpec S(string id, string en, string fr, double elev, double az, double turb, double cloud, double albedo, double exposure, string kwEn, string kwFr, bool moon = false)
	{
		return new SkySpec
		{
			Id = id,
			NameEn = en,
			NameFr = fr,
			SunElevationDeg = elev,
			SunAzimuthDeg = az,
			Turbidity = turb,
			CloudCover = cloud,
			GroundAlbedo = albedo,
			Exposure = exposure,
			Moon = moon,
			KeywordsEn = kwEn.Split(',').Select(x => x.Trim()).ToArray(),
			KeywordsFr = kwFr.Split(',').Select(x => x.Trim()).ToArray()
		};
	}

	private static IReadOnlyList<SkySpec> Build()
	{
		List<SkySpec> l = new List<SkySpec>();
		l.Add(S("clear-noon", "Clear noon", "Plein midi dégagé", 62, 180, 2.5, 0.0, 0.25, 1.0, "clear,noon,midday,sunny,blue sky,summer", "dégagé,midi,ensoleillé,ciel bleu,été"));
		l.Add(S("clear-morning", "Clear morning", "Matin dégagé", 30, 110, 2.8, 0.0, 0.25, 1.0, "morning,clear,sunny,early", "matin,dégagé,ensoleillé,tôt"));
		l.Add(S("clear-afternoon", "Clear afternoon", "Après-midi dégagé", 40, 245, 2.8, 0.0, 0.25, 1.0, "afternoon,clear,sunny", "après-midi,dégagé,ensoleillé"));
		l.Add(S("golden-hour", "Golden hour", "Heure dorée", 6, 262, 3.5, 0.1, 0.25, 1.0, "golden hour,warm,evening,low sun,photography", "heure dorée,chaud,soir,soleil bas,photographie"));
		l.Add(S("sunrise", "Sunrise", "Lever du soleil", 2, 85, 4.0, 0.1, 0.25, 1.0, "sunrise,dawn,early morning", "lever du soleil,aube,petit matin"));
		l.Add(S("sunset", "Sunset", "Coucher du soleil", 1, 275, 4.5, 0.15, 0.25, 1.0, "sunset,dusk,evening,red sky", "coucher du soleil,crépuscule,soir,ciel rouge"));
		l.Add(S("blue-hour", "Blue hour", "Heure bleue", -5, 270, 3.0, 0.0, 0.25, 1.0, "blue hour,twilight,after sunset,before sunrise", "heure bleue,crépuscule,après le coucher"));
		l.Add(S("overcast", "Overcast", "Ciel couvert", 55, 180, 5.0, 1.0, 0.25, 1.0, "overcast,grey,cloudy,dull,rainy", "couvert,gris,nuageux,maussade,pluvieux"));
		l.Add(S("partly-cloudy", "Partly cloudy", "Éclaircies", 50, 200, 3.0, 0.5, 0.25, 1.0, "partly cloudy,clouds,scattered,mixed", "éclaircies,nuages,nuageux,variable"));
		l.Add(S("hazy-summer", "Hazy summer day", "Journée d'été voilée", 45, 190, 7.0, 0.15, 0.25, 1.0, "hazy,haze,humid,summer,smog", "voilé,brume,humide,été,pollution"));
		l.Add(S("winter-low-sun", "Low winter sun", "Soleil bas d'hiver", 15, 180, 3.0, 0.3, 0.55, 1.0, "winter,low sun,cold,snow", "hiver,soleil bas,froid,neige"));
		l.Add(S("tropical-zenith", "Tropical high sun", "Soleil tropical au zénith", 86, 180, 3.5, 0.2, 0.25, 1.0, "tropical,zenith,equator,high sun,hot", "tropical,zénith,équateur,soleil haut,chaud"));
		l.Add(S("stormy", "Stormy", "Orageux", 35, 200, 8.0, 1.0, 0.2, 0.45, "storm,stormy,dark clouds,thunder,heavy rain", "orage,orageux,nuages sombres,tonnerre,forte pluie"));
		l.Add(S("moonlit-night", "Moonlit night", "Nuit au clair de lune", 40, 150, 2.0, 0.1, 0.2, 1.0, "night,moon,moonlit,dark", "nuit,lune,clair de lune,sombre", true));
		return l;
	}
}
