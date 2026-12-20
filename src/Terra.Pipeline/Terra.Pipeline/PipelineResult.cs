using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.Style;
using Terra.Surface;

namespace Terra.Pipeline;

public sealed class PipelineResult : IDisposable
{
	public List<IDisposable> Handles { get; } = new List<IDisposable>();


	public DataOpsState? DataOps { get; set; }

	public Job Job { get; init; }

	public IElevationSource Source { get; set; }

	public IElevationSource OriginalSource { get; init; }

	public AuditReport Audit { get; init; }

	public ModelTransform Transform { get; init; }

	public string OriginDescription { get; init; } = "";


	public string HeightDescription { get; init; } = "";


	public DatumContext Datum { get; init; } = new DatumContext();


	public List<ModelPart> Parts { get; } = new List<ModelPart>();


	public List<Polyline> Contours { get; } = new List<Polyline>();


	public DerivedProducts Derived { get; } = new DerivedProducts();


	public BuildLog Log { get; } = new BuildLog();


	public List<Msg> Messages { get; } = new List<Msg>();


	public ExtrasResult Extras { get; } = new ExtrasResult();


	public List<LodResult> Lods { get; } = new List<LodResult>();


	public BuildEstimate? Estimate { get; set; }

	internal (IElevationSource source, AuditReport audit)? PreparedSource { get; set; }

	public SensitivityReport? Sensitivity { get; set; }

	public IReadOnlyList<DiagonalRuleRow>? RuleTable { get; set; }

	public bool Verified => Parts.All((ModelPart p) => p.Verification?.Verified ?? false);

	public DocumentActions DocumentActions => DocumentPolicy.Decide(Job.Document, Verified);

	public string? PreviousHash { get; set; }

	public ImageryOutcome? Imagery { get; set; }

	public double OriginDistanceKm { get; set; }

	public string BaseSuggestion { get; set; } = "";


	public CaptureCensus? Capture => Audit?.Census;

	public PointTinModel? PointModel { get; set; }

	public string Hash => string.Join("-", Parts.Select((ModelPart p) => p.Verification?.GeometryHash ?? ""));

	public void Dispose()
	{
		foreach (IDisposable handle in Handles)
		{
			handle.Dispose();
		}
		Handles.Clear();
		DataOps?.Dispose();
	}
}
