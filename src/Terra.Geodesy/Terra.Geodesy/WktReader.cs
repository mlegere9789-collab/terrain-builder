using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Terra.Geodesy;

public static class WktReader
{
	public static WktNode Parse(string wkt)
	{
		int p = 0;
		SkipWs(wkt, ref p);
		WktNode result = ReadNode(wkt, ref p);
		SkipWs(wkt, ref p);
		if (p < wkt.Length)
		{
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(58, 2);
			defaultInterpolatedStringHandler.AppendLiteral("Unexpected text after the WKT definition at position ");
			defaultInterpolatedStringHandler.AppendFormatted(p);
			defaultInterpolatedStringHandler.AppendLiteral(": '");
			int num = p;
			defaultInterpolatedStringHandler.AppendFormatted(wkt.Substring(num, Math.Min(wkt.Length, p + 20) - num));
			defaultInterpolatedStringHandler.AppendLiteral("'.");
			throw new CrsException(defaultInterpolatedStringHandler.ToStringAndClear());
		}
		return result;
	}

	private static void SkipWs(string s, ref int p)
	{
		while (p < s.Length && char.IsWhiteSpace(s[p]))
		{
			p++;
		}
	}

	private static WktNode ReadNode(string s, ref int p)
	{
		int num = p;
		while (p < s.Length && (char.IsLetterOrDigit(s[p]) || s[p] == '_'))
		{
			p++;
		}
		if (p == num)
		{
			throw new CrsException($"WKT syntax error at position {p}: keyword expected.");
		}
		int num2 = num;
		WktNode wktNode = new WktNode(s.Substring(num2, p - num2));
		SkipWs(s, ref p);
		if (p >= s.Length || (s[p] != '[' && s[p] != '('))
		{
			return wktNode;
		}
		char c = ((s[p] == '[') ? ']' : ')');
		p++;
		int num3;
		while (true)
		{
			SkipWs(s, ref p);
			if (p >= s.Length)
			{
				throw new CrsException("WKT is truncated: missing closing bracket.");
			}
			if (s[p] == c)
			{
				p++;
				return wktNode;
			}
			if (s[p] == ',')
			{
				p++;
			}
			else if (s[p] == '"')
			{
				StringBuilder stringBuilder = new StringBuilder();
				p++;
				while (true)
				{
					if (p >= s.Length)
					{
						throw new CrsException("WKT is truncated inside a quoted string.");
					}
					if (s[p] == '"')
					{
						if (p + 1 >= s.Length || s[p + 1] != '"')
						{
							break;
						}
						stringBuilder.Append('"');
						p += 2;
					}
					else
					{
						stringBuilder.Append(s[p++]);
					}
				}
				p++;
				wktNode.Args.Add(stringBuilder.ToString());
			}
			else if (char.IsDigit(s[p]) || s[p] == '-' || s[p] == '+' || s[p] == '.')
			{
				num3 = p;
				p++;
				while (p < s.Length && (char.IsDigit(s[p]) || s[p] == '.' || s[p] == 'e' || s[p] == 'E' || ((s[p] == '-' || s[p] == '+') && (s[p - 1] == 'e' || s[p - 1] == 'E'))))
				{
					p++;
				}
				num2 = num3;
				if (!double.TryParse(s.Substring(num2, p - num2), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
				{
					break;
				}
				wktNode.Args.Add(result);
			}
			else
			{
				wktNode.Args.Add(ReadNode(s, ref p));
			}
		}
		num2 = num3;
		throw new CrsException("WKT: bad number '" + s.Substring(num2, p - num2) + "'.");
	}
}
