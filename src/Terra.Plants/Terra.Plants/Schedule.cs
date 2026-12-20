using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.Flora;

namespace Terra.Plants;

public enum TaskKind
{
	SowIndoors,
	SowOutdoors,
	Transplant,
	Plant,
	Prune,
	Feed,
	Mulch,
	Water,
	Harvest,
	Divide,
	Deadhead,
	Protect,
	Advice
}

/// <summary>One task of the planting and maintenance calendar. Dates are days of the year (1 to 365) of a typical year at the site, so they are right in either hemisphere; the window may run past the end of the year (EndDoy less than StartDoy).</summary>
public sealed class ScheduleItem
{
	public TaskKind Kind;

	public string SpeciesId;

	public int StartDoy;

	public int EndDoy;

	/// <summary>Water need in millimetres (litres per square metre) for the period, for Water tasks.</summary>
	public double Amount;

	/// <summary>Localisation key of the note that explains the task.</summary>
	public string NoteKey = "";

	public object[] NoteArgs = new object[0];

	public int StartMonth => Frost.MonthOf(StartDoy);

	public int EndMonth => Frost.MonthOf(EndDoy);

	public int LengthDays => Frost.DaysBetween(StartDoy, EndDoy) + 1;

	public bool CoversMonth(int month)
	{
		int first = Frost.FirstDoyOfMonth(month);
		int last = month == 12 ? 365 : Frost.FirstDoyOfMonth(month + 1) - 1;
		int len = Frost.DaysBetween(StartDoy, EndDoy);
		for (int d = first; d <= last; d += 1)
		{
			if (Frost.DaysBetween(StartDoy, d) <= len)
			{
				return true;
			}
		}
		return false;
	}
}

public sealed class ScheduleOptions
{
	/// <summary>The site has watering; the plan still lists the water need.</summary>
	public bool Irrigated;

	public bool IncludeWatering = true;

	/// <summary>Garden watering efficiency (0.3 to 1) used to turn the plant need into the amount to apply.</summary>
	public double Efficiency = 0.75;
}

/// <summary>Builds the planting and maintenance calendar of a list of plants for a site. Every rule works from the frost dates and the monthly climate of the site, so it holds for either hemisphere and for places without frost.</summary>
public static class GardenSchedule
{
	private static readonly int[] DaysInMonth = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

	public static List<ScheduleItem> Build(IEnumerable<PlantSpecies> species, ISiteClimate climate, ScheduleOptions options = null)
	{
		ScheduleOptions o = options ?? new ScheduleOptions();
		List<ScheduleItem> all = new List<ScheduleItem>();
		foreach (PlantSpecies s in species)
		{
			all.AddRange(For(s, climate, o));
		}
		return all.OrderBy((ScheduleItem i) => i.StartDoy).ThenBy((ScheduleItem i) => (int)i.Kind).ThenBy((ScheduleItem i) => i.SpeciesId, StringComparer.Ordinal).ToList();
	}

	private static ScheduleItem Item(TaskKind kind, PlantSpecies s, int start, int end, string note, params object[] args)
	{
		ScheduleItem i = new ScheduleItem();
		i.Kind = kind;
		i.SpeciesId = s.Id;
		i.StartDoy = Frost.AddDays(start, 0);
		i.EndDoy = Frost.AddDays(end, 0);
		i.NoteKey = note;
		i.NoteArgs = args;
		return i;
	}

	private static int D(int doy, int days)
	{
		return Frost.AddDays(doy, days);
	}

	/// <summary>The tasks of one plant.</summary>
	public static List<ScheduleItem> For(PlantSpecies s, ISiteClimate c, ScheduleOptions o)
	{
		List<ScheduleItem> list = new List<ScheduleItem>();
		FrostInfo fi = Frost.Estimate(c);
		if (fi.NoSeason)
		{
			list.Add(Item(TaskKind.Advice, s, 1, 1, "plants.sched.noseason"));
			return list;
		}
		bool annualCrop = s.IsAnnualLike || (s.Crop != null && s.Crop.DaysClass > 0);
		if (annualCrop)
		{
			AnnualTasks(s, c, fi, o, list);
		}
		else
		{
			PerennialTasks(s, c, fi, o, list);
		}
		if (o.IncludeWatering && s.Form != PlantForm.Aquatic)
		{
			WaterTasks(s, c, o, list);
		}
		return list.OrderBy((ScheduleItem i) => i.StartDoy).ThenBy((ScheduleItem i) => (int)i.Kind).ToList();
	}

