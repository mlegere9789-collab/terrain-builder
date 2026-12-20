using System;
using Terra.Core;

namespace Terra.Pipeline;

/// <summary>
/// What the wizard offers a person who needs data (QC-4 M-4). The path that works anywhere on Earth, "Find data for my place", is always there; the download of one national agency
/// (IGN France) is offered only when the area is inside what that agency covers; the Online data switch is reachable from the same place, with the consent text.
/// The decisions are made here, without Rhino, so that they can be tested exactly.
/// </summary>
public static class DataStartModel
{
	/// <summary>What the data card shows.</summary>
	/// <param name="ShowFind">The neutral finder button. Always true: it works for any place.</param>
	/// <param name="FindIsPrimary">True when there is no data yet: the finder is the first thing to press.</param>
	/// <param name="ShowIgn">The IGN France download button: only when the area is inside metropolitan France.</param>
	/// <param name="ShowOnlineSwitch">The Online data check box: always true, so a person can allow the finder and the downloads from where they are.</param>
	/// <param name="OnlineOn">The switch now.</param>
	/// <param name="HintKey">The string-table key of the sentence that says what to do next.</param>
	/// <param name="ConsentKey">The string-table key of the sentence about what is sent; empty when the switch is on and nothing needs saying.</param>
	public sealed record Card(bool ShowFind, bool FindIsPrimary, bool ShowIgn, bool ShowOnlineSwitch, bool OnlineOn, string HintKey, string ConsentKey);

	/// <summary>The French agency's service covers metropolitan France only, and the area is read in the coordinate system the job names.</summary>
	public static bool InIgnCoverage(Job job)
	{
		if (job == null || job.Aoi == null)
		{
			return false;
		}
		return IgnAccess.TryBox(job, out _, out _, out _, out _, out _);
	}

	public static Card Decide(Job job, bool hasData, bool onlineData)
	{
		bool ign = InIgnCoverage(job);
		string hint;
		if (!hasData)
		{
			hint = onlineData ? "finddata.hint.nodata" : "finddata.hint.nodata.off";
		}
		else
		{
			hint = "finddata.hint.havedata";
		}
		return new Card(ShowFind: true, FindIsPrimary: !hasData, ShowIgn: ign, ShowOnlineSwitch: true, OnlineOn: onlineData, HintKey: hint, ConsentKey: onlineData ? "" : "finddata.consent");
	}

	/// <summary>What the IGN download does for a job: the area is checked first and the gate second, so that a person outside France is told so before anything is said about the internet (QC-4 M-4).</summary>
	public enum IgnStep
	{
		/// <summary>The area is not usable by the IGN service: say why (E1124, E1125, E130) and stop.</summary>
		RefuseArea,
		/// <summary>The area is fine but Online data is off: say the switch is off (W1044) and stop.</summary>
		RefuseOffline,
		/// <summary>Go on: ask the product, then record the contact right before the request.</summary>
		Proceed
	}

	public static IgnStep IgnDownloadStep(Job job, bool onlineOpen)
	{
		if (!InIgnCoverage(job))
		{
			return IgnStep.RefuseArea;
		}
		return onlineOpen ? IgnStep.Proceed : IgnStep.RefuseOffline;
	}
}
