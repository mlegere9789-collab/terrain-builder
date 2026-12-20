using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Surface;

namespace Terra.Verify;

public sealed record VerificationReport(string Mode, ModelTransform Transform, double Tolerance, NodeCheck Nodes, TopologyReport Topology, double VolumeMesh, double VolumeIndependent, double VolumeRelDiff, bool VolumeApplicable, string GeometryHash, IReadOnlyList<Guarantee> Guarantees, IReadOnlyList<string> Notes, DateTime StampUtc, SolidMeasures? MeshMeasures = null, SolidMeasures? IndependentMeasures = null, IReadOnlyList<ReportTable>? Tables = null)
{
	public bool Verified => Guarantees.All((Guarantee g) => !g.Failed);

	public string StatusBadge
	{
		get
		{
			if (!Verified)
			{
				return "FAILED VERIFICATION";
			}
			return "VERIFIED";
		}
	}
}