	// ------------------------------------------------------------------ annuals and vegetables

	private static CropInfo CropOf(PlantSpecies s, ISiteClimate c)
	{
		if (s.Crop != null && s.Crop.DaysClass > 0)
		{
			return s.Crop;
		}
		CropInfo ci = new CropInfo();
		ci.Kind = CropKind.None;
		bool warm = s.Bloom.Contains("su") || s.Bloom.Contains("au") || s.Koppen.Any((string z) => z.StartsWith("A", StringComparison.Ordinal));
		ci.Season = warm ? CropSeason.Warm : CropSeason.Cool;
		ci.Frost = s.Form == PlantForm.Biennial ? FrostHardiness.Hardy : (s.HasTag("self-seeding") && !warm ? FrostHardiness.Hardy : FrostHardiness.Half);
		ci.Method = SowMethod.Either;
		ci.DaysClass = s.Form == PlantForm.Biennial ? 4 : 3;
		return ci;
	}

	private static void AnnualTasks(PlantSpecies s, ISiteClimate c, FrostInfo fi, ScheduleOptions o, List<ScheduleItem> list)
	{
		CropInfo crop = CropOf(s, c);
		int typ = crop.DaysTypical;
		bool transplant = crop.Method == SowMethod.Transplant || crop.Method == SowMethod.Either;
		bool direct = crop.Method == SowMethod.Direct || crop.Method == SowMethod.Either;
		if (fi.FrostFree)
		{
			FrostFreeCrop(s, c, crop, list);
			return;
		}
		int last = fi.LastFrostDoy;
		int first = fi.FirstFrostDoy;
		int startOff;
		int endOff;
		switch (crop.Frost)
		{
			case FrostHardiness.Hardy:
				startOff = -35;
				endOff = 14;
				break;
			case FrostHardiness.Half:
				startOff = -7;
				endOff = 21;
				break;
			default:
				startOff = 10;
				endOff = 40;
				break;
		}
		int start = D(last, startOff);
		int end = D(last, endOff);
		// the plant must finish before the first frost unless it survives frost
		int latest = D(first, crop.Frost == FrostHardiness.Hardy ? (30 - typ) : -typ);
		int span = Frost.DaysBetween(start, end);
		int toLatest = Frost.SignedDays(start, latest);
		bool shortSeason = toLatest < 7 && crop.Frost != FrostHardiness.Hardy;
		if (toLatest < span && !shortSeason)
		{
			end = toLatest < 0 ? start : latest;
			span = Math.Max(0, toLatest);
		}
		if (shortSeason)
		{
			list.Add(Item(TaskKind.Advice, s, start, start, "plants.sched.short", fi.SeasonDays, typ));
			if (transplant)
			{
				list.Add(Item(TaskKind.SowIndoors, s, D(start, -63), D(start, -35), "plants.sched.indoors"));
				list.Add(Item(TaskKind.Transplant, s, start, D(start, 14), "plants.sched.transplant.short"));
			}
			return;
		}
		if (transplant && (crop.Frost != FrostHardiness.Hardy || crop.Method == SowMethod.Transplant))
		{
			list.Add(Item(TaskKind.SowIndoors, s, D(start, -49), D(start, -21), "plants.sched.indoors"));
		}
		if (crop.Method == SowMethod.Transplant)
		{
			list.Add(Item(TaskKind.Transplant, s, start, end, "plants.sched.transplant"));
		}
		else if (crop.Method == SowMethod.Either)
		{
			list.Add(Item(TaskKind.SowOutdoors, s, start, end, "plants.sched.direct"));
			list.Add(Item(TaskKind.Transplant, s, start, D(end, 14), "plants.sched.transplant"));
		}
		else
		{
			list.Add(Item(TaskKind.SowOutdoors, s, start, end, "plants.sched.direct"));
		}
		if (crop.Kind != CropKind.None)
		{
			int hs = D(start, crop.DaysMin);
			int he = D(end, crop.DaysMax);
			if (crop.Frost != FrostHardiness.Hardy)
			{
				int limit = D(first, 0);
				if (Frost.DaysBetween(hs, he) > Frost.DaysBetween(hs, limit))
				{
					he = limit;
				}
			}
			list.Add(Item(TaskKind.Harvest, s, hs, he, "plants.sched.harvest.days", crop.DaysMin, crop.DaysMax));
		}
		else if (s.Bloom.Count > 0)
		{
			AddBloomItems(s, c, list);
		}
		// a second sowing in late summer for cool-season crops that survive the first frosts
		if (crop.Season == CropSeason.Cool && crop.Frost != FrostHardiness.Tender && crop.DaysClass <= 3 && fi.SeasonDays >= 110 && crop.Kind != CropKind.None)
		{
			int a0 = D(first, -typ - 28);
			int a1 = D(first, -typ + 7);
			list.Add(Item(TaskKind.SowOutdoors, s, a0, a1, "plants.sched.autumn"));
			list.Add(Item(TaskKind.Harvest, s, D(a0, crop.DaysMin), D(a1, crop.DaysMax), "plants.sched.harvest.days", crop.DaysMin, crop.DaysMax));
		}
		if (s.Bloom.Count > 0 || crop.Kind == CropKind.Vegetable && s.Water != WaterNeed.Dry)
		{
			list.Add(Item(TaskKind.Feed, s, D(start, 28), D(start, 56), "plants.sched.feed.grow"));
		}
	}

