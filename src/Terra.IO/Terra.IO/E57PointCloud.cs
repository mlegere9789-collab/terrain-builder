using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using Terra.Core;

namespace Terra.IO;

public sealed class E57PointCloud : ScannedPointCloud
{
	private enum Kind
	{
		Float32,
		Float64,
		Int
	}

	private sealed class FieldDef
	{
		public string Name = "";

		public Kind Kind;

		public long Min;

		public long Max;

		public double Scale = 1.0;

		public double Offset;

		public int Bits;

		public bool Constant;

		public bool Unused;

		public byte[] Pending = new byte[0];

		public int PendingBytes;

		public long BitPos;

		public double[] Queue = Array.Empty<double>();

		public int Head;

		public int Tail;

		public int Available => Tail - Head;
	}

	private sealed class Scan
	{
		public long FileOffset;

		public long RecordCount;

		public List<FieldDef> Fields = new List<FieldDef>();

		public double[]? Rotation;

		public double[]? Translation;

		public double? IntensityMin;

		public double? IntensityMax;
	}

	private readonly List<Scan> _scans = new List<Scan>();

	private int _pageSize;

	private long _fileLength;

	private static readonly uint[] Crc = BuildCrc();

	private byte[]? _pageBuf;

	private long _pageNo = -1L;

	public int ScanCount => _scans.Count;

	private int Payload => _pageSize - 4;

	private static uint[] BuildCrc()
	{
		uint[] array = new uint[256];
		for (uint num = 0u; num < 256; num++)
		{
			uint num2 = num;
			for (int i = 0; i < 8; i++)
			{
				num2 = (((num2 & (true ? 1u : 0u)) != 0) ? (0x82F63B78u ^ (num2 >> 1)) : (num2 >> 1));
			}
			array[num] = num2;
		}
		return array;
	}

