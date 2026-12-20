using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Geodesy;
using Terra.UI;

namespace Terra.Plugin;

public sealed class TerrainLocate : TerraCommand
{
	public override string EnglishName => "TerrainLocate";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Expected O, but got Unknown
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Invalid comparison between Unknown and I4
		//IL_01fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0201: Unknown result type (might be due to invalid IL or missing references)
		//IL_0204: Invalid comparison between Unknown and I4
		//IL_03e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_005b: Expected O, but got Unknown
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_0070: Invalid comparison between Unknown and I4
		//IL_023d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0244: Expected O, but got Unknown
		//IL_0273: Unknown result type (might be due to invalid IL or missing references)
		//IL_0279: Invalid comparison between Unknown and I4
		//IL_0139: Unknown result type (might be due to invalid IL or missing references)
		Loc.French = Help.French;
		GetString val = new GetString();
		((GetBaseClass)val).SetCommandPrompt("Position (for example 43.759875, 7.463186  or  43°45'35.6\"N 7°27'47.5\"E  or  1059291.96 6305807.22), or a place name with the Online option");
		int num = ((GetBaseClass)val).AddOption("Online");
		GetResult literalString = val.GetLiteralString();
		Job job = TerraPlugin.Instance.LoadDefaults();
		LocationFix locationFix = null;
		if ((int)literalString == 3 && ((GetBaseClass)val).Option().Index == num)
		{
			GetString val2 = new GetString();
			((GetBaseClass)val2).SetCommandPrompt("Place name (sent to OpenStreetMap Nominatim; Geocoding by Nominatim, data (c) OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright))");
			if ((int)val2.GetLiteralString() != 13)
			{
				return (Result)1;
			}
			try
			{
				CancellationTokenSource pcts;
				using (HttpClientGet http = new HttpClientGet())
				{
					NominatimGeocoder geo = new NominatimGeocoder(http, new GeocoderOptions
					{
						OnlineLookupEnabled = true
					});
					string query = ((GetBaseClass)val2).StringResult();
					pcts = new CancellationTokenSource();
					try
					{
						RhinoApp.EscapeKeyPressed += OnPlaceEsc;
						IReadOnlyList<GeoPlace> result;
						try
						{
							Task<IReadOnlyList<GeoPlace>> task = Task.Run(() => geo.SearchAsync(query, pcts.Token));
							while (!task.IsCompleted)
							{
								RhinoApp.Wait();
								Thread.Sleep(50);
							}
							result = task.GetAwaiter().GetResult();
						}
						finally
						{
							RhinoApp.EscapeKeyPressed -= OnPlaceEsc;
						}
						if (result.Count == 0)
						{
							RhinoApp.WriteLine("No place found.");
							return (Result)3;
						}
						locationFix = result[0].ToFix();
						RhinoApp.WriteLine($"Found: {result[0]}");
					}
					finally
					{
						if (pcts != null)
						{
							((IDisposable)pcts).Dispose();
						}
					}
				}
				void OnPlaceEsc(object? s, EventArgs e)
				{
					pcts.Cancel();
				}
			}
			catch (Exception ex) when (((ex is TerraException || ex is HttpRequestException || ex is TaskCanceledException) ? 1 : 0) != 0)
			{
				RhinoApp.WriteLine("Place search failed: " + ex.Message);
				return (Result)3;
			}
		}
		else
		{
			if ((int)literalString != 13)
			{
				return (Result)1;
			}
			if (!LocationParser.TryParse(((GetBaseClass)val).StringResult(), out LocationFix fix, out string error))
			{
				RhinoApp.WriteLine(error?.ToString() ?? "Position not understood.");
				return (Result)3;
			}
			locationFix = fix;
		}
		GetNumber val3 = new GetNumber();
		((GetBaseClass)val3).SetCommandPrompt("Side of the square area in metres");
		((GetBaseClass)val3).SetDefaultNumber(100.0);
		val3.SetLowerLimit(1.0, false);
		if ((int)val3.Get() == 4)
		{
			job.Aoi = locationFix.ToAoi(((GetBaseClass)val3).Number(), ((GetBaseClass)val3).Number());
			job.Document.AoiCurveId = "";
			TerraPlugin.Instance.SaveDefaults(job);
			RhinoApp.WriteLine($"{locationFix.Description}. {Ui.CrsLabel(doc)} X {locationFix.X:F2} Y {locationFix.Y:F2}. Area X {job.Aoi.XMin:F1}..{job.Aoi.XMax:F1}, Y {job.Aoi.YMin:F1}..{job.Aoi.YMax:F1}. {string.Join(" ", locationFix.Notes)}");
			return (Result)0;
		}
		return (Result)1;
	}
}