	private static bool GoodMonth(CropInfo crop, ISiteClimate c, int m)
	{
		double t = c.Monthly.TmeanC[m];
		double tmin = c.Monthly.TminC[m];
		double rain = c.Monthly.PrecipMm[m];
		double lo = crop.Season == CropSeason.Cool ? 6.0 : (crop.Season == CropSeason.Warm ? 17.0 : 8.0);
		double hi = crop.Season == CropSeason.Cool ? 25.0 : 36.0;
		if (crop.Frost == FrostHardiness.Tender)
		{
			lo = Math.Max(lo, 17.0);
		}
		return t >= lo && t <= hi && tmin > -1.0 && rain >= 40.0;
	}

	private static void FrostFreeCrop(PlantSpecies s, ISiteClimate c, CropInfo crop, List<ScheduleItem> list)
	{
		bool[] good = new bool[12];
		for (int m = 0; m < 12; m++)
		{
			good[m] = GoodMonth(crop, c, m);
		}
		int bestStart = -1;
		int bestLen = 0;
		for (int m = 0; m < 12; m++)
		{
			if (!good[m] || good[(m + 11) % 12] && good.Count((bool g) => g) < 12)
			{
				continue;
			}
			int len = 0;
			while (len < 12 && good[(m + len) % 12])
			{
				len++;
			}
			if (len > bestLen)
			{
				bestLen = len;
				bestStart = m;
			}
		}
		if (bestLen == 0)
		{
			// every month is fine, or none is
			if (good.All((bool g) => g))
			{
				bestStart = 0;
				bestLen = 12;
			}
			else
			{
				list.Add(Item(TaskKind.Advice, s, 1, 1, "plants.sched.nomonth"));
				return;
			}
		}
		int need = (int)Math.Ceiling(Math.Max(crop.DaysTypical, 30) / 30.0);
		int sowMonths = bestLen >= 12 ? 12 : Math.Max(1, bestLen - need);
		int startDoy = Frost.FirstDoyOfMonth(bestStart + 1);
		int endMonth = (bestStart + sowMonths - 1) % 12;
		int endDoy = Frost.FirstDoyOfMonth(endMonth + 1) + DaysInMonth[endMonth] - 1;
		bool tooShort = bestLen < 12 && bestLen < need;
		if (tooShort)
		{
			list.Add(Item(TaskKind.Advice, s, startDoy, startDoy, "plants.sched.short", bestLen * 30, crop.DaysTypical));
		}
		if (crop.Method == SowMethod.Transplant)
		{
			list.Add(Item(TaskKind.SowIndoors, s, D(startDoy, -35), D(startDoy, -14), "plants.sched.nursery"));
			list.Add(Item(TaskKind.Transplant, s, startDoy, endDoy, "plants.sched.transplant"));
		}
		else
		{
			list.Add(Item(TaskKind.SowOutdoors, s, startDoy, endDoy, "plants.sched.direct"));
			if (crop.Method == SowMethod.Either)
			{
				list.Add(Item(TaskKind.Transplant, s, startDoy, D(endDoy, 14), "plants.sched.transplant"));
			}
		}
		if (crop.Kind != CropKind.None)
		{
			list.Add(Item(TaskKind.Harvest, s, D(startDoy, crop.DaysMin), D(endDoy, crop.DaysMax), "plants.sched.harvest.days", crop.DaysMin, crop.DaysMax));
		}
		else if (s.Bloom.Count > 0)
		{
			AddBloomItems(s, c, list);
		}
	}

