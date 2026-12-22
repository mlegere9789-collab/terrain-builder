using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using Terra.Core;
using Terra.IO.Laz;

namespace Terra.IO;

public sealed class PointCloudFile : IPointCloudSource, IDisposable
{
	private readonly record struct Block(long Offset, long Bytes, int Points);

	private readonly SafeFileHandle _h;

	private readonly long _length;

	private List<LazChunkDecoder.ChunkEntry>? _chunks;

	private List<CopcNode>? _copcNodes;

	private (string H, string V, string Basis)? _crs;

	public string Path { get; }

	public LasHeader Header { get; }

	public IReadOnlyList<LasVlr> Vlrs { get; }

	public LazVlr? Laz { get; }

	public CopcInfo? Copc { get; }

	public bool IsCompressed => Laz != null;

	public bool IsCopc => Copc != null;

	public PointReadStats Stats { get; } = new PointReadStats();


	public string FormatName => $"{(IsCopc ? "COPC" : (IsCompressed ? "LAZ" : "LAS"))} {Header.VersionMajor}.{Header.VersionMinor}, point format {Header.PointFormat}";

	public long PointCount => Header.PointCount;

	/// <summary>True when the header states no bounds at all (all four horizontal limits are zero: a writer that did not set them, QC-11 m-8).</summary>
	public bool HeaderBoundsEmpty => Header.MinX == 0.0 && Header.MaxX == 0.0 && Header.MinY == 0.0 && Header.MaxY == 0.0;

	/// <summary>True when nothing states where the points are: the header bounds are empty and the file is no COPC (whose info record holds the octree cube). The file is then read for any area, never skipped.</summary>
	public bool BoundsUnknown => _measured == null && HeaderBoundsEmpty && !(Copc != null && Copc.HalfSize > 0.0);

	private PointBounds? _measured;

	/// <summary>True when the bounds of <see cref="Bounds"/> were measured from the points because the header's own were empty or did not hold the points (FixZ).</summary>
	public bool BoundsMeasured => _measured != null;

	/// <summary>
	/// A header whose bounds are empty (a writer that never set them) or wrong (they do not hold the points: bounds written in another unit, copied from another file, left from before a crop) made the file look as
	/// if it lay at the origin, so every query for the area skipped it and the file was silently treated as empty. This looks at the first points; when one lies outside the header bounds, or the bounds are empty, the
	/// whole file is read once and its true extent replaces the header's in <see cref="Bounds"/>. A file whose header agrees costs two thousand points read.
	/// </summary>
	/// <returns>True when the bounds were measured.</returns>
	public bool MeasureBoundsIfSuspect(CancellationToken ct = default(CancellationToken))
	{
		if (_measured != null)
		{
			return true;
		}
		if (Header.PointCount <= 0 || (Copc != null && Copc.HalfSize > 0.0 && !HeaderBoundsEmpty))
		{
			return false;
		}
		bool suspect = HeaderBoundsEmpty;
		if (!suspect)
		{
			PointSet sample = Read(new PointQuery { MaxPoints = 2000L, ExcludeWithheld = false }, ct);
			double tx = Math.Max(Math.Abs(Header.ScaleX) * 2.0, 1E-3);
			double ty = Math.Max(Math.Abs(Header.ScaleY) * 2.0, 1E-3);
			for (int i = 0; i < sample.Count && !suspect; i++)
			{
				suspect = sample.X[i] < Header.MinX - tx || sample.X[i] > Header.MaxX + tx || sample.Y[i] < Header.MinY - ty || sample.Y[i] > Header.MaxY + ty;
			}
		}
		if (!suspect)
		{
			return false;
		}
		PointCensus c = Census(null, ct);
		if (c.Total <= 0)
		{
			return false;
		}
		_measured = new PointBounds(c.MinX, c.MaxX, c.MinY, c.MaxY, c.MinZ, c.MaxZ);
		return true;
	}

