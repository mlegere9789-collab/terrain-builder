using System;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Verify;

namespace Terra.RhinoBuild;

public static class ReimportMeasure
{
	public static double FileTolerance(double[] vertices, bool singlePrecision)
	{
		double num = 0.0;
		foreach (double value in vertices)
		{
			num = Math.Max(num, Math.Abs(value));
		}
		if (!singlePrecision)
		{
			return Math.Max(1E-12, 1E-14 * num);
		}
		return num * 1.2E-07;
	}

	public static RoundTripError Measure(string format, string path, long bytes, double[] origV, int[] origT, int topTriangles, double[] backV, int[] backT, bool backHadQuads, bool isSolid, IElevationSource src, Aoi aoi, ModelTransform xf, double effectiveError, double vertexTol, bool unitsOk, string unitsDetail, string precision, string note = "")
	{
		MeshData m = new MeshData(origV, origT);
		MeshData m2 = new MeshData(backV, backT);
		double num = MeshCompare.VertexDeviation(MeshCompare.UsedVertices(m), MeshCompare.UsedVertices(m2));
		double num2 = double.NaN;
		double num3 = double.NaN;
		double num4 = 0.0;
		double num5 = 0.0;
		if (isSolid)
		{
			num2 = MeshWeld.VolumeAndClosure(m).volume;
			num3 = MeshWeld.VolumeAndClosure(m2).volume;
			num4 = ((num2 != 0.0) ? (Math.Abs(num3 - num2) / Math.Abs(num2)) : Math.Abs(num3 - num2));
			double num6 = MeshCompare.SurfaceArea(m);
			num5 = 1E-12 + ((vertexTol > 0.0 && num2 != 0.0) ? (1.02 * vertexTol * num6 / Math.Abs(num2)) : 0.0);
		}
		int[] tris = ((isSolid && topTriangles > 0 && !backHadQuads && topTriangles * 3 <= backT.Length) ? Compat.SliceTo(backT, 3 * topTriangles) : backT);
		NodeCheck nodeCheck = Verifier.ResampleNodes(src, aoi, backV, tris, xf, null, vertexTol);
		double num7 = Math.Max(nodeCheck.MaxAbs, (nodeCheck.UncoveredUnexpected > 0) ? double.PositiveInfinity : 0.0);
		if (backV.Any((double x) => !Compat.IsFinite(x)))
		{
			num7 = double.PositiveInfinity;
		}
		double num8 = effectiveError + vertexTol / Verifier.HeightFactor(xf);
		int num9 = origT.Length / 3;
		int num10 = backT.Length / 3;
		bool flag = num9 == num10;
		bool passed = num7 <= num8 && num <= vertexTol && (!isSolid || num4 <= num5) && flag && unitsOk;
		if (!flag)
		{
			note += Terra.Core.Localization.F("rm.facechange", num9.ToString(System.Globalization.CultureInfo.InvariantCulture), num10.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}
		if (nodeCheck.UncoveredUnexpected > 0)
		{
			note += Terra.Core.Localization.F("rm.uncovered", nodeCheck.UncoveredUnexpected.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}
		return new RoundTripError(format, path, bytes, num9, num10, num, vertexTol, num2, num3, num4, num5, num7, num8, unitsOk, unitsDetail, precision, passed, Terra.Core.Localization.F("rm.summary", nodeCheck.Covered.ToString(System.Globalization.CultureInfo.InvariantCulture), note).Trim());
	}

	public static RoundTripError Measure(PipelineResult res, ModelPart part, string format, string path, long bytes, double[] backV, int[] backT, bool backHadQuads, bool singlePrecision, bool unitsOk, string unitsDetail)
	{
		RoundTripError roundTripError = ReimportVerifier.Verify(ReimportModel.Of(res, part), vertexToleranceModelUnits: FileTolerance(part.Vertices, singlePrecision), heightToleranceMetres: (part.Surface.ModeLabel == "ADAPTIVE") ? part.EffectiveError : 0.0, format: format, path: path, imported: new MeshData(backV, backT), units: null, unitsMatch: unitsOk, unitsDetail: unitsDetail, precision: Terra.Core.Localization.T(singlePrecision ? "rm.prec.single" : "rm.prec.double"), note: backHadQuads ? Terra.Core.Localization.T("rm.quads") : "");
		return roundTripError with
		{
			Bytes = ((bytes > 0) ? bytes : roundTripError.Bytes)
		};
	}

	public static ExportResult ToResult(RoundTripError t, string format)
	{
		return new ExportResult(t.File, format, t.MaxNodeDeviation, t.NodeTolerance, t.Passed, t.File + ".provenance.json", t.File + ".report.html", null)
		{
			RoundTrip = t,
			Reverified = true
		};
	}
}