	// ------------------------------------------------------------------ perennials, shrubs, trees, bulbs

	private static List<int> CircularRun(List<int> months)
	{
		if (months.Count == 0 || months.Count == 12)
		{
			return months;
		}
		HashSet<int> set = new HashSet<int>(months);
		int start = months.First((int m) => !set.Contains((m + 10) % 12 + 1));
		List<int> run = new List<int>();
		int cur = start;
		while (set.Contains(cur) && run.Count < 12)
		{
			run.Add(cur);
			cur = cur % 12 + 1;
		}
		return run;
	}

	private static int EndOfMonth(int month)
	{
		return Frost.FirstDoyOfMonth(month) + DaysInMonth[month - 1] - 1;
	}

	private static void AddBloomItems(PlantSpecies s, ISiteClimate c, List<ScheduleItem> list)
	{
		List<int> run = CircularRun(PlantSeasons.BloomMonths(s, c));
		if (run.Count == 0 || run.Count == 12)
		{
			return;
		}
		bool deadhead = s.Form == PlantForm.Perennial || s.Form == PlantForm.Annual || s.Form == PlantForm.Biennial || s.Genus == "Rosa";
		if (deadhead && !s.HasTag("self-seeding") && !s.HasTag("meadow"))
		{
			list.Add(Item(TaskKind.Deadhead, s, Frost.FirstDoyOfMonth(run[0]), EndOfMonth(run[run.Count - 1]), "plants.sched.deadhead"));
		}
	}

	private static int ColdestMonth(ISiteClimate c)
	{
		double[] t = c.Monthly.TmeanC;
		int at = 0;
		for (int m = 1; m < 12; m++)
		{
			if (t[m] < t[at])
			{
				at = m;
			}
		}
		return at + 1;
	}

	private static int WarmestMonth(ISiteClimate c)
	{
		double[] t = c.Monthly.TmeanC;
		int at = 0;
		for (int m = 1; m < 12; m++)
		{
			if (t[m] > t[at])
			{
				at = m;
			}
		}
		return at + 1;
	}

