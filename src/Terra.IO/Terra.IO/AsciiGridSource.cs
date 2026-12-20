using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public sealed class AsciiGridSource : IElevationSource
{
	private readonly string _path;

	private readonly long[] _lineOffsets;

	private readonly float[]? _mem;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public AsciiGridSource(string path, string horizontal = "", string vertical = "")
	{
		try
		{
			_path = path;
			double num = 0.0;
			double num2 = 0.0;
			double num3 = 0.0;
			double num4 = 0.0;
			int num5 = 0;
			int num6 = 0;
			float noData = -9999f;
			bool flag = false;
			int num7 = 0;
			using (StreamReader streamReader = new StreamReader(path, Encoding.ASCII))
			{
				string text;
				while ((text = streamReader.ReadLine()) != null)
				{
					string[] array = text.Trim().Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
					if (array.Length == 2 && char.IsLetter(array[0][0]))
					{
						num7++;
						CultureInfo invariantCulture = CultureInfo.InvariantCulture;
						switch (array[0].ToLowerInvariant())
						{
						case "ncols":
							num5 = int.Parse(array[1], invariantCulture);
							break;
						case "nrows":
							num6 = int.Parse(array[1], invariantCulture);
							break;
						case "xllcorner":
							num = double.Parse(array[1], invariantCulture);
							break;
						case "yllcorner":
							num2 = double.Parse(array[1], invariantCulture);
							break;
						case "xllcenter":
							num = double.Parse(array[1], invariantCulture);
							flag = true;
							break;
						case "yllcenter":
							num2 = double.Parse(array[1], invariantCulture);
							flag = true;
							break;
						case "cellsize":
							num3 = double.Parse(array[1].Replace(',', '.'), invariantCulture);
							break;
						case "dx":
							num3 = double.Parse(array[1].Replace(',', '.'), invariantCulture);
							break;
						case "dy":
							num4 = double.Parse(array[1].Replace(',', '.'), invariantCulture);
							break;
						case "nodata_value":
							noData = float.Parse(array[1], invariantCulture);
							break;
						}
						continue;
					}
					break;
				}
			}
			if (num5 <= 0 || num6 <= 0 || num3 <= 0.0)
			{
				throw new TerraException(Messages.E101(path));
			}
			if (num4 > 0.0 && Math.Abs(num4 - num3) > 1E-09 * num3)
			{
				throw new TerraException(Messages.E110($"non-square cells ({num3} x {num4})", path));
			}
			double x = (flag ? num : (num + num3 / 2.0));
			double y = (flag ? num2 : (num2 + num3 / 2.0)) + (double)(num6 - 1) * num3;
			Info = new GridInfo(x, y, num3, -num3, num5, num6, noData, horizontal, vertical);
			List<long> list = new List<long>();
			using (FileStream fileStream = File.OpenRead(path))
			{
				long num8 = 0L;
				int num9 = 0;
				bool flag2 = true;
				byte[] array2 = new byte[65536];
				int num10;
				while ((num10 = fileStream.Read(array2, 0, array2.Length)) > 0)
				{
					int num11 = 0;
					while (num11 < num10)
					{
						if (flag2)
						{
							if (num9 >= num7)
							{
								list.Add(num8);
							}
							flag2 = false;
						}
						if (array2[num11] == 10)
						{
							num9++;
							flag2 = true;
						}
						num11++;
						num8++;
					}
				}
			}
			bool flag3 = list.Count >= num6;
			if (flag3)
			{
				using StreamReader streamReader2 = new StreamReader(path, Encoding.ASCII);
				int num12 = 0;
				int num13 = -1;
				int num14 = -1;
				string text2;
				while ((text2 = streamReader2.ReadLine()) != null)
				{
					if (num12 == num7)
					{
						num13 = text2.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
					}
					if (num12 == num7 + num6 - 1)
					{
						num14 = text2.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
						break;
					}
					num12++;
				}
				flag3 = num13 == num5 && num14 == num5;
			}
			if (!flag3)
			{
				if ((long)num5 * (long)num6 > 400000000)
				{
					throw new TerraException(Messages.E110(System.FormattableString.Invariant($"an ASCII grid with wrapped rows and {(long)num5 * (long)num6:N0} nodes"), path));
				}
				float[] array3 = new float[(long)num5 * (long)num6];
				long num15 = 0L;
				using (StreamReader streamReader3 = new StreamReader(path, Encoding.ASCII))
				{
					for (int i = 0; i < num7; i++)
					{
						streamReader3.ReadLine();
					}
					string text3;
					while ((text3 = streamReader3.ReadLine()) != null)
					{
						string[] array4 = text3.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
						foreach (string s in array4)
						{
							if (num15 >= array3.Length)
							{
								throw new TerraException(Messages.E102(array3.Length, num15 + 1, path + ": more values than ncols x nrows"));
							}
							array3[num15++] = float.Parse(s, CultureInfo.InvariantCulture);
						}
					}
				}
				if (num15 < array3.Length)
				{
					throw new TerraException(Messages.E102(array3.Length, num15, path));
				}
				_mem = array3;
				_lineOffsets = Array.Empty<long>();
				Provenance = new SourceProvenance(new string[1] { path }, new string[1] { Hashing.Sha256File(path) }, new Dictionary<string, string>());
			}
			else
			{
				_lineOffsets = list.Take(num6).ToArray();
				Provenance = new SourceProvenance(new string[1] { path }, new string[1] { Hashing.Sha256File(path) }, new Dictionary<string, string>());
			}
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			throw new TerraException(ReaderGuard.Describe("ESRI ASCII grid", path, ex));
		}
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		ReadRaw(w, dest);
		if (dest.Length >= w.Count)
		{
			ElevationSanity.Clean(dest.Slice(0, (int)w.Count), Info.NoData);
		}
	}

	private void ReadRaw(GridWindow w, Span<float> dest)
	{
		try
		{
			dest.Slice(0, (int)w.Count).Fill(Info.NoData);
			GridWindow gridWindow = w.Intersect(Info.Full);
			if (gridWindow.IsEmpty)
			{
				return;
			}
			if (_mem != null)
			{
				for (int i = gridWindow.Row0; i < gridWindow.Row1; i++)
				{
					for (int j = gridWindow.Col0; j < gridWindow.Col1; j++)
					{
						dest[(i - w.Row0) * w.Cols + (j - w.Col0)] = _mem[(long)i * (long)Info.Cols + j];
					}
				}
				return;
			}
			using FileStream fileStream = File.OpenRead(_path);
			using StreamReader streamReader = new StreamReader(fileStream, Encoding.ASCII);
			for (int k = gridWindow.Row0; k < gridWindow.Row1; k++)
			{
				fileStream.Seek(_lineOffsets[k], SeekOrigin.Begin);
				streamReader.DiscardBufferedData();
				string[] array = (streamReader.ReadLine() ?? "").Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
				if (array.Length < Info.Cols)
				{
					throw new TerraException(Messages.E102(Info.Cols, array.Length, _path));
				}
				for (int l = gridWindow.Col0; l < gridWindow.Col1; l++)
				{
					dest[(k - w.Row0) * w.Cols + (l - w.Col0)] = float.Parse(array[l], CultureInfo.InvariantCulture);
				}
			}
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			throw new TerraException(ReaderGuard.Describe("ESRI ASCII grid", _path, ex));
		}
	}
}
