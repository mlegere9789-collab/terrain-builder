using System.Text;

namespace Terra.Sun;

/// <summary>Minimal escaping for the XML and HTML text this module writes. Unlike WebUtility.HtmlEncode it leaves accented letters alone, so French text stays readable in the UTF-8 files.</summary>
internal static class Markup
{
	public static string Escape(string s)
	{
		if (s == null)
		{
			return "";
		}
		var sb = new StringBuilder(s.Length + 8);
		foreach (char c in s)
		{
			switch (c)
			{
				case '&': sb.Append("&amp;"); break;
				case '<': sb.Append("&lt;"); break;
				case '>': sb.Append("&gt;"); break;
				case '"': sb.Append("&quot;"); break;
				default: sb.Append(c); break;
			}
		}
		return sb.ToString();
	}
}