	private static void PerennialTasks(PlantSpecies s, ISiteClimate c, FrostInfo fi, ScheduleOptions o, List<ScheduleItem> list)
	{
		bool frosty = !fi.FrostFree;
		int zone = SiteClimates.ZoneOf(c);
		int last = fi.LastFrostDoy;
		int first = fi.FirstFrostDoy;
		int wetStart = Frost.FirstDoyOfMonth(LocalSeasons.WetSeasonStartMonth(c));
		bool seasonalRain = LocalSeasons.RainSeasonality(c) >= 0.3;
		int coldest = Frost.FirstDoyOfMonth(ColdestMonth(c));
		bool marginal = zone <= s.ZoneMin && s.ZoneMin > 1;
		bool spring = s.Bloom.Contains("sp") || s.Bloom.Contains("wi");
		// planting
		if (s.Form == PlantForm.Bulb)
		{
			if (frosty)
			{
				if (spring && !marginal)
				{
					list.Add(Item(TaskKind.Plant, s, D(first, -45), D(first, 10), "plants.sched.bulb.autumn"));
				}
				else
				{
					list.Add(Item(TaskKind.Plant, s, last, D(last, 30), "plants.sched.bulb.spring"));
				}
			}
			else if (seasonalRain)
			{
				list.Add(Item(TaskKind.Plant, s, D(wetStart, -15), D(wetStart, 30), "plants.sched.rains"));
			}
			else
			{
				list.Add(Item(TaskKind.Plant, s, coldest, D(coldest, 45), "plants.sched.cool"));
			}
		}
		else if (frosty)
		{
			if (marginal || (s.IsWoody && s.ZoneMin >= 8) || s.Koppen.All((string z) => z.StartsWith("A", StringComparison.Ordinal)))
			{
				list.Add(Item(TaskKind.Plant, s, last, D(last, 35), "plants.sched.spring"));
			}
			else
			{
				list.Add(Item(TaskKind.Plant, s, D(first, -21), D(first, 30), "plants.sched.autumn.plant"));
			}
		}
		else if (seasonalRain)
		{
			list.Add(Item(TaskKind.Plant, s, D(wetStart, -15), D(wetStart, 45), "plants.sched.rains"));
		}
		else
		{
			list.Add(Item(TaskKind.Plant, s, coldest, D(coldest, 60), "plants.sched.cool"));
		}
		// pruning and cutting back
		PruneTasks(s, c, fi, list, coldest, last, first);
		// feeding
		bool lean = s.Water == WaterNeed.Dry || s.HasTag("drought-tolerant") || s.Form == PlantForm.Succulent;
		if (!lean && s.Form != PlantForm.Aquatic)
		{
			if (frosty)
			{
				list.Add(Item(TaskKind.Feed, s, last, D(last, 21), "plants.sched.feed.spring"));
			}
			else
			{
				list.Add(Item(TaskKind.Feed, s, wetStart, D(wetStart, 30), "plants.sched.feed.rains"));
			}
		}
		// mulch
		if (s.Form != PlantForm.Succulent && s.Form != PlantForm.Aquatic)
		{
			if (frosty)
			{
				list.Add(Item(TaskKind.Mulch, s, D(last, 14), D(last, 35), "plants.sched.mulch.spring"));
			}
			else
			{
				int dryStart = D(wetStart, 90);
				list.Add(Item(TaskKind.Mulch, s, dryStart, D(dryStart, 30), "plants.sched.mulch.dry"));
			}
		}
		// division of herbaceous clumps
		if ((s.Form == PlantForm.Perennial || s.Form == PlantForm.Grass || s.Form == PlantForm.Fern || s.Form == PlantForm.Bulb) && !s.HasTag("long-lived") && s.Form != PlantForm.Aquatic)
		{
			if (frosty)
			{
				if (spring)
				{
					list.Add(Item(TaskKind.Divide, s, D(first, -30), D(first, 10), "plants.sched.divide", 4));
				}
				else
				{
					list.Add(Item(TaskKind.Divide, s, D(last, -21), D(last, 14), "plants.sched.divide", 4));
				}
			}
			else
			{
				list.Add(Item(TaskKind.Divide, s, D(wetStart, -10), D(wetStart, 30), "plants.sched.divide", 4));
			}
		}
		// deadheading
		AddBloomItems(s, c, list);
		// winter protection
		if (frosty && (marginal || zone + 1 == s.ZoneMin) && s.Form != PlantForm.Aquatic)
		{
			list.Add(Item(TaskKind.Protect, s, D(first, -21), first, zone + 1 == s.ZoneMin ? "plants.sched.protect.marginal" : "plants.sched.protect"));
		}
		// harvest of perennial crops
		if (s.Crop != null)
		{
			HarvestTask(s, c, fi, list);
		}
	}

