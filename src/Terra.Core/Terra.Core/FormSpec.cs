using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Core;

public static class FormSpec
{
	public enum Kind
	{
		Text,
		DropDown,
		Check,
		Other
	}

	public const int LabelMin = 180;

	public const int LabelMax = 280;

	public const int TextMinWidth = 120;

	public const int DropDownMinWidth = 180;

	public const int CheckMinWidth = 0;

	public const int Padding = 12;

	public const int SpacingX = 8;

	public const int SpacingY = 6;

	public const int PixelsPerChar = 7;

	public const bool ControlColumnScales = true;

	public const bool LabelColumnScales = false;

	public static int LabelWidth(IEnumerable<string> labels)
	{
		int num = 0;
		foreach (string label in labels)
		{
			num = Math.Max(num, (label ?? "").Length);
		}
		return Math.Max(180, Math.Min(280, num * 7 + 8));
	}

	public static int MinControlWidth(Kind k)
	{
		return k switch
		{
			Kind.Text => 120, 
			Kind.DropDown => 180, 
			Kind.Check => 0, 
			_ => 120, 
		};
	}

	public static string SectionTitle(string title, int count)
	{
		return title + " (" + count.ToString(CultureInfo.InvariantCulture) + ")";
	}
}
