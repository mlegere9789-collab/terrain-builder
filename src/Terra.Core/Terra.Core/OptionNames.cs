using System.Text;

namespace Terra.Core;

public static class OptionNames
{
	public static string Humanize(string id)
	{
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < id.Length; i++)
		{
			char c = id[i];
			bool flag = i > 0 && char.IsUpper(c) && (char.IsLower(id[i - 1]) || char.IsDigit(id[i - 1]) || (char.IsUpper(id[i - 1]) && i + 1 < id.Length && char.IsLower(id[i + 1])));
			if (flag)
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append((i > 0 && flag && i + 1 < id.Length && char.IsLower(id[i + 1])) ? char.ToLowerInvariant(c) : c);
		}
		return stringBuilder.ToString();
	}
}