	private static void PruneTasks(PlantSpecies s, ISiteClimate c, FrostInfo fi, List<ScheduleItem> list, int coldest, int last, int first)
	{
		bool frosty = !fi.FrostFree;
		List<int> bloomRun = CircularRun(PlantSeasons.BloomMonths(s, c));
		bool springBloom = (s.Bloom.Contains("sp") || s.Bloom.Contains("wi")) && !s.Bloom.Contains("su") && !s.Bloom.Contains("au");
		int afterBloom = bloomRun.Count > 0 && bloomRun.Count < 12 ? Frost.FirstDoyOfMonth(bloomRun[bloomRun.Count - 1] % 12 + 1) : 0;
		if (s.Genus == "Rosa")
		{
			int a = frosty ? D(last, -40) : coldest;
			list.Add(Item(TaskKind.Prune, s, a, D(a, 30), "plants.sched.prune.rose"));
			return;
		}
		switch (s.Form)
		{
			case PlantForm.Conifer:
				if (s.HasTag("hedge"))
				{
					int a = frosty ? D(last, 45) : D(coldest, 120);
					list.Add(Item(TaskKind.Prune, s, a, D(a, 30), "plants.sched.prune.hedge"));
				}
				break;
			case PlantForm.Palm:
				{
					int warm = Frost.FirstDoyOfMonth(WarmestMonth(c));
					list.Add(Item(TaskKind.Prune, s, warm, D(warm, 30), "plants.sched.prune.fronds"));
					break;
				}
			case PlantForm.Bamboo:
				list.Add(Item(TaskKind.Prune, s, coldest, D(coldest, 45), "plants.sched.prune.culms"));
				break;
			case PlantForm.Tree:
				if (s.IsEvergreen)
				{
					list.Add(Item(TaskKind.Prune, s, coldest, D(coldest, 45), "plants.sched.prune.tree"));
				}
				else
				{
					list.Add(Item(TaskKind.Prune, s, coldest, D(coldest, 45), "plants.sched.prune.dormant"));
				}
				break;
			case PlantForm.Shrub:
			case PlantForm.Climber:
				if (springBloom && afterBloom > 0)
				{
					list.Add(Item(TaskKind.Prune, s, afterBloom, D(afterBloom, 30), "plants.sched.prune.afterbloom"));
				}
				else if (s.HasTag("hedge") && s.IsEvergreen)
				{
					int a = frosty ? D(last, 45) : D(coldest, 120);
					list.Add(Item(TaskKind.Prune, s, a, D(a, 30), "plants.sched.prune.hedge"));
				}
				else
				{
					int a = frosty ? D(last, -45) : coldest;
					list.Add(Item(TaskKind.Prune, s, a, D(a, 35), "plants.sched.prune.late"));
				}
				break;
			case PlantForm.Perennial:
			case PlantForm.Grass:
			case PlantForm.Fern:
				if (!s.IsEvergreen && frosty)
				{
					if (s.Form == PlantForm.Grass || s.HasTag("winter-interest"))
					{
						list.Add(Item(TaskKind.Prune, s, D(last, -35), D(last, -7), "plants.sched.cutback.spring"));
					}
					else
					{
						list.Add(Item(TaskKind.Prune, s, D(first, 10), D(first, 45), "plants.sched.cutback.autumn"));
					}
				}
				break;
		}
	}

	private static void HarvestTask(PlantSpecies s, ISiteClimate c, FrostInfo fi, List<ScheduleItem> list)
	{
		CropInfo crop = s.Crop;
		if (crop.Kind == CropKind.Fruit || crop.Kind == CropKind.Nut)
		{
			List<int> months = LocalSeasons.MonthsOf(Season.Autumn, c);
			if (s.Bloom.Contains("yr") || LocalSeasons.IsAseasonal(c))
			{
				list.Add(Item(TaskKind.Harvest, s, 1, 365, "plants.sched.harvest.yearround"));
				return;
			}
			List<int> run = CircularRun(months);
			if (run.Count > 0)
			{
				list.Add(Item(TaskKind.Harvest, s, Frost.FirstDoyOfMonth(run[0]), EndOfMonth(run[run.Count - 1]), "plants.sched.harvest.autumn"));
			}
		}
		else if (crop.Kind == CropKind.Herb)
		{
			if (fi.FrostFree)
			{
				list.Add(Item(TaskKind.Harvest, s, 1, 365, "plants.sched.harvest.yearround"));
			}
			else
			{
				list.Add(Item(TaskKind.Harvest, s, D(fi.LastFrostDoy, 30), fi.FirstFrostDoy, "plants.sched.harvest.season"));
			}
		}
		else
		{
			List<int> run = CircularRun(LocalSeasons.MonthsOf(Season.Spring, c));
			if (run.Count > 0)
			{
				list.Add(Item(TaskKind.Harvest, s, Frost.FirstDoyOfMonth(run[0]), EndOfMonth(run[run.Count - 1]), "plants.sched.harvest.spring"));
			}
		}
	}

	// ------------------------------------------------------------------ water

	/// <summary>Crop coefficient by water class.</summary>
	public static double Kc(PlantSpecies s)
	{
		return s.Water == WaterNeed.Dry ? 0.35 : (s.Water == WaterNeed.Moderate ? 0.7 : 1.0);
	}