	/// <summary>The header bounds; when they are empty, the cube of the COPC octree (an upper bound that holds every point) so that a COPC written without bounds is not read as a cloud of zero size.</summary>
	public PointBounds Bounds
	{
		get
		{
			if (_measured != null)
			{
				return _measured.Value;
			}
			if (HeaderBoundsEmpty && Copc != null && Copc.HalfSize > 0.0)
			{
				return new PointBounds(Copc.CenterX - Copc.HalfSize, Copc.CenterX + Copc.HalfSize, Copc.CenterY - Copc.HalfSize, Copc.CenterY + Copc.HalfSize, Copc.CenterZ - Copc.HalfSize, Copc.CenterZ + Copc.HalfSize);
			}
			return new PointBounds(Header.MinX, Header.MaxX, Header.MinY, Header.MaxY, Header.MinZ, Header.MaxZ);
		}
	}

	private (string H, string V, string Basis) CrsInfo
	{
		get
		{
			(string, string, string) valueOrDefault = _crs.GetValueOrDefault();
			if (!_crs.HasValue)
			{
				valueOrDefault = LasCrs.Parse(Vlrs);
				_crs = valueOrDefault;
				return valueOrDefault;
			}
			return valueOrDefault;
		}
	}

	public string Crs => CrsInfo.H;

	public string Vertical => CrsInfo.V;

	public string CrsBasis => CrsInfo.Basis;

	public bool HasClassification => true;

	public bool HasIntensity => true;

	public bool HasRgb => Header.HasRgb;

	public IReadOnlyList<LazChunkDecoder.ChunkEntry> Chunks
	{
		get
		{
			if (_chunks != null)
			{
				return _chunks;
			}
			if (Laz == null)
			{
				throw new InvalidOperationException("not a LAZ file");
			}
			long offsetToPointData = Header.OffsetToPointData;
			if (Laz.Compressor == 1)
			{
				long num = ((Header.StartOfFirstEvlr > 0) ? Header.StartOfFirstEvlr : _length);
				return _chunks = new List<LazChunkDecoder.ChunkEntry>
				{
					new LazChunkDecoder.ChunkEntry(offsetToPointData, num - offsetToPointData, Header.PointCount)
				};
			}
			long num2 = BitConverter.ToInt64(ReadAt(offsetToPointData, 8L), 0);
			if (num2 <= offsetToPointData)
			{
				num2 = BitConverter.ToInt64(ReadAt(_length - 8, 8L), 0);
				if (num2 <= offsetToPointData || num2 >= _length)
				{
					throw new TerraException(Messages.E102(offsetToPointData, _length, Path + ": the LAZ chunk table is missing"));
				}
			}
			if (num2 >= _length)
			{
				throw new TerraException(Messages.E102(num2, _length, Path + ": the LAZ chunk table lies outside the file"));
			}
			byte[] tableBytes = ReadAt(num2, Math.Min(_length - num2, 8 + Header.PointCount * 8 + 64));
			List<LazChunkDecoder.ChunkEntry> list;
			try
			{
				list = LazChunkDecoder.ReadChunkTable(Laz, tableBytes, offsetToPointData + 8, Header.PointCount);
			}
			catch (EndOfStreamException)
			{
				throw new TerraException(Messages.E102(num2, _length, Path + ": the LAZ chunk table is truncated"));
			}
			long num3 = list.Sum((LazChunkDecoder.ChunkEntry c) => c.Points);
			if (num3 != Header.PointCount)
			{
				throw new TerraException(Messages.E102(Header.PointCount, num3, $"{Path}: chunk table covers {num3} points, the header says {Header.PointCount}"));
			}
			if (list.Count > 0)
			{
				if (list[list.Count - 1].Offset + list[list.Count - 1].Bytes > num2)
				{
					throw new TerraException(Messages.E102(list[list.Count - 1].Offset + list[list.Count - 1].Bytes, num2, Path + ": chunks overlap the chunk table"));
				}
			}
			return _chunks = list;
		}
	}

