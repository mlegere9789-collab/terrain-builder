using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Terra.IO;

public static class TextTableSniff
{
	public static bool IsLattice(string path, int maxLines = 20000)
	{
		try
		{
			using StreamReader streamReader = new StreamReader(path, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, 65536);
			HashSet<long> hashSet = new HashSet<long>();
			HashSet<long> hashSet2 = new HashSet<long>();
			long num = 0L;
			char c = '\0';
			bool flag = true;
			string text;
			while ((text = streamReader.ReadLine()) != null && num < maxLines)
			{
				string text2 = text.Trim();
				if (text2.Length == 0 || text2.StartsWith("#") || text2.StartsWith("//"))
				{
					continue;
				}
				if (c == '\0')
				{
					c = XyzGridSource.DetectDelimiter(text2);
				}
				string[] array = ((c == ' ') ? text2.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries) : text2.Split(c));
				if (flag)
				{
					flag = false;
					if (array.Length == 1)
					{
						continue;
					}
				}
				double v;
				double v2;
				double v3;
				if (array.Length != 3)
				{
					if (num == 0L && array.Length > 3 && !Num(array[0], c, out v))
					{
						return false;
					}
					if (num != 0L || Num(array[0], c, out v))
					{
						return false;
					}
				}
				else if (!Num(array[0], c, out v2) | !Num(array[1], c, out v3) | !Num(array[2], c, out v))
				{
					if (num != 0L)
					{
						return false;
					}
				}
				else
				{
					hashSet.Add(BitConverter.DoubleToInt64Bits(v2));
					hashSet2.Add(BitConverter.DoubleToInt64Bits(v3));
					num++;
				}
			}
			if (num < 4)
			{
				return true;
			}
			return (double)hashSet.Count * (double)hashSet2.Count <= 4.0 * (double)num;
		}
		catch (IOException)
		{
			return true;
		}
	}

	private static bool Num(string t, char delim, out double v)
	{
		t = t.Trim().Trim('"');
		if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
		{
			return true;
		}
		if (delim != ',' && t.Contains(',') && double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
		{
			return true;
		}
		return false;
	}
}
