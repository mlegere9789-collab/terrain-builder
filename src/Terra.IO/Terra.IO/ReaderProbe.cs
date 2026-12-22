using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public static class ReaderProbe
{
	/// <summary>SHA-256 of the node values (32-bit floats, row by row) of the SYNTHETIC tutorial tile Synthetic_UTM35S_metres.tif that the plug-in carries for its self-test.</summary>
	public const string TutorialGridSha256 = "92a9d0d298dfd3e092d4fe86348cbc77042b5e72b534a4c2ce0bba80537c0906";

	public const int TutorialCols = 120;

	public const int TutorialRows = 120;

	public const string CopcPointsSha256 = "560c0cf6ffe6f22ce889b359540bba65bb3fe0060bc2cb08a0ea40cfe8f4813f";

	public const int CopcNodes = 21;

	public const int CopcPoints = 4600;

	public static ReaderProbeResult GeoTiff(string path)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			using GeoTiffSource geoTiffSource = new GeoTiffSource(path);
			GridInfo info = geoTiffSource.Info;
			float[] array = new float[info.NodeCount];
			geoTiffSource.Read(info.Full, array);
			using IncrementalHash incrementalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			_ = new byte[4];
			float[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				byte[] bytes = BitConverter.GetBytes(array2[i]);
				if (!BitConverter.IsLittleEndian)
				{
					Array.Reverse(bytes);
				}
				incrementalHash.AppendData(bytes);
			}
			string text = Compat.ToHexString(incrementalHash.GetHashAndReset()).ToLowerInvariant();
			bool flag = text == TutorialGridSha256 && info.Cols == TutorialCols && info.Rows == TutorialRows;
			return new ReaderProbeResult("R-06 GeoTIFF reader", flag, System.FormattableString.Invariant($"{info.Cols} x {info.Rows} nodes at {info.Step:0.###} m, {info.Horizontal} {info.Vertical}; node checksum {(flag ? (text.Substring(0, 16) + "...") : text)} {(flag ? "equals" : "DIFFERS from")} the one of the headless test suite ({TutorialGridSha256.Substring(0, Math.Min(16, TutorialGridSha256.Length))}...)"), stopwatch.Elapsed.TotalSeconds);
		}
		catch (Exception ex) when (((ex is TerraException || ex is IOException || ex is InvalidDataException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			return new ReaderProbeResult("R-06 GeoTIFF reader", Ok: false, ex.GetType().Name + ": " + ex.Message, stopwatch.Elapsed.TotalSeconds);
		}
	}

	public static ReaderProbeResult Copc(string path)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			using PointCloudFile pointCloudFile = PointCloudFile.Open(path);
			bool isCopc = pointCloudFile.IsCopc;
			int count = pointCloudFile.CopcNodes.Count;
			long totalMemory = GC.GetTotalMemory(forceFullCollection: true);
			double totalSeconds = stopwatch.Elapsed.TotalSeconds;
			PointSet pointSet = pointCloudFile.Read(new PointQuery
			{
				ExcludeWithheld = false
			});
			double num = stopwatch.Elapsed.TotalSeconds - totalSeconds;
			List<(long, long, long, int)> list = new List<(long, long, long, int)>(pointSet.Count);
			for (int i = 0; i < pointSet.Count; i++)
			{
				list.Add(((long)Math.Round(pointSet.X[i] * 1000.0), (long)Math.Round(pointSet.Y[i] * 1000.0), (long)Math.Round(pointSet.Z[i] * 1000.0), pointSet.Class[i]));
			}
			list.Sort();
			using IncrementalHash incrementalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			foreach (var item in list)
			{
				incrementalHash.AppendData(Encoding.ASCII.GetBytes(FormattableString.Invariant($"{item.Item1},{item.Item2},{item.Item3},{item.Item4};")));
			}
			string text = Compat.ToHexString(incrementalHash.GetHashAndReset()).ToLowerInvariant();
			long blocksDecoded = pointCloudFile.Stats.BlocksDecoded;
			double centerX = pointCloudFile.Copc.CenterX;
			double centerY = pointCloudFile.Copc.CenterY;
			PointSet pointSet2 = pointCloudFile.Read(new PointQuery
			{
				XMin = centerX - 40.0,
				XMax = centerX - 20.0,
				YMin = centerY - 40.0,
				YMax = centerY - 20.0,
				ExcludeWithheld = false
			});
			long num2 = pointCloudFile.Stats.BlocksDecoded - blocksDecoded;
			double value = (double)(GC.GetTotalMemory(forceFullCollection: false) - totalMemory) / 1048576.0;
			bool ok = isCopc && count == 21 && pointSet.Count == 4600 && text == "560c0cf6ffe6f22ce889b359540bba65bb3fe0060bc2cb08a0ea40cfe8f4813f" && num2 > 0 && num2 < count;
			return new ReaderProbeResult("R-07 COPC/LAZ reader", ok, System.FormattableString.Invariant($"COPC={isCopc}, {count} nodes, {pointSet.Count:N0} points in {num * 1000.0:F0} ms ({(double)pointSet.Count / Math.Max(num, 1E-09):N0} points/s), about {value:F1} MB held; points checksum {((text == "560c0cf6ffe6f22ce889b359540bba65bb3fe0060bc2cb08a0ea40cfe8f4813f") ? (text.Substring(0, 16) + "...") : text)} {((text == "560c0cf6ffe6f22ce889b359540bba65bb3fe0060bc2cb08a0ea40cfe8f4813f") ? "equals" : "DIFFERS from")} the headless one; random access: a 20 m window decoded {num2} of {count} nodes and returned {pointSet2.Count} points"), stopwatch.Elapsed.TotalSeconds);
		}
		catch (Exception ex) when (((ex is TerraException || ex is IOException || ex is InvalidDataException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			return new ReaderProbeResult("R-07 COPC/LAZ reader", Ok: false, ex.GetType().Name + ": " + ex.Message, stopwatch.Elapsed.TotalSeconds);
		}
	}
}
