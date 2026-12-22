using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Terra.IO;

/// <summary>A dBase III/IV table read just enough for an Esri value attribute table (.vat.dbf): field names and the numeric columns. Hostile files are refused cleanly (bounded rows and bytes).</summary>
public sealed class DbfTable
{
	public const int MaxRows = 2000000;

	public List<string> Fields { get; } = new List<string>();
	public int Rows { get; private set; }
	public bool Truncated { get; private set; }
	private readonly Dictionary<string, double[]> _numeric = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);

	public bool TryGetNumeric(string field, out double[] values)
	{
		return _numeric.TryGetValue(field, out values);
	}

	public static DbfTable Read(string path)
	{
		using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			return Read(fs);
		}
	}

	public static DbfTable Read(Stream s)
	{
		DbfTable t = new DbfTable();
		byte[] head = new byte[32];
		if (s.Read(head, 0, 32) < 32) throw new InvalidDataException("not a dBase table (too short)");
		int version = head[0] & 0x07;
		bool known = version >= 2 && version <= 5 || head[0] == 0x30 || head[0] == 0x31 || head[0] == 0x32 || head[0] == 0xF5 || head[0] == 0xFB;
		if (!known) throw new InvalidDataException("not a dBase table (version byte " + head[0].ToString(CultureInfo.InvariantCulture) + ")");
		long rows = BitConverter.ToUInt32(head, 4);
		int headerLen = BitConverter.ToUInt16(head, 8);
		int recLen = BitConverter.ToUInt16(head, 10);
		if (headerLen < 33 || recLen < 1 || headerLen > 65535) throw new InvalidDataException("not a dBase table (header)");
		List<(string name, char type, int len, int dec, int offset)> fields = new List<(string, char, int, int, int)>();
		int off = 1;
		byte[] fd = new byte[32];
		while (true)
		{
			if (s.Read(fd, 0, 1) < 1) throw new InvalidDataException("not a dBase table (field list)");
			if (fd[0] == 0x0D) break;
			if (s.Read(fd, 1, 31) < 31) throw new InvalidDataException("not a dBase table (field list)");
			int e = Array.IndexOf(fd, (byte)0, 0, 11);
			string name = Encoding.ASCII.GetString(fd, 0, e < 0 ? 11 : e);
			int len = fd[16];
			fields.Add((name, (char)fd[11], len, fd[17], off));
			off += len;
			if (fields.Count > 256) throw new InvalidDataException("not a dBase table (too many fields)");
		}
		if (off > recLen + 1) throw new InvalidDataException("not a dBase table (record length)");
		foreach (var f in fields) t.Fields.Add(f.name);
		long avail = Math.Max(0, (s.Length - headerLen) / recLen);
		if (rows > avail) rows = avail;
		if (rows > MaxRows) { rows = MaxRows; t.Truncated = true; }
		t.Rows = (int)rows;
		s.Position = headerLen;
		double[][] cols = new double[fields.Count][];
		for (int i = 0; i < fields.Count; i++) cols[i] = (fields[i].type == 'N' || fields[i].type == 'F') ? new double[t.Rows] : null;
		byte[] rec = new byte[recLen];
		for (int r = 0; r < t.Rows; r++)
		{
			int got = 0;
			while (got < recLen)
			{
				int k = s.Read(rec, got, recLen - got);
				if (k <= 0) break;
				got += k;
			}
			if (got < recLen) { t.Rows = r; break; }
			for (int i = 0; i < fields.Count; i++)
			{
				if (cols[i] == null) continue;
				string txt = Encoding.ASCII.GetString(rec, fields[i].offset, Math.Min(fields[i].len, recLen - fields[i].offset)).Trim();
				cols[i][r] = double.TryParse(txt, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : double.NaN;
			}
		}
		for (int i = 0; i < fields.Count; i++)
		{
			if (cols[i] == null) continue;
			if (cols[i].Length != t.Rows) Array.Resize(ref cols[i], t.Rows);
			t._numeric[fields[i].name] = cols[i];
		}
		return t;
	}
}