	public IReadOnlyList<CopcNode> CopcNodes
	{
		get
		{
			if (_copcNodes != null)
			{
				return _copcNodes;
			}
			if (Copc == null)
			{
				throw new InvalidOperationException("not a COPC file");
			}
			List<CopcNode> list = new List<CopcNode>();
			HashSet<long> hashSet = new HashSet<long>();
			Stack<(long, long)> stack = new Stack<(long, long)>();
			stack.Push((Copc.RootHierOffset, Copc.RootHierSize));
			while (stack.Count > 0)
			{
				var (num, num2) = stack.Pop();
				if (!hashSet.Add(num))
				{
					continue;
				}
				if (num2 % 32 != 0L)
				{
					throw new TerraException(Messages.E101($"{Path}: COPC hierarchy page size {num2} is not a multiple of 32"));
				}
				byte[] array = ReadAt(num, num2);
				for (int i = 0; i < num2 / 32; i++)
				{
					Span<byte> span = array.AsSpan(i * 32, 32);
					int level = BinaryPrimitives.ReadInt32LittleEndian(span);
					ref Span<byte> reference = ref span;
					int x = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(4, reference.Length - 4));
					reference = ref span;
					int y = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(8, reference.Length - 8));
					reference = ref span;
					int z = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(12, reference.Length - 12));
					reference = ref span;
					long num3 = (long)BinaryPrimitives.ReadUInt64LittleEndian(reference.Slice(16, reference.Length - 16));
					reference = ref span;
					int num4 = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(24, reference.Length - 24));
					reference = ref span;
					int num5 = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(28, reference.Length - 28));
					if (num5 == -1)
					{
						stack.Push((num3, num4));
					}
					else if (num5 > 0)
					{
						list.Add(new CopcNode(level, x, y, z, num3, num4, num5));
					}
				}
			}
			list.Sort((CopcNode a, CopcNode b) => a.Offset.CompareTo(b.Offset));
			return _copcNodes = list;
		}
	}

	private PointCloudFile(string path, SafeFileHandle h, long length, LasHeader header, List<LasVlr> vlrs, LazVlr? laz, CopcInfo? copc)
	{
		Path = path;
		_h = h;
		_length = length;
		Header = header;
		Vlrs = vlrs;
		Laz = laz;
		Copc = copc;
	}

	public void Dispose()
	{
		_h.Dispose();
	}

	private byte[] ReadAt(long offset, long count)
	{
		if (offset < 0 || count < 0 || offset + count > _length)
		{
			throw new TerraException(Messages.E102(offset + count, _length, Path));
		}
		byte[] array = new byte[count];
		int num;
		for (int i = 0; i < count; i += num)
		{
			num = RandomAccess.Read(_h, array.AsSpan(i), offset + i);
			if (num <= 0)
			{
				throw new TerraException(Messages.E102(offset + count, offset + i, Path));
			}
		}
		Interlocked.Add(ref Stats.BytesRead, count);
		return array;
	}

	public static PointCloudFile Open(string path)
	{
		string path2 = path;
		return ReaderGuard.Run("LAS/LAZ/COPC point cloud", path2, () => OpenCore(path2));
	}

	private static PointCloudFile OpenCore(string path)
	{
		string path2 = path;
		SafeFileHandle h = FileCompat.OpenHandle(path2, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.RandomAccess);
		try
		{
			long len = RandomAccess.GetLength(h);
			byte[] array = new byte[375];
			int i;
			int num;
			for (i = 0; i < array.Length; i += num)
			{
				num = RandomAccess.Read(h, array.AsSpan(i), i);
				if (num <= 0)
				{
					break;
				}
			}
			LasHeader lasHeader = LasHeader.Parse(array.AsSpan(0, i), System.IO.Path.GetFileName(path2));
			if (lasHeader.OffsetToPointData > len || lasHeader.HeaderSize > len)
			{
				throw new TerraException(Messages.E102(lasHeader.OffsetToPointData, len, path2));
			}
			List<LasVlr> list = new List<LasVlr>();
			long num2 = lasHeader.HeaderSize;
			for (uint num3 = 0u; num3 < lasHeader.NumberOfVlrs; num3++)
			{
				if (num2 + 54 > lasHeader.OffsetToPointData)
				{
					throw new TerraException(Messages.E102(num2 + 54, lasHeader.OffsetToPointData, $"{path2}: VLR {num3} overruns the header area"));
				}
				byte[] array2 = Rd(num2, 54);
				int recordId = BinaryPrimitives.ReadUInt16LittleEndian(array2.AsSpan(18));
				int num4 = BinaryPrimitives.ReadUInt16LittleEndian(array2.AsSpan(20));
				if (num2 + 54 + num4 > lasHeader.OffsetToPointData)
				{
					throw new TerraException(Messages.E102(num2 + 54 + num4, lasHeader.OffsetToPointData, $"{path2}: VLR {num3} overruns the header area"));
				}
				list.Add(new LasVlr(Encoding.ASCII.GetString(array2, 2, 16).TrimEnd('\0'), recordId, Encoding.ASCII.GetString(array2, 22, 32).TrimEnd('\0'), Rd(num2 + 54, num4), Extended: false));
				num2 += 54 + num4;
			}
			if (lasHeader.StartOfFirstEvlr > 0 && lasHeader.NumberOfEvlrs != 0)
			{
				long num5 = lasHeader.StartOfFirstEvlr;
				for (uint num6 = 0u; num6 < lasHeader.NumberOfEvlrs; num6++)
				{
					if (num5 + 60 > len)
					{
						throw new TerraException(Messages.E102(num5 + 60, len, $"{path2}: EVLR {num6} is outside the file"));
					}
					byte[] array3 = Rd(num5, 60);
					int num7 = BinaryPrimitives.ReadUInt16LittleEndian(array3.AsSpan(18));
					long num8 = (long)BinaryPrimitives.ReadUInt64LittleEndian(array3.AsSpan(20));
					if (num8 < 0 || num5 + 60 + num8 > len)
					{
						throw new TerraException(Messages.E102(num5 + 60 + num8, len, $"{path2}: EVLR {num6} extends past the end of the file"));
					}
					string text = Encoding.ASCII.GetString(array3, 2, 16).TrimEnd('\0');
					bool flag = text == "copc" && num7 == 1000;
					list.Add(new LasVlr(text, num7, Encoding.ASCII.GetString(array3, 28, 32).TrimEnd('\0'), flag ? Array.Empty<byte>() : Rd(num5 + 60, (int)num8), Extended: true));
					num5 += 60 + num8;
				}
			}
			LazVlr lazVlr = null;
			LasVlr lasVlr = list.FirstOrDefault((LasVlr v) => v.UserId == "laszip encoded" && v.RecordId == 22204);
			if (lasVlr != null)
			{
				try
				{
					lazVlr = LazVlr.Parse(lasVlr.Data);
				}
				catch (NotSupportedException ex)
				{
					throw new TerraException(Messages.E110(ex.Message, path2));
				}
				if (lazVlr.RecordSize != lasHeader.RecordLength)
				{
					throw new TerraException(Messages.E102(lasHeader.RecordLength, lazVlr.RecordSize, path2 + ": LASzip item sizes do not add up to the point record length"));
				}
			}
			else
			{
				if (lasHeader.CompressionFlagInFormat)
				{
					throw new TerraException(Messages.E102(0L, 0L, path2 + ": marked as compressed but the LASzip VLR is missing"));
				}
				if (lasHeader.PointCount * lasHeader.RecordLength + lasHeader.OffsetToPointData > len)
				{
					throw new TerraException(Messages.E102(lasHeader.PointCount * lasHeader.RecordLength + lasHeader.OffsetToPointData, len, path2));
				}
			}
			if (lasHeader.RecordLength < lasHeader.MinimumRecordLength)
			{
				throw new TerraException(Messages.E101($"{path2}: point record length {lasHeader.RecordLength} is shorter than format {lasHeader.PointFormat} needs"));
			}
			CopcInfo copc = null;
			LasVlr lasVlr2 = list.FirstOrDefault((LasVlr v) => v.UserId == "copc" && v.RecordId == 1 && !v.Extended);
			bool flag2 = lasVlr2 != null && lazVlr != null && lasVlr2.Data.Length >= 160;
			if (flag2)
			{
				int pointFormat = lasHeader.PointFormat;
				bool flag3 = (uint)(pointFormat - 6) <= 2u;
				flag2 = flag3;
			}
			if (flag2)
			{
				byte[] data = lasVlr2.Data;
				copc = new CopcInfo(BitConverter.ToDouble(data, 0), BitConverter.ToDouble(data, 8), BitConverter.ToDouble(data, 16), BitConverter.ToDouble(data, 24), BitConverter.ToDouble(data, 32), BitConverter.ToInt64(data, 40), BitConverter.ToInt64(data, 48), BitConverter.ToDouble(data, 56), BitConverter.ToDouble(data, 64));
			}
			return new PointCloudFile(path2, h, len, lasHeader, list, lazVlr, copc);
			byte[] Rd(long o, int n)
			{
				if (n < 0 || o < 0 || o + n > len)
				{
					throw new TerraException(Messages.E102(o + n, len, path2));
				}
				byte[] array4 = new byte[n];
				int num9;
				for (int j = 0; j < n; j += num9)
				{
					num9 = RandomAccess.Read(h, array4.AsSpan(j), o + j);
					if (num9 <= 0)
					{
						throw new TerraException(Messages.E102(o + n, len, path2));
					}
				}
				return array4;
			}
		}
		catch
		{
			h.Dispose();
			throw;
		}
	}

	private IEnumerable<Block> RawBlocks()
	{
		long rl = Header.RecordLength;
		long j = Header.PointCount;
		long per = 65536L;
		for (long i = 0L; i < j; i += per)
		{
			int num = (int)Math.Min(per, j - i);
			yield return new Block(Header.OffsetToPointData + i * rl, num * rl, num);
		}
	}

	/// <summary>False when a compressed block claims more points than its bytes can hold: the output (points x record length) is allocated at the claimed size, so it is bounded by a multiple of the block's own size (QC10-05).</summary>
	internal static bool BlockClaimIsPossible(int points, long compressedBytes, int recordLength)
	{
		return points >= 0 && points <= 16000000 && points <= 20000 * (compressedBytes + 64) && (long)points * (long)recordLength <= InflateBudget.PartLimit(compressedBytes);
	}

	private byte[] DecodeBlock(Block b)
	{
		int recordLength = Header.RecordLength;
		if (Laz == null)
		{
			return ReadAt(b.Offset, b.Bytes);
		}
		if (!BlockClaimIsPossible(b.Points, b.Bytes, recordLength))
		{
			throw new TerraException(Messages.E102(b.Bytes, b.Bytes, System.FormattableString.Invariant($"{Path}: block at byte {b.Offset} claims {b.Points:N0} points in {b.Bytes:N0} compressed bytes")));
		}
		byte[] array = ReadAt(b.Offset, b.Bytes);
		byte[] array2 = new byte[(long)b.Points * (long)recordLength];
		try
		{
			LazChunkDecoder.Decode(Laz, array, 0, array.Length, b.Points, array2);
			return array2;
		}
		catch (Exception ex) when (((ex is EndOfStreamException || ex is InvalidDataException || ex is IndexOutOfRangeException || ex is ArgumentException) ? 1 : 0) != 0)
		{
			throw new TerraException(new Msg("E102", Severity.Block, "The file is damaged or incomplete (a compressed point block cannot be decoded).", System.FormattableString.Invariant($"{Path}: block at byte {b.Offset}, {b.Points:N0} points: {ex.Message}"), "Download it again."));
		}
	}

	private IEnumerable<Block> SelectBlocks(PointQuery? q)
	{
		if (Laz == null)
		{
			return RawBlocks();
		}
		if (Copc != null)
		{
			List<Block> list = new List<Block>();
			{
				foreach (CopcNode copcNode in CopcNodes)
				{
					Interlocked.Increment(ref Stats.CopcNodesVisited);
					if (q != null)
					{
						int? maxCopcLevel = q.MaxCopcLevel;
						if (maxCopcLevel.HasValue)
						{
							int valueOrDefault = maxCopcLevel.GetValueOrDefault();
							if (copcNode.Level > valueOrDefault)
							{
								continue;
							}
						}
						var (num, num2, num3, num4) = copcNode.Box(Copc);
						if (num3 < q.XMin || num > q.XMax || num4 < q.YMin || num2 > q.YMax)
						{
							continue;
						}
					}
					list.Add(new Block(copcNode.Offset, copcNode.ByteSize, copcNode.PointCount));
				}
				return list;
			}
		}
		return Chunks.Select((LazChunkDecoder.ChunkEntry c) => new Block(c.Offset, c.Bytes, (int)c.Points));
	}

	private void ForEachBlock(IEnumerable<Block> blocks, Action<byte[], int> consume, CancellationToken ct, Func<bool>? stop = null)
	{
		Action<byte[], int> consume2 = consume;
		int par = Math.Max(1, Math.Min(Environment.ProcessorCount, 8));
		List<Block> batch = new List<Block>(par);
		foreach (Block block in blocks)
		{
			ct.ThrowIfCancellationRequested();
			if (stop != null && stop())
			{
				break;
			}
			batch.Add(block);
			if (batch.Count == par)
			{
				Flush();
			}
		}
		if (stop == null || !stop())
		{
			Flush();
		}
		void Flush()
		{
			if (batch.Count != 0)
			{
				byte[][] res = new byte[batch.Count][];
				if (batch.Count == 1)
				{
					res[0] = DecodeBlock(batch[0]);
				}
				else
				{
					TerraException ex2 = default(TerraException);
					try
					{
						Parallel.For(0, batch.Count, new ParallelOptions
						{
							MaxDegreeOfParallelism = par,
							CancellationToken = ct
						}, delegate(int i)
						{
							res[i] = DecodeBlock(batch[i]);
						});
					}
					catch (AggregateException ex) when (((Func<bool>)delegate
					{
						// Could not convert BlockContainer to single expression
						ex2 = ex.InnerExceptions.OfType<TerraException>().FirstOrDefault();
						return ex2 != null;
					}).Invoke())
					{
						throw ex2;
					}
				}
				for (int j = 0; j < batch.Count; j++)
				{
					Interlocked.Increment(ref Stats.BlocksDecoded);
					Interlocked.Add(ref Stats.PointsDecoded, batch[j].Points);
					consume2(res[j], batch[j].Points);
				}
				batch.Clear();
			}
		}
	}

	private void Parse(ReadOnlySpan<byte> r, out double x, out double y, out double z, out byte cls, out byte rn, out byte nr, out ushort inten, out bool withheld)
	{
		LasHeader header = Header;
		x = (double)BinaryPrimitives.ReadInt32LittleEndian(r) * header.ScaleX + header.OffsetX;
		ref ReadOnlySpan<byte> reference = ref r;
		y = (double)BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(4, reference.Length - 4)) * header.ScaleY + header.OffsetY;
		reference = ref r;
		z = (double)BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(8, reference.Length - 8)) * header.ScaleZ + header.OffsetZ;
		reference = ref r;
		inten = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(12, reference.Length - 12));
		if (header.IsLegacyFormat)
		{
			byte b = r[14];
			rn = (byte)(b & 7u);
			nr = (byte)((uint)(b >> 3) & 7u);
			cls = (byte)(r[15] & 0x1Fu);
			withheld = (r[15] & 0x80) != 0;
		}
		else
		{
			byte b2 = r[14];
			rn = (byte)(b2 & 0xFu);
			nr = (byte)(b2 >> 4);
			cls = r[16];
			withheld = (r[15] & 4) != 0;
		}
	}

	public byte[] ReadAllRecords(CancellationToken ct = default(CancellationToken))
	{
		long num = Header.PointCount * Header.RecordLength;
		if (num > int.MaxValue)
		{
			throw new TerraException(Messages.E110("a point cloud of more than 2 GB of records cannot be read at once", Path));
		}
		byte[] all = new byte[num];
		int pos = 0;
		ForEachBlock(SelectBlocks(null), delegate(byte[] rec, int count)
		{
			Buffer.BlockCopy(rec, 0, all, pos, count * Header.RecordLength);
			pos += count * Header.RecordLength;
		}, ct);
		return all;
	}

	public PointSet Read(PointQuery? q = null, CancellationToken ct = default(CancellationToken))
	{
		PointQuery q2 = q;
		return ReaderGuard.Run("LAS/LAZ/COPC point cloud", Path, () => ReadCore(q2, ct));
	}

	private PointSet ReadCore(PointQuery? q, CancellationToken ct)
	{
		PointQuery q2 = q;
		if (q2 == null)
		{
			q2 = new PointQuery();
		}
		PointSet set = new PointSet();
		int rs = Header.RecordLength;
		bool[] want = null;
		if (q2.Classes != null)
		{
			want = new bool[256];
			foreach (int @class in q2.Classes)
			{
				if (@class >= 0 && @class < 256)
				{
					want[@class] = true;
				}
			}
		}
		ForEachBlock(SelectBlocks(q2), delegate(byte[] rec, int count)
		{
			for (int i = 0; i < count; i++)
			{
				if (set.Count >= q2.MaxPoints)
				{
					break;
				}
				Parse(rec.AsSpan(i * rs, rs), out var x, out var y, out var z, out var cls, out var rn, out var nr, out var inten, out var withheld);
				if (!(x < q2.XMin) && !(x > q2.XMax) && !(y < q2.YMin) && !(y > q2.YMax) && (want == null || want[cls]) && (!withheld || !q2.ExcludeWithheld) && (q2.Inside == null || q2.Inside(x, y)))
				{
					set.Add(x, y, z, cls, rn, nr, inten);
				}
			}
		}, ct, () => set.Count >= q2.MaxPoints);
		Stats.PointsKept += set.Count;
		return set;
	}

	public PointCensus Census(PointQuery? q = null, CancellationToken ct = default(CancellationToken))
	{
		PointQuery q2 = q;
		return ReaderGuard.Run("LAS/LAZ/COPC point cloud", Path, () => CensusCore(q2, ct));
	}

	private PointCensus CensusCore(PointQuery? q, CancellationToken ct)
	{
		PointQuery q2 = q;
		PointCensus c = new PointCensus();
		int rs = Header.RecordLength;
		ForEachBlock(SelectBlocks(q2), delegate(byte[] rec, int count)
		{
			for (int i = 0; i < count; i++)
			{
				Parse(rec.AsSpan(i * rs, rs), out var x, out var y, out var z, out var cls, out var rn, out var _, out var _, out var withheld);
				if (q2 == null || (!(x < q2.XMin) && !(x > q2.XMax) && !(y < q2.YMin) && !(y > q2.YMax) && (q2.Inside == null || q2.Inside(x, y))))
				{
					c.Total++;
					c.ByClass[cls]++;
					c.ByReturn[rn & 0xF]++;
					if (rn == 1)
					{
						c.FirstReturns++;
					}
					if (withheld)
					{
						c.Withheld++;
					}
					if (x < c.MinX)
					{
						c.MinX = x;
					}
					if (x > c.MaxX)
					{
						c.MaxX = x;
					}
					if (y < c.MinY)
					{
						c.MinY = y;
					}
					if (y > c.MaxY)
					{
						c.MaxY = y;
					}
					if (z < c.MinZ)
					{
						c.MinZ = z;
					}
					if (z > c.MaxZ)
					{
						c.MaxZ = z;
					}
				}
			}
		}, ct);
		if (q2 != null && Compat.IsFinite(q2.XMin) && Compat.IsFinite(q2.XMax) && Compat.IsFinite(q2.YMin) && Compat.IsFinite(q2.YMax))
		{
			c.AreaM2 = (q2.XMax - q2.XMin) * (q2.YMax - q2.YMin);
		}
		else
		{
			// the header's extent; a file that states none (zeros) is measured by the points that were just counted
			c.AreaM2 = ((HeaderBoundsEmpty || _measured != null) && c.Total > 0L) ? Math.Max(0.0, c.MaxX - c.MinX) * Math.Max(0.0, c.MaxY - c.MinY) : Header.ExtentArea;
		}
		return c;
	}
}
