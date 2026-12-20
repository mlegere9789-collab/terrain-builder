using System;
using System.Collections.Generic;
using Terra.Core;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class SunInputTests
{
	private static readonly DateTime Today = new DateTime(2026, 12, 20);

	[Theory]
	[InlineData("2026-06-21", 2026, 6, 21)]
	[InlineData("2026/06/21", 2026, 6, 21)]
	[InlineData("21.06.2026", 2026, 6, 21)]
	[InlineData("21/06/2026", 2026, 6, 21)]
	[InlineData("1.3.2027", 2027, 3, 1)]
	[InlineData("21 June 2026", 2026, 6, 21)]
	[InlineData("21 juin 2026", 2026, 6, 21)]
	[InlineData("1er août 2026", 2026, 8, 1)]
	[InlineData("3rd March 2026", 2026, 3, 3)]
	[InlineData("12 dec 2030", 2030, 12, 12)]
	[InlineData("29 February 2028", 2028, 2, 29)]
	[InlineData("0001-01-01", 1, 1, 1)]
	[InlineData("6000-12-31", 6000, 12, 31)]
	[InlineData("today", 2026, 12, 20)]
	[InlineData("", 2026, 12, 20)]
	[InlineData("Aujourd'hui", 2026, 12, 20)]
	public void DatesAreReadInEveryDocumentedForm(string text, int y, int m, int d)
	{
		Assert.True(SunInput.TryParseDate(text, Today, out DateTime date));
		Assert.Equal(new DateTime(y, m, d), date);
	}

	[Theory]
	[InlineData("2026-13-01")]
	[InlineData("2026-02-30")]
	[InlineData("29 February 2027")]
	[InlineData("31.04.2026")]
	[InlineData("tomorrow")]
	[InlineData("2026-06")]
	[InlineData("21 Smarch 2026")]
	[InlineData("6001-01-01")]
	[InlineData("0000-01-01")]
	public void InvalidDatesAreRejected(string text)
	{
		Assert.False(SunInput.TryParseDate(text, Today, out _));
	}

	[Theory]
	[InlineData("12:00", 720)]
	[InlineData("9:30", 570)]
	[InlineData("09.05", 545)]
	[InlineData("18h45", 1125)]
	[InlineData("7h", 420)]
	[InlineData("0:00", 0)]
	[InlineData("23:59", 1439)]
	[InlineData("  15:30 ", 930)]
	public void ClockTimesAreRead(string text, int minutes)
	{
		Assert.True(LightSeries.TryParseClock(text, out int m));
		Assert.Equal(minutes, m);
	}

	[Theory]
	[InlineData("24:00")]
	[InlineData("12:60")]
	[InlineData("noon")]
	[InlineData("")]
	[InlineData("1:2:3")]
	[InlineData("-5:00")]
	public void InvalidClockTimesAreRejected(string text)
	{
		Assert.False(LightSeries.TryParseClock(text, out _));
	}

	[Fact]
	public void ReadSettingsGivesDatesAndPeriods()
	{
		SunInput.Parsed p = SunInput.Read(new SunOptions { Date = "2026-06-21", Time = "15:30" }, Today);
		Assert.True(p.Ok);
		Assert.Equal(new DateTime(2026, 6, 21), p.Date);
		Assert.Equal(930, p.TimeMinutes);
		Assert.False(p.IsPeriod);
		Assert.Equal(p.Date, p.FirstDate);
		SunInput.Parsed q = SunInput.Read(new SunOptions { Date = "2026-06-21", FirstDate = "2026-01-01", LastDate = "2026-12-31" }, Today);
		Assert.True(q.IsPeriod);
		Assert.Equal(new DateTime(2026, 1, 1), q.FirstDate);
		Assert.Equal(new DateTime(2026, 12, 31), q.LastDate);
		SunInput.Parsed r = SunInput.Read(new SunOptions { Date = "2026-06-21", LastDate = "2026-06-30" }, Today);
		Assert.Equal(new DateTime(2026, 6, 21), r.FirstDate);
		Assert.Equal(new DateTime(2026, 6, 30), r.LastDate);
	}

	[Fact]
	public void ProblemsAreReportedAsMessagesWithTheSettingName()
	{
		SunInput.Parsed a = SunInput.Read(new SunOptions { Date = "21 Smarch" }, Today);
		Assert.False(a.Ok);
		Assert.Equal("E1105", a.Error.Code);
		Assert.Equal("Sun.Date", a.Error.Evidence);
		SunInput.Parsed b = SunInput.Read(new SunOptions { Time = "25:00" }, Today);
		Assert.Equal("Sun.Time", b.Error.Evidence);
		SunInput.Parsed c = SunInput.Read(new SunOptions { Date = "9999-01-01" }, Today);
		Assert.Equal("E1108", c.Error.Code);
		SunInput.Parsed d = SunInput.Read(new SunOptions { FirstDate = "2026-06-21", LastDate = "2026-06-01" }, Today);
		Assert.Equal("Sun.LastDate", d.Error.Evidence);
		SunInput.Parsed e = SunInput.Read(new SunOptions { SeriesTimes = "09:00,xx" }, Today);
		Assert.Equal("Sun.SeriesTimes", e.Error.Evidence);
		SunInput.Parsed f = SunInput.Read(new SunOptions { FirstDate = "nonsense" }, Today);
		Assert.Equal("Sun.FirstDate", f.Error.Evidence);
	}

	[Fact]
	public void SeriesTimesAreNormalised()
	{
		Assert.True(SunInput.TryParseTimes("9:00, 12.30;18h", out List<string> t, out _));
		Assert.Equal(new[] { "09:00", "12:30", "18:00" }, t);
		Assert.False(SunInput.TryParseTimes("9:00,bad", out _, out string bad));
		Assert.Equal("bad", bad);
		Assert.True(SunInput.TryParseTimes("", out t, out _));
		Assert.Empty(t);
	}

	[Fact]
	public void MonthNamesInBothLanguages()
	{
		for (int m = 1; m <= 12; m++)
		{
			Assert.Equal(m, SunInput.MonthOf(SunText.Month(m, false)));
			Assert.Equal(m, SunInput.MonthOf(SunText.Month(m, true)));
			Assert.Equal(m, SunInput.MonthOf(SunText.Month(m, false).Substring(0, 3).ToUpperInvariant()));
		}
		Assert.Equal(0, SunInput.MonthOf("xyz"));
		Assert.Equal(0, SunInput.MonthOf("ju"));
	}
}