	/// <summary>Monthly water need beyond rain in millimetres (litres per square metre), 12 values.</summary>
	public static double[] MonthlyDeficit(PlantSpecies s, ISiteClimate c)
	{
		double[] r = new double[12];
		double kc = Kc(s);
		for (int m = 0; m < 12; m++)
		{
			if (c.Monthly.TmeanC[m] < 4.0 && !s.IsEvergreen)
			{
				continue;
			}
			double et0 = Hydro.Et0Hargreaves(c.Monthly.TminC[m], c.Monthly.TmaxC[m], c.Latitude, Frost.FirstDoyOfMonth(m + 1) + 14) * DaysInMonth[m];
			double eff = Hydro.EffectiveRain(c.Monthly.PrecipMm[m]);
			r[m] = Math.Round(Math.Max(0.0, kc * et0 - eff), 1);
		}
		return r;
	}

	private static void WaterTasks(PlantSpecies s, ISiteClimate c, ScheduleOptions o, List<ScheduleItem> list)
	{
		double[] def = MonthlyDeficit(s, c);
		bool establishOnly = s.Water == WaterNeed.Dry && s.IsWoody;
		for (int m = 0; m < 12; m++)
		{
			if (def[m] < 15.0)
			{
				continue;
			}
			double gross = Math.Round(def[m] / Math.Max(0.3, Math.Min(1.0, o.Efficiency)), 1);
			ScheduleItem i = Item(TaskKind.Water, s, Frost.FirstDoyOfMonth(m + 1), EndOfMonth(m + 1), establishOnly ? "plants.sched.water.establish" : "plants.sched.water", Math.Round(gross, 0));
			i.Amount = gross;
			list.Add(i);
		}
	}

	// ------------------------------------------------------------------ queries and export

	public static List<ScheduleItem> InMonth(IEnumerable<ScheduleItem> items, int month)
	{
		return items.Where((ScheduleItem i) => i.CoversMonth(month)).ToList();
	}

	/// <summary>Month by month counts of tasks (12 values).</summary>
	public static int[] CountByMonth(IEnumerable<ScheduleItem> items)
	{
		int[] n = new int[12];
		foreach (ScheduleItem i in items)
		{
			for (int m = 1; m <= 12; m++)
			{
				if (i.CoversMonth(m))
				{
					n[m - 1]++;
				}
			}
		}
		return n;
	}

	public static string TaskName(TaskKind k)
	{
		return Localization.T("plants.task." + k.ToString().ToLowerInvariant());
	}

	public static string NoteText(ScheduleItem i)
	{
		if (string.IsNullOrEmpty(i.NoteKey))
		{
			return "";
		}
		object[] a = i.NoteArgs.Select((object x) => x is double ? ((double)x).ToString("0.##", CultureInfo.InvariantCulture) : Convert.ToString(x, CultureInfo.InvariantCulture)).Cast<object>().ToArray();
		return string.Format(CultureInfo.InvariantCulture, Localization.T(i.NoteKey), a);
	}

	/// <summary>Date of a day of the year in a given year (the 29th of February is not used; day 60 is the 1st of March).</summary>
	public static DateTime DateOf(int year, int doy)
	{
		int[] starts = { 1, 32, 60, 91, 121, 152, 182, 213, 244, 274, 305, 335 };
		int m = Frost.MonthOf(doy);
		return new DateTime(year, m, doy - starts[m - 1] + 1);
	}

	private static string Csv(string s)
	{
		if (s.IndexOfAny(new char[] { ',', '"', '\n', '\r', ';' }) >= 0)
		{
			return "\"" + s.Replace("\"", "\"\"") + "\"";
		}
		return s;
	}

	/// <summary>The calendar as CSV (UTF-8 text, invariant dates, comma separated; the header and notes follow the language set in Localization).</summary>
	public static string ToCsv(IEnumerable<ScheduleItem> items, int year)
	{
		bool fr = Localization.French;
		StringBuilder sb = new StringBuilder();
		sb.Append(string.Join(",", new string[] { Csv(Localization.T("plants.csv.species")), Csv(Localization.T("plants.csv.latin")), Csv(Localization.T("plants.csv.task")), Csv(Localization.T("plants.csv.from")), Csv(Localization.T("plants.csv.to")), Csv(Localization.T("plants.csv.amount")), Csv(Localization.T("plants.csv.note")) }));
		sb.Append("\r\n");
		foreach (ScheduleItem i in items.OrderBy((ScheduleItem x) => x.StartDoy).ThenBy((ScheduleItem x) => (int)x.Kind).ThenBy((ScheduleItem x) => x.SpeciesId, StringComparer.Ordinal))
		{
			PlantSpecies s = PlantLibrary.Find(i.SpeciesId);
			DateTime from = DateOf(year, i.StartDoy);
			DateTime to = DateOf(i.EndDoy < i.StartDoy ? year + 1 : year, i.EndDoy);
			sb.Append(string.Join(",", new string[]
			{
				Csv(s == null ? i.SpeciesId : s.Name(fr)),
				Csv(s == null ? "" : s.Latin),
				Csv(TaskName(i.Kind)),
				from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
				to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
				i.Amount > 0 ? i.Amount.ToString("0.#", CultureInfo.InvariantCulture) : "",
				Csv(NoteText(i))
			}));
			sb.Append("\r\n");
		}
		return sb.ToString();
	}

