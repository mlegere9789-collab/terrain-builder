using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Grasshopper.Kernel;
using Rhino.Geometry;
using Rhino.Runtime;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;
using Terra.Style;
using Terra.Verify;

namespace Terra.Gh;

public sealed class BuildOutputs : IDisposable
{
	public bool Verified;

	public double MaxError;

	public double EffectiveError;

	public string Hash = "";

	public string Transform = "";

	public string Provenance = "";

	public List<Brep>? Patches;

	public List<Mesh> Meshes { get; } = new List<Mesh>();


	public List<string> Guarantees { get; } = new List<string>();


	public List<string> Messages { get; } = new List<string>();


	public List<string> Reports { get; } = new List<string>();


	public List<Curve> Contours { get; } = new List<Curve>();


	public List<(GH_RuntimeMessageLevel level, string text)> Notes { get; } = new List<(GH_RuntimeMessageLevel, string)>();


	public static BuildOutputs Compute(Job job, WorkContext ctx)
	{
		WorkContext ctx2 = ctx;
		Job job2 = job;
		BuildOutputs buildOutputs = new BuildOutputs();
		Progress progress = new Progress
		{
			Token = ctx2.Token,
			Report = delegate(string stage, double f)
			{
				ctx2.Step(stage, (int)Math.Round(100.0 * f), 100);
			}
		};
		PipelineResult res = PipelineRunner.Run(job2, progress);
		try
		{
			ctx2.Check("Rhino meshes");
			buildOutputs.Meshes.AddRange(res.Parts.Select((ModelPart p) => RhinoBuilders.ToMesh(p, out var _)));
			buildOutputs.Verified = res.Verified;
			buildOutputs.MaxError = ((res.Parts.Count == 0) ? 0.0 : res.Parts.Max((ModelPart p) => p.Verification?.Nodes.MaxAbs ?? 0.0));
			buildOutputs.EffectiveError = ((res.Parts.Count == 0) ? job2.Surface.MaxError : res.Parts.Max((ModelPart p) => p.EffectiveError));
			buildOutputs.Guarantees.AddRange(res.Parts.SelectMany((ModelPart p) => p.Verification?.Guarantees.Select((Guarantee g) => $"{p.Name} {g.Id} {g.Status}: {g.Detail}") ?? Enumerable.Empty<string>()));
			buildOutputs.Contours.AddRange(res.Contours.Select((Terra.Style.Polyline c) => (Curve)new PolylineCurve(((IEnumerable<(double, double, double)>)c.Points).Select((Func<(double, double, double), Point3d>)delegate((double x, double y, double z) q)
			{
				//IL_0039: Unknown result type (might be due to invalid IL or missing references)
				var (num, num2, num3) = res.Transform.Apply(q.x, q.y, q.z);
				return new Point3d(num, num2, num3);
			}))));
			buildOutputs.Hash = res.Hash;
			buildOutputs.Messages.AddRange(res.Messages.Select((Msg m) => m.ToString()));
			buildOutputs.Transform = JsonSerializer.Serialize(res.Transform);
			buildOutputs.Reports.AddRange(from q in res.Parts
				where q.Verification != null
				select ReportWriter.ToHtml(q.Verification, job2.Verify.EffectiveAttribution(), res.Log.Lines, null, res.Datum, res.Capture));
			buildOutputs.Provenance = JsonSerializer.Serialize(new
			{
				plugin = job2.Plugin,
				attribution = job2.Verify.EffectiveAttribution(),
				transform = res.Transform,
				job = JsonDocument.Parse(job2.ToJson()).RootElement,
				sources = res.Source.Provenance.Paths.Zip(res.Source.Provenance.Sha256, (string path, string sha) => new
				{
					path = path,
					sha256 = sha
				}),
				parts = res.Parts.Select((ModelPart q) => new
				{
					part = q.Name,
					hash = (q.Verification?.GeometryHash ?? ""),
					status = (q.Verification?.StatusBadge ?? "UNVERIFIED"),
					effectiveError = q.EffectiveError
				})
			}, new JsonSerializerOptions
			{
				WriteIndented = true
			});
			if (job2.Surface.Mode == SurfaceMode.NurbsPatches)
			{
				buildOutputs.Patches = new List<Brep>();
				foreach (ModelPart part in res.Parts)
				{
					try
					{
						var (collection, patchReport) = NurbsPatches.Build(part.Surface, res.Transform, Math.Max(job2.Surface.NurbsBlock, job2.Surface.NurbsDegree + 1), job2.Surface.NurbsDegree, job2.Surface.NurbsOverlap, 0.001, delegate(string what)
						{
							ctx2.Check(part.Name + ": NURBS " + what);
						});
						buildOutputs.Patches.AddRange(collection);
						buildOutputs.Notes.Add(((GH_RuntimeMessageLevel)255, part.Name + ": " + patchReport.Label));
					}
					catch (TerraException ex)
					{
						buildOutputs.Notes.Add(((GH_RuntimeMessageLevel)10, ex.Msg.ToString()));
					}
				}
			}
			return buildOutputs;
		}
		finally
		{
			if (res != null)
			{
				((IDisposable)res).Dispose();
			}
		}
	}

	public void Dispose()
	{
		foreach (Mesh mesh in Meshes)
		{
			((CommonObject)mesh).Dispose();
		}
		foreach (Curve contour in Contours)
		{
			((CommonObject)contour).Dispose();
		}
		if (Patches == null)
		{
			return;
		}
		foreach (Brep patch in Patches)
		{
			((CommonObject)patch).Dispose();
		}
	}
}
