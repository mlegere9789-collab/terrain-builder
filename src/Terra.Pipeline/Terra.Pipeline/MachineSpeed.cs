using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using Terra.Core;
using Terra.Style;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public sealed record MachineSpeed(double ExactPerNode, double ScanPerNode, double InsertPerVertex, double VerifyPerNode, double AfterPerFace, double SensitivityPerNode = 2.5E-07)
{
	public static MachineSpeed Default { get; } = new MachineSpeed(4.5E-07, 3.5E-07, 1.2E-05, 9E-07, 1.1E-06);


	public static MachineSpeed Current => _current ?? (_current = Calibrate());

	private static MachineSpeed? _current;

	public static void Use(MachineSpeed? speed)
	{
		_current = speed;
	}

	public static MachineSpeed Calibrate()
	{
		GridInfo info = new GridInfo(1059000.0, 6306000.0, 0.5, -0.5, 301, 301, -9999f, "EPSG:2154", "EPSG:5720");
		float[] array = new float[90601];
		uint num = 12345u;
		for (int i = 0; i < 301; i++)
		{
			for (int j = 0; j < 301; j++)
			{
				num = num * 1664525 + 1013904223;
				array[i * 301 + j] = (float)(20.0 + 6.0 * Math.Sin((double)j * 0.09) + 4.0 * Math.Cos((double)i * 0.05) + 0.05 * ((double)(num >> 8) / 16777216.0 - 0.5));
			}
		}
		ArraySource src = new ArraySource(info, array);
		Aoi aoi = Aoi.Rect(info.X0, info.Y(300), info.X(300), info.Y0);
		using (Cancel.Scope(default(CancellationToken)))
		{
			SurfaceOptions so = new SurfaceOptions
			{
				FaceBudget = long.MaxValue
			};
			ExactGrid.Build(src, aoi, so);
			AdaptiveTin.Build(src, aoi, new SurfaceOptions
			{
				MaxError = 0.02,
				FaceBudget = long.MaxValue
			});
			SurfaceResult ex = null;
			SurfaceResult a2 = null;
			SurfaceResult a3 = null;
			double num2 = Math.Min(Time(delegate
			{
				ex = ExactGrid.Build(src, aoi, so);
			}), Time(delegate
			{
				ex = ExactGrid.Build(src, aoi, so);
			}));
			double num3 = Math.Min(Time(delegate
			{
				a3 = AdaptiveTin.Build(src, aoi, new SurfaceOptions
				{
					MaxError = 0.5,
					FaceBudget = long.MaxValue
				});
			}), Time(delegate
			{
				a3 = AdaptiveTin.Build(src, aoi, new SurfaceOptions
				{
					MaxError = 0.5,
					FaceBudget = long.MaxValue
				});
			}));
			double num4 = Math.Min(Time(delegate
			{
				a2 = AdaptiveTin.Build(src, aoi, new SurfaceOptions
				{
					MaxError = 0.02,
					FaceBudget = long.MaxValue
				});
			}), Time(delegate
			{
				a2 = AdaptiveTin.Build(src, aoi, new SurfaceOptions
				{
					MaxError = 0.02,
					FaceBudget = long.MaxValue
				});
			}));
			After(a3);
			double num5 = Math.Min(After(ex), After(ex));
			double num6 = Math.Min(After(a3), After(a3));
			double num7 = 90601.0;
			double num8 = 1200.0;
			double num9 = Math.Max(1.0, (double)a2.VertexCount - num8);
			double num10 = Math.Max(0.0, (double)a3.VertexCount - num8);
			double num11 = Math.Max(1E-07, (num4 - num3) / Math.Max(1.0, num9 - num10));
			double scanPerNode = Math.Max(1E-08, (num3 - num10 * num11) / num7);
			double num12 = (double)ex.TriangleCount + 3.0 * num8 - 2.0;
			double num13 = (double)a3.TriangleCount + 3.0 * num8 - 2.0;
			double num14 = Math.Max(1E-08, (num5 - num6) / Math.Max(1.0, num12 - num13));
			double verifyPerNode = Math.Max(1E-08, (num6 - num13 * num14) / num7);
			double sensitivityPerNode = Math.Max(1E-08, Time(delegate
			{
				SensitivityMath.Compute(src, aoi);
			}) / num7);
			return new MachineSpeed(Math.Max(1E-08, num2 / num7), scanPerNode, num11, verifyPerNode, num14, sensitivityPerNode);
		}
		double After(SurfaceResult s)
		{
			SurfaceResult s2 = s;
			return Time(delegate
			{
				SolidResult solidResult = SolidBuilder.Build(s2, new SolidOptions
				{
					BaseElevation = -5.0
				});
				Verifier.Verify(src, aoi, solidResult.Vertices, solidResult.Triangles, new ModelTransform(), new VerifyContext
				{
					Mode = "EXACT"
				}, expectSolid: true);
				VertexColors.Compute(solidResult.Vertices, solidResult.Triangles, new StyleOptions(), ColorMode.HypsoHillshade, 10.0, 30.0);
			});
		}
		static double Time(Action a)
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			a();
			return stopwatch.Elapsed.TotalSeconds;
		}
	}

	[CompilerGenerated]
	private MachineSpeed(MachineSpeed original)
	{
		ExactPerNode = original.ExactPerNode;
		ScanPerNode = original.ScanPerNode;
		InsertPerVertex = original.InsertPerVertex;
		VerifyPerNode = original.VerifyPerNode;
		AfterPerFace = original.AfterPerFace;
		SensitivityPerNode = original.SensitivityPerNode;
	}
}