	public static uint Crc32C(ReadOnlySpan<byte> d)
	{
		uint num = uint.MaxValue;
		ReadOnlySpan<byte> readOnlySpan = d;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			byte b = readOnlySpan[i];
			num = Crc[(num ^ b) & 0xFF] ^ (num >> 8);
		}
		return num ^ 0xFFFFFFFFu;
	}

	public E57PointCloud(string path, InputFormatOptions? options = null)
		: base(path, options)
	{
		ReaderGuard.Run("E57 point cloud", path, ParseHeaderAndXml);
		Finish();
	}

	private long Logical(long physical)
	{
		return physical / _pageSize * Payload + physical % _pageSize;
	}

	private void ReadLogical(FileStream fs, long logical, byte[] dest, int destOff, int count)
	{
		while (count > 0)
		{
			long num = logical / Payload;
			int num2 = (int)(logical % Payload);
			if (num != _pageNo)
			{
				long num3 = num * _pageSize;
				if (num3 + _pageSize > fs.Length)
				{
					throw new TerraException(Messages.E102(num3 + _pageSize, fs.Length, base.Path + ": the E57 page lies outside the file"));
				}
				if (_pageBuf == null)
				{
					_pageBuf = new byte[_pageSize];
				}
				fs.Seek(num3, SeekOrigin.Begin);
				fs.ReadExactly(_pageBuf, 0, _pageSize);
				uint num4 = Crc32C(_pageBuf.AsSpan(0, Payload));
				uint num5 = BinaryPrimitives.ReadUInt32LittleEndian(_pageBuf.AsSpan(Payload));
				uint num6 = BinaryPrimitives.ReadUInt32BigEndian(_pageBuf.AsSpan(Payload));
				if (num4 != num5 && num4 != num6)
				{
					throw new TerraException(Messages.E102(0L, 0L, $"{base.Path}: the CRC-32C of E57 page {num} does not match: the file is damaged"));
				}
				_pageNo = num;
			}
			int num7 = Math.Min(count, Payload - num2);
			Buffer.BlockCopy(_pageBuf, num2, dest, destOff, num7);
			logical += num7;
			destOff += num7;
			count -= num7;
		}
	}

	private void ParseHeaderAndXml()
	{
		using (FileStream fileStream = new FileStream(base.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
		{
			byte[] array = new byte[48];
			if (fileStream.Read(array, 0, 48) < 48 || Encoding.ASCII.GetString(array, 0, 8) != "ASTM-E57")
			{
				throw new TerraException(Messages.E101(base.Path + ": not an E57 file"));
			}
			uint num = BinaryPrimitives.ReadUInt32LittleEndian(array.AsSpan(8));
			if (num != 1)
			{
				throw new TerraException(Messages.E110($"E57 version {num}", base.Path));
			}
			_fileLength = (long)BinaryPrimitives.ReadUInt64LittleEndian(array.AsSpan(16));
			long num2 = (long)BinaryPrimitives.ReadUInt64LittleEndian(array.AsSpan(24));
			long num3 = (long)BinaryPrimitives.ReadUInt64LittleEndian(array.AsSpan(32));
			_pageSize = (int)BinaryPrimitives.ReadUInt64LittleEndian(array.AsSpan(40));
			if (_pageSize < 8 || _pageSize > 16777216)
			{
				throw new TerraException(Messages.E101(base.Path + ": the E57 page size is not valid"));
			}
			if (_fileLength != fileStream.Length)
			{
				throw new TerraException(Messages.E102(_fileLength, fileStream.Length, base.Path + ": the E57 header gives another file length than the file has"));
			}
			if (num3 <= 0 || num3 > 268435456 || num3 > fileStream.Length || num2 <= 0 || num2 >= fileStream.Length)
			{
				throw new TerraException(Messages.E101(base.Path + ": the E57 XML section is not valid"));
			}
			if (Logical(num2) + num3 > Logical(fileStream.Length / _pageSize * _pageSize) + fileStream.Length % _pageSize)
			{
				throw new TerraException(Messages.E102(Logical(num2) + num3, fileStream.Length, base.Path + ": the E57 XML section reaches beyond the end of the file"));
			}
			byte[] array2 = new byte[num3];
			ReadLogical(fileStream, Logical(num2), array2, 0, (int)num3);
			// the XML of an E57 file is about 8 levels deep; a section nested far deeper takes the LINQ to XML loader longer than anyone waits (100,000 levels did not finish in 20 s),
			// so a linear pass over it refuses such a section first
			using (XmlReader depthScan = XmlReader.Create(new MemoryStream(array2), new XmlReaderSettings
			{
				DtdProcessing = DtdProcessing.Prohibit,
				XmlResolver = null
			}))
			{
				while (depthScan.Read())
				{
					if (depthScan.Depth > 64)
					{
						throw new TerraException(Messages.E101(base.Path + ": the E57 XML section is nested more than 64 levels deep"));
					}
				}
			}
			XDocument xDocument;
			using (XmlReader reader = XmlReader.Create(new MemoryStream(array2), new XmlReaderSettings
			{
				DtdProcessing = DtdProcessing.Prohibit,
				XmlResolver = null
			}))
			{
				xDocument = XDocument.Load(reader);
			}
			XElement? obj = xDocument.Root ?? throw new TerraException(Messages.E101(base.Path + ": the E57 XML is empty"));
			string text = CrsText.ToEpsg(obj.Elements().FirstOrDefault((XElement e) => Local(e) == "coordinateMetadata")?.Value ?? "");
			if (text.Length > 0)
			{
				base.Crs = text;
				base.CrsBasis = "E57 coordinateMetadata";
			}
			foreach (XElement item in from e in (obj.Elements().FirstOrDefault((XElement e) => Local(e) == "data3D") ?? throw new TerraException(Messages.E101(base.Path + ": the E57 file has no data3D (no point cloud)"))).Elements()
				where Local(e) == "vectorChild"
				select e)
			{
				XElement xElement = item.Elements().FirstOrDefault((XElement e) => Local(e) == "points");
				if (xElement == null || (string?)xElement.Attribute("type") != "CompressedVector")
				{
					continue;
				}
				Scan scan = new Scan
				{
					FileOffset = long.Parse(((string?)xElement.Attribute("fileOffset")) ?? "0", CultureInfo.InvariantCulture),
					RecordCount = long.Parse(((string?)xElement.Attribute("recordCount")) ?? "0", CultureInfo.InvariantCulture)
				};
				using (IEnumerator<XElement> enumerator2 = (xElement.Elements().FirstOrDefault((XElement e) => Local(e) == "prototype") ?? throw new TerraException(Messages.E101(base.Path + ": the E57 CompressedVector has no prototype"))).Elements().GetEnumerator())
				{
					FieldDef fieldDef;
					for (; enumerator2.MoveNext(); scan.Fields.Add(fieldDef))
					{
						XElement current2 = enumerator2.Current;
						if (scan.Fields.Count >= 64)
						{
							throw new TerraException(Messages.E110("an E57 prototype with more than 64 fields (a real one has fewer than 40)", base.Path));
						}
						fieldDef = new FieldDef
						{
							Name = Local(current2)
						};
						string text2 = ((string?)current2.Attribute("type")) ?? "";
						bool flag;
						switch (text2)
						{
						case "Float":
							fieldDef.Kind = ((!((((string?)current2.Attribute("precision")) ?? "double") == "single")) ? Kind.Float64 : Kind.Float32);
							fieldDef.Bits = ((fieldDef.Kind == Kind.Float32) ? 32 : 64);
							continue;
						case "Integer":
						case "ScaledInteger":
							flag = true;
							break;
						default:
							flag = false;
							break;
						}
						if (flag)
						{
							fieldDef.Kind = Kind.Int;
							fieldDef.Min = long.Parse(((string?)current2.Attribute("minimum")) ?? "-9223372036854775808", CultureInfo.InvariantCulture);
							fieldDef.Max = long.Parse(((string?)current2.Attribute("maximum")) ?? "9223372036854775807", CultureInfo.InvariantCulture);
							if (text2 == "ScaledInteger")
							{
								fieldDef.Scale = double.Parse(((string?)current2.Attribute("scale")) ?? "1", CultureInfo.InvariantCulture);
								fieldDef.Offset = double.Parse(((string?)current2.Attribute("offset")) ?? "0", CultureInfo.InvariantCulture);
							}
							if (fieldDef.Max < fieldDef.Min)
							{
								throw new TerraException(Messages.E101(base.Path + ": field " + fieldDef.Name + " has maximum below minimum"));
							}
							long num4 = fieldDef.Max - fieldDef.Min;
							int num5 = 0;
							for (ulong num6 = (ulong)num4; num6 != 0L; num6 >>= 1)
							{
								num5++;
							}
							fieldDef.Bits = num5;
							fieldDef.Constant = num5 == 0;
							continue;
						}
						throw new TerraException(Messages.E110("E57 prototype field " + fieldDef.Name + " of type " + text2, base.Path));
					}
				}
				XElement xElement2 = item.Elements().FirstOrDefault((XElement e) => Local(e) == "pose");
				if (xElement2 != null)
				{
					XElement xElement3 = xElement2.Elements().FirstOrDefault((XElement e) => Local(e) == "rotation");
					XElement xElement4 = xElement2.Elements().FirstOrDefault((XElement e) => Local(e) == "translation");
					if (xElement3 != null)
					{
						scan.Rotation = new double[4]
						{
							V(xElement3, "w"),
							V(xElement3, "x"),
							V(xElement3, "y"),
							V(xElement3, "z")
						};
					}
					if (xElement4 != null)
					{
						scan.Translation = new double[3]
						{
							V(xElement4, "x"),
							V(xElement4, "y"),
							V(xElement4, "z")
						};
					}
				}
				XElement lim = item.Elements().FirstOrDefault((XElement e) => Local(e) == "intensityLimits");
				if (lim != null)
				{
					scan.IntensityMin = L("intensityMinimum");
					scan.IntensityMax = L("intensityMaximum");
				}
				string[] @object = scan.Fields.Select((FieldDef f) => f.Name).ToArray();
				bool flag2 = new string[3] { "cartesianX", "cartesianY", "cartesianZ" }.All(((IEnumerable<string>)@object).Contains<string>);
				bool flag3 = new string[3] { "sphericalRange", "sphericalAzimuth", "sphericalElevation" }.All(((IEnumerable<string>)@object).Contains<string>);
				if (!flag2 && !flag3)
				{
					throw new TerraException(Messages.E101(base.Path + ": the E57 scan has neither cartesian nor spherical coordinates"));
				}
				_scans.Add(scan);
				double? L(string n)
				{
					string i = n;
					string text3 = lim.Elements().FirstOrDefault((XElement e) => Local(e) == i)?.Value;
					if (!string.IsNullOrWhiteSpace(text3))
					{
						return double.Parse(text3, CultureInfo.InvariantCulture);
					}
					return null;
				}
			}
			if (_scans.Count == 0)
			{
				throw new TerraException(Messages.E101(base.Path + ": the E57 file has no scan with points"));
			}
			HashSet<string> hashSet = _scans.SelectMany((Scan s) => s.Fields.Select((FieldDef f) => f.Name)).ToHashSet();
			base.HasClassification = hashSet.Contains("classification") || hashSet.Contains("class") || hashSet.Contains("pointClassification");
			base.HasIntensity = hashSet.Contains("intensity");
			base.HasRgb = hashSet.Contains("colorRed") && hashSet.Contains("colorGreen") && hashSet.Contains("colorBlue");
			long num7 = _scans.Sum((Scan s) => s.RecordCount);
			base.FormatName = FormattableString.Invariant($"E57 {_scans.Count} scan(s), {num7:N0} records");
		}
		static string Local(XElement e)
		{
			return e.Name.LocalName;
		}
		static double V(XElement? p, string n)
		{
			string j = n;
			string text4 = p?.Elements().FirstOrDefault((XElement e) => Local(e) == j)?.Value;
			if (!string.IsNullOrWhiteSpace(text4))
			{
				return double.Parse(text4, CultureInfo.InvariantCulture);
			}
			return 0.0;
		}
	}

	private void Append(FieldDef f, byte[] src, int off, int len, long maxQueued)
	{
		if (f.Unused)
		{
			return;
		}
		int num = (int)(f.BitPos >> 3);
		if (num > 0)
		{
			Buffer.BlockCopy(f.Pending, num, f.Pending, 0, f.PendingBytes - num);
			f.PendingBytes -= num;
			f.BitPos -= (long)num << 3;
		}
		if (f.Pending.Length < f.PendingBytes + len)
		{
			Array.Resize(ref f.Pending, Math.Max(f.Pending.Length * 2, f.PendingBytes + len));
		}
		Buffer.BlockCopy(src, off, f.Pending, f.PendingBytes, len);
		f.PendingBytes += len;
		if (f.Constant)
		{
			return;
		}
		long num2 = (long)f.PendingBytes * 8L;
		while (f.BitPos + f.Bits <= num2)
		{
			int num3 = (int)(f.BitPos >> 3);
			int num4 = (int)(f.BitPos & 7);
			double num5;
			if (f.Kind == Kind.Float32)
			{
				num5 = Compat.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(f.Pending.AsSpan(num3)));
			}
			else if (f.Kind == Kind.Float64)
			{
				num5 = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(f.Pending.AsSpan(num3)));
			}
			else
			{
				ulong num6 = 0uL;
				int num7 = 0;
				while (num7 < f.Bits)
				{
					int num8 = Math.Min(8 - num4, f.Bits - num7);
					ulong num9 = (ulong)((f.Pending[num3] >> num4) & ((1 << num8) - 1));
					num6 |= num9 << num7;
					num7 += num8;
					num3++;
					num4 = 0;
				}
				double num10 = ((f.Bits <= 62) ? ((double)((long)num6 + f.Min)) : ((double)((decimal)num6 + (decimal)f.Min)));
				num5 = ((f.Scale == 1.0 && f.Offset == 0.0) ? num10 : (num10 * f.Scale + f.Offset));
			}
			f.BitPos += f.Bits;
			if (f.Queue.Length == 0)
			{
				f.Queue = new double[4096];
			}
			if (f.Tail == f.Queue.Length)
			{
				if (f.Head > 0)
				{
					Array.Copy(f.Queue, f.Head, f.Queue, 0, f.Tail - f.Head);
					f.Tail -= f.Head;
					f.Head = 0;
				}
				if (f.Tail == f.Queue.Length)
				{
					Array.Resize(ref f.Queue, f.Queue.Length * 2);
				}
			}
			f.Queue[f.Tail++] = num5;
			if (f.Available > maxQueued)
			{
				throw new TerraException(Messages.E101(System.FormattableString.Invariant($"{base.Path}: the E57 byte stream of field {f.Name} holds more values than the {maxQueued:N0} records still to read")));
			}
		}
	}

	protected override void ScanCore(Sink sink, CancellationToken ct)
	{
		using FileStream fs = new FileStream(base.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
		_pageNo = -1L;
		foreach (Scan scan in _scans)
		{
			foreach (FieldDef field in scan.Fields)
			{
				field.PendingBytes = 0;
				field.BitPos = 0L;
				field.Head = (field.Tail = 0);
			}
			byte[] array = new byte[32];
			long num = Logical(scan.FileOffset);
			ReadLogical(fs, num, array, 0, 32);
			if (array[0] != 1)
			{
				throw new TerraException(Messages.E101(base.Path + ": the E57 binary section does not start with a CompressedVector header"));
			}
			long num2 = (long)BinaryPrimitives.ReadUInt64LittleEndian(array.AsSpan(8));
			long num3 = Logical((long)BinaryPrimitives.ReadUInt64LittleEndian(array.AsSpan(16)));
			long num4 = num + num2;
			long num5 = num3;
			long num6 = 0L;
			Dictionary<string, FieldDef> byName = scan.Fields.ToDictionary((FieldDef f) => f.Name);
			FieldDef fieldDef = F(new string[1] { "cartesianX" });
			FieldDef fieldDef2 = F(new string[1] { "cartesianY" });
			FieldDef fieldDef3 = F(new string[1] { "cartesianZ" });
			FieldDef fieldDef4 = F(new string[1] { "sphericalRange" });
			FieldDef fieldDef5 = F(new string[1] { "sphericalAzimuth" });
			FieldDef fieldDef6 = F(new string[1] { "sphericalElevation" });
			FieldDef fieldDef7 = F(new string[2] { "cartesianInvalidState", "sphericalInvalidState" });
			FieldDef fieldDef8 = F(new string[1] { "intensity" });
			FieldDef fieldDef9 = F(new string[3] { "classification", "class", "pointClassification" });
			FieldDef fieldDef10 = F(new string[1] { "returnIndex" });
			FieldDef fieldDef11 = F(new string[1] { "returnCount" });
			bool flag = fieldDef != null && fieldDef2 != null && fieldDef3 != null;
			List<FieldDef> list = new List<FieldDef>((!flag) ? new FieldDef[3] { fieldDef4, fieldDef5, fieldDef6 } : new FieldDef[3] { fieldDef, fieldDef2, fieldDef3 });
			FieldDef[] array2 = new FieldDef[5] { fieldDef7, fieldDef8, fieldDef9, fieldDef10, fieldDef11 };
			foreach (FieldDef fieldDef12 in array2)
			{
				if (fieldDef12 != null)
				{
					list.Add(fieldDef12);
				}
			}
			foreach (FieldDef field2 in scan.Fields)
			{
				field2.Unused = !list.Contains(field2);
			}
			byte[] array3 = new byte[6];
			while (num6 < scan.RecordCount && num5 + 4 <= num4)
			{
				ct.ThrowIfCancellationRequested();
				ReadLogical(fs, num5, array3, 0, 4);
				byte num7 = array3[0];
				int num8 = BinaryPrimitives.ReadUInt16LittleEndian(array3.AsSpan(2)) + 1;
				if (num8 < 4 || num5 + num8 > num4 + 4)
				{
					throw new TerraException(Messages.E101($"{base.Path}: E57 packet at {num5} has a length that leaves the section"));
				}
				int i;
				if (num7 == 1)
				{
					byte[] array4 = new byte[num8];
					ReadLogical(fs, num5, array4, 0, num8);
					int num9 = BinaryPrimitives.ReadUInt16LittleEndian(array4.AsSpan(4));
					if (num9 != scan.Fields.Count || 6 + 2 * num9 > num8)
					{
						throw new TerraException(Messages.E101($"{base.Path}: an E57 data packet has {num9} byte streams, the prototype has {scan.Fields.Count}"));
					}
					int num10 = 6 + 2 * num9;
					for (int k = 0; k < num9; k++)
					{
						int num11 = BinaryPrimitives.ReadUInt16LittleEndian(array4.AsSpan(6 + 2 * k));
						if (num10 + num11 > num8)
						{
							throw new TerraException(Messages.E101(base.Path + ": an E57 byte stream overruns its packet"));
						}
						Append(scan.Fields[k], array4, num10, num11, scan.RecordCount - num6 + 65536);
						num10 += num11;
					}
					int num12 = int.MaxValue;
					foreach (FieldDef item in list)
					{
						if (!item.Constant)
						{
							num12 = Math.Min(num12, item.Available);
						}
					}
					if (num12 == int.MaxValue)
					{
						num12 = (int)Math.Min(scan.RecordCount - num6, 65536L);
					}
					num12 = (int)Math.Min(num12, scan.RecordCount - num6);
					for (i = 0; i < num12; i++)
					{
						num6++;
						if (fieldDef7 != null && Val(fieldDef7) != 0.0)
						{
							continue;
						}
						double num13;
						double num14;
						double num15;
						if (flag)
						{
							num13 = Val(fieldDef);
							num14 = Val(fieldDef2);
							num15 = Val(fieldDef3);
						}
						else
						{
							double num16 = Val(fieldDef4);
							double num17 = Val(fieldDef5);
							double num18 = Val(fieldDef6);
							num13 = num16 * Math.Cos(num18) * Math.Cos(num17);
							num14 = num16 * Math.Cos(num18) * Math.Sin(num17);
							num15 = num16 * Math.Sin(num18);
						}
						if (scan.Rotation != null)
						{
							double num19 = scan.Rotation[0];
							double num20 = scan.Rotation[1];
							double num21 = scan.Rotation[2];
							double num22 = scan.Rotation[3];
							double num23 = Math.Sqrt(num19 * num19 + num20 * num20 + num21 * num21 + num22 * num22);
							if (num23 > 0.0)
							{
								num19 /= num23;
								num20 /= num23;
								num21 /= num23;
								num22 /= num23;
							}
							double num24 = (1.0 - 2.0 * (num21 * num21 + num22 * num22)) * num13 + 2.0 * (num20 * num21 - num22 * num19) * num14 + 2.0 * (num20 * num22 + num21 * num19) * num15;
							double num25 = 2.0 * (num20 * num21 + num22 * num19) * num13 + (1.0 - 2.0 * (num20 * num20 + num22 * num22)) * num14 + 2.0 * (num21 * num22 - num20 * num19) * num15;
							double num26 = 2.0 * (num20 * num22 - num21 * num19) * num13 + 2.0 * (num21 * num22 + num20 * num19) * num14 + (1.0 - 2.0 * (num20 * num20 + num21 * num21)) * num15;
							num13 = num24;
							num14 = num25;
							num15 = num26;
						}
						if (scan.Translation != null)
						{
							num13 += scan.Translation[0];
							num14 += scan.Translation[1];
							num15 += scan.Translation[2];
						}
						if (!Compat.IsFinite(num13) || !Compat.IsFinite(num14) || !Compat.IsFinite(num15))
						{
							continue;
						}
						int intensity = 0;
						if (fieldDef8 != null)
						{
							double num27 = Val(fieldDef8);
							double? intensityMax = scan.IntensityMax;
							if (intensityMax.HasValue)
							{
								double valueOrDefault = intensityMax.GetValueOrDefault();
								intensityMax = scan.IntensityMin;
								if (intensityMax.HasValue)
								{
									double valueOrDefault2 = intensityMax.GetValueOrDefault();
									if (valueOrDefault > valueOrDefault2 && valueOrDefault <= 1.000000001)
									{
										num27 = (num27 - valueOrDefault2) / (valueOrDefault - valueOrDefault2) * 65535.0;
									}
								}
							}
							intensity = Math.Max(0, Math.Min(65535, PointText.ToInt(num27)));
						}
						int cls = ((fieldDef9 != null) ? Math.Max(0, Math.Min(255, PointText.ToInt(Val(fieldDef9)))) : 0);
						if (!sink(num13, num14, num15, cls, (fieldDef10 == null) ? 1 : (PointText.ToInt(Val(fieldDef10)) + 1), (fieldDef11 == null) ? 1 : PointText.ToInt(Val(fieldDef11)), intensity))
						{
							return;
						}
					}
					foreach (FieldDef item2 in list)
					{
						if (!item2.Constant)
						{
							item2.Head += num12;
						}
					}
				}
				num5 += num8;
				double Val(FieldDef f)
				{
					if (!f.Constant)
					{
						return f.Queue[f.Head + i];
					}
					return (double)f.Min * f.Scale + f.Offset;
				}
			}
			if (num6 < scan.RecordCount)
			{
				throw new TerraException(Messages.E102(scan.RecordCount, num6, base.Path + ": the E57 binary section holds fewer records than the XML says"));
			}
			FieldDef? F(string[] n)
			{
				foreach (string key in n)
				{
					if (byName.TryGetValue(key, out var value))
					{
						return value;
					}
				}
				return null;
			}
		}
	}
}
