using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>
/// QC-8 M2: the automatic time zone was the nearest zone.tab place and was wrong for 73 of 400 cities (Beijing, Delhi, Mumbai, Shiraz ...), 20 of them without a warning.
/// The reference is timezonefinder 9 (polygons of timezone-boundary-builder 2026f) and Python zoneinfo on tzdata 2026.6, see tools/sun/gen_tzgrid_fixture.py.
/// </summary>
public class FixRTimeZoneTests
{
	private static readonly long T1 = SunTime.ToUnix(new DateTime(2026, 6, 21, 12, 0, 0));

	private static readonly long T2 = SunTime.ToUnix(new DateTime(2026, 12, 21, 12, 0, 0));

	private sealed class Row
	{
		public string Name = "";
		public double Lat, Lon;
		public string Zone = "";
		public int Off1, Off2;
	}

	private static List<Row> Rows()
	{
		string p = Path.Combine(AppContext.BaseDirectory, "Sun", "Data", "tz_cities.json");
		using (JsonDocument d = JsonDocument.Parse(File.ReadAllText(p)))
		{
			return d.RootElement.GetProperty("rows").EnumerateArray().Select(e => new Row { Name = e[0].GetString(), Lat = e[1].GetDouble(), Lon = e[2].GetDouble(), Zone = e[3].GetString(), Off1 = e[4].GetInt32(), Off2 = e[5].GetInt32() }).ToList();
		}
	}

	private static bool ClockIsRight(ZoneChoice c, Row r) => c.Zone.OffsetAt(T1) == r.Off1 && c.Zone.OffsetAt(T2) == r.Off2;

	[Fact]
	public void TheFixtureHoldsTheFullCitySampleAndTheRandomLandPoints()
	{
		List<Row> rows = Rows();
		Assert.True(rows.Count(r => r.Name.StartsWith("city:", StringComparison.Ordinal)) >= 1900);
		Assert.Equal(600, rows.Count(r => r.Name == "land"));
		Assert.True(rows.Select(r => r.Zone).Distinct().Count() > 250);
	}

	[Fact]
	public void EveryCityOf300000PeopleGetsItsLegalClock()
	{
		List<Row> cities = Rows().Where(r => r.Name.StartsWith("city:", StringComparison.Ordinal)).ToList();
		List<string> wrong = cities.Where(r => !ClockIsRight(TimeZoneDb.Choose(r.Lat, r.Lon), r)).Select(r => r.Name + " " + r.Zone).ToList();
		Assert.True(wrong.Count == 0, wrong.Count + " of " + cities.Count + " cities have a wrong clock: " + string.Join("; ", wrong.Take(10)));
	}

	[Fact]
	public void AWrongClockIsNeverSilentOnRandomLandPoints()
	{
		List<Row> land = Rows().Where(r => r.Name == "land").ToList();
		int wrong = 0;
		List<string> silent = new List<string>();
		foreach (Row r in land)
		{
			ZoneChoice c = TimeZoneDb.Choose(r.Lat, r.Lon);
			if (!ClockIsRight(c, r))
			{
				wrong++;
				if (c.Confident)
				{
					silent.Add(r.Lat.ToString(CultureInfo.InvariantCulture) + "," + r.Lon.ToString(CultureInfo.InvariantCulture) + " " + r.Zone + " got " + c.Zone.Id);
				}
			}
		}
		Assert.True(silent.Count == 0, "a wrong clock without a warning: " + string.Join("; ", silent));
		Assert.True(wrong <= 3, wrong + " of 600 land points have a wrong clock");
	}

	[Theory]
	[InlineData(39.9042, 116.4074, "Asia/Shanghai")]
	[InlineData(28.6139, 77.2090, "Asia/Kolkata")]
	[InlineData(19.0760, 72.8777, "Asia/Kolkata")]
	[InlineData(29.5918, 52.5837, "Asia/Tehran")]
	[InlineData(36.2972, 59.6067, "Asia/Tehran")]
	[InlineData(43.8171, 125.3235, "Asia/Shanghai")]
	[InlineData(30.1575, 71.5249, "Asia/Karachi")]
	[InlineData(-5.0167, 32.8000, "Africa/Dar_es_Salaam")]
	[InlineData(15.4500, 36.4000, "Africa/Khartoum")]
	[InlineData(45.6387, -122.6615, "America/Los_Angeles")]
	[InlineData(27.7172, 85.3240, "Asia/Kathmandu")]
	public void TheCitiesThatTheAuditFoundWrongAreRightAndSure(double lat, double lon, string zone)
	{
		ZoneChoice c = TimeZoneDb.Choose(lat, lon);
		Assert.Equal(zone, c.Zone.Id);
		Assert.True(c.Confident, c.Zone.Id + " is said to be sure");
	}

	[Fact]
	public void WriteTheMeasuredNumbersWhenAsked()
	{
		string outPath = Environment.GetEnvironmentVariable("FIXR_TZ_OUT");
		if (string.IsNullOrEmpty(outPath))
		{
			return;
		}
		List<Row> rows = Rows();
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		foreach ((string label, Func<Row, bool> take) in new (string, Func<Row, bool>)[] { ("cities of 300,000 people or more", r => r.Name.StartsWith("city:", StringComparison.Ordinal)), ("random land points", r => r.Name == "land") })
		{
			List<Row> set = rows.Where(take).ToList();
			int wrongClock = 0, wrongZoneId = 0, flagged = 0, wrongAndFlagged = 0, wrongAndSilent = 0;
			foreach (Row r in set)
			{
				ZoneChoice c = TimeZoneDb.Choose(r.Lat, r.Lon);
				bool wrong = !ClockIsRight(c, r);
				wrongClock += wrong ? 1 : 0;
				wrongZoneId += c.Zone.Id != r.Zone ? 1 : 0;
				flagged += c.Confident ? 0 : 1;
				wrongAndFlagged += wrong && !c.Confident ? 1 : 0;
				wrongAndSilent += wrong && c.Confident ? 1 : 0;
			}
			sb.AppendLine(label + ": " + set.Count + " places; wrong clock (UTC offset on 2026-06-21 or 2026-12-21): " + wrongClock + "; different zone id from timezonefinder: " + wrongZoneId + "; flagged as not certain: " + flagged + "; wrong and flagged: " + wrongAndFlagged + "; wrong and silent: " + wrongAndSilent);
		}
		File.WriteAllText(outPath, sb.ToString());
	}
}