	/// <summary>Folds a content line to at most 75 characters per physical line as RFC 5545 asks (a continuation line starts with one space).</summary>
	public static string Fold(string line)
	{
		if (line.Length <= 75)
		{
			return line + "\r\n";
		}
		StringBuilder sb = new StringBuilder();
		int pos = 0;
		bool firstLine = true;
		while (pos < line.Length)
		{
			int take = Math.Min(firstLine ? 75 : 74, line.Length - pos);
			if (take > 0 && pos + take < line.Length && char.IsHighSurrogate(line[pos + take - 1]))
			{
				take--;
			}
			if (!firstLine)
			{
				sb.Append(" ");
			}
			sb.Append(line, pos, take);
			sb.Append("\r\n");
			pos += take;
			firstLine = false;
		}
		return sb.ToString();
	}

	private static string IcsText(string s)
	{
		return s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r\n", "\\n").Replace("\n", "\\n");
	}

	/// <summary>The calendar as an iCalendar file of all-day events for a year (every line ends with CRLF; text is escaped; the UIDs are stable so a re-import replaces the events).</summary>
	public static string ToIcs(IEnumerable<ScheduleItem> items, int year, string productName)
	{
		bool fr = Localization.French;
		StringBuilder sb = new StringBuilder();
		sb.Append("BEGIN:VCALENDAR\r\n");
		sb.Append("VERSION:2.0\r\n");
		sb.Append("PRODID:-//" + IcsText(productName ?? "Terrain Builder") + "//Garden calendar//EN\r\n");
		sb.Append("CALSCALE:GREGORIAN\r\n");
		int n = 0;
		foreach (ScheduleItem i in items.Where((ScheduleItem x) => x.Kind != TaskKind.Advice).OrderBy((ScheduleItem x) => x.StartDoy).ThenBy((ScheduleItem x) => (int)x.Kind).ThenBy((ScheduleItem x) => x.SpeciesId, StringComparer.Ordinal))
		{
			PlantSpecies s = PlantLibrary.Find(i.SpeciesId);
			DateTime from = DateOf(year, i.StartDoy);
			DateTime toInclusive = DateOf(i.EndDoy < i.StartDoy ? year + 1 : year, i.EndDoy);
			DateTime toExclusive = toInclusive.AddDays(1);
			n++;
			sb.Append("BEGIN:VEVENT\r\n");
			sb.Append("UID:" + i.SpeciesId + "-" + i.Kind.ToString().ToLowerInvariant() + "-" + i.StartDoy.ToString(CultureInfo.InvariantCulture) + "-" + year.ToString(CultureInfo.InvariantCulture) + "@terrain-builder\r\n");
			sb.Append("DTSTAMP:" + year.ToString("0000", CultureInfo.InvariantCulture) + "0101T000000Z\r\n");
			sb.Append("DTSTART;VALUE=DATE:" + from.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "\r\n");
			sb.Append("DTEND;VALUE=DATE:" + toExclusive.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "\r\n");
			sb.Append(Fold("SUMMARY:" + IcsText(TaskName(i.Kind) + " - " + (s == null ? i.SpeciesId : s.Name(fr)))));
			string note = NoteText(i);
			if (note.Length > 0)
			{
				sb.Append(Fold("DESCRIPTION:" + IcsText(note)));
			}
			sb.Append("TRANSP:TRANSPARENT\r\n");
			sb.Append("END:VEVENT\r\n");
		}
		sb.Append("END:VCALENDAR\r\n");
		return sb.ToString();
	}
}
