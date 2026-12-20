using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.Verify;

namespace Terra.Pipeline;

public static class RebuildCheckStage
{
	internal static Action<Job, int>? SecondBuildProbe;

	public static bool Wanted(Job job, PipelineResult res, string? previousHash)
	{
		if (job.Verify.RebuildCheck == RebuildCheck.Off || !job.Verify.AfterBuild || res.Parts.Count == 0 || res.Parts.Any((ModelPart p) => p.Verification == null))
		{
			return false;
		}
		if (string.IsNullOrEmpty(previousHash))
		{
			Dictionary<string, string> expectedHashes = job.ExpectedHashes;
			if (expectedHashes == null || expectedHashes.Count <= 0)
			{
				if (res.Parts.Any((ModelPart p) => p.Verification.Guarantees.All((Guarantee g) => g.Id != "AC-8" || g.Status != "INFO")))
				{
					return false;
				}
				if (job.Verify.RebuildCheck == RebuildCheck.On)
				{
					return res.PointModel == null;
				}
				long num = 0L;
				foreach (ModelPart part in res.Parts)
				{
					num += part.Surface.Window.Count;
				}
				if (res.PointModel == null)
				{
					return num <= job.Verify.RebuildCheckMaxNodes;
				}
				return false;
			}
		}
		return false;
	}

	public static void Apply(Job job, PipelineResult res, string? previousHash, AuditOptions? ao)
	{
		if (!Wanted(job, res, previousHash))
		{
			return;
		}
		int degree = Par.Degree;
		int num = ((degree > 1) ? 1 : Math.Max(2, Environment.ProcessorCount));
		Job job2 = Job.FromJson(job.ToJson());
		job2.Verify.AfterBuild = false;
		job2.Verify.RebuildCheck = RebuildCheck.Off;
		job2.Style.ContourInterval = 0.0;
		job2.Style.BakeTexture = false;
		job2.Derived = new DerivedOptions();
		job2.Extras = new ExtrasOptions();
		job2.Images.Clear();
		job2.Document = new DocumentOptions();
		job2.Limits.MaxDegreeOfParallelism = num;
		job2.AcknowledgeAllWarnings = true;
		job2.Acknowledged = job.Acknowledged.ToList();
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		string text = null;
		try
		{
			using (Par.Scope(num))
			{
				SecondBuildProbe?.Invoke(job2, Par.Degree);
				using PipelineResult pipelineResult = PipelineRunner.RunForRebuildCheck(job2, ao, res.PreparedSource);
				foreach (ModelPart part in pipelineResult.Parts)
				{
					dictionary[part.Name] = Hashing.GeometryHash(part.Vertices, part.Triangles);
				}
			}
		}
		catch (TerraException ex)
		{
			text = ex.Msg.Text;
		}
		for (int i = 0; i < res.Parts.Count; i++)
		{
			ModelPart modelPart = res.Parts[i];
			VerificationReport verification = modelPart.Verification;
			string geometryHash = verification.GeometryHash;
			Guarantee g;
			string value;
			if (text != null)
			{
				g = new Guarantee("AC-8", "Reproducible geometry", "INFO", $"hash {geometryHash} recorded; the second build for the reproducibility check could not run ({text})");
			}
			else if (dictionary.TryGetValue(modelPart.Name, out value) && value == geometryHash)
			{
				g = new Guarantee("AC-8", "Reproducible geometry", "PASS", Bi.T($"rebuilt a second time from the same job with {num} thread(s) instead of {degree}: identical geometry hash {geometryHash.Substring(0, 16)}... (this machine and build; cross-machine is checked at release gates)", Terra.Core.FrFormat.Invariant($"reconstruit une seconde fois depuis le même job avec {num} fil(s) au lieu de {degree} : empreinte de géométrie identique {geometryHash.Substring(0, 16)}... (cette machine et cette version ; d'une machine à l'autre, c'est contrôlé aux jalons de livraison)")));
			}
			else
			{
				g = new Guarantee("AC-8", "Reproducible geometry", "FAIL", $"rebuilt a second time from the same job with {num} thread(s) instead of {degree}: hash {geometryHash.Substring(0, 16)}... vs {(dictionary.TryGetValue(modelPart.Name, out var value2) ? (value2.Substring(0, 16) + "...") : "no such part")}: the build is not deterministic");
				res.Messages.Add(Messages.E301("AC-8: " + g.Detail));
				res.Log.Error("verify", "AC-8: " + g.Detail);
			}
			modelPart.Verification = verification with
			{
				Guarantees = verification.Guarantees.Select((Guarantee x) => (!(x.Id == "AC-8")) ? x : g).ToList()
			};
			res.Log.Add("reproducibility", $"{modelPart.Name}: {g.Status} - {g.Detail}");
		}
		if (res.Messages.RemoveAll(delegate(Msg m)
		{
			string code = m.Code;
			return (code == "I501" || code == "I502") ? true : false;
		}) <= 0)
		{
			return;
		}
		foreach (ModelPart part2 in res.Parts)
		{
			if (part2.Verification.Verified)
			{
				res.Messages.Add(PipelineRunner.PassMessage(part2));
			}
		}
	}
}
