using Terra.Core;

namespace Terra.Style;

public static class MaskColors
{
	public static int[] Apply(int[] colors, bool[]? filledVertex, bool[]? waterVertex, MaskStyleOptions o)
	{
		int[] array = (int[])colors.Clone();
		if (waterVertex != null && o.ColorWater)
		{
			int num = ColorRamp.ParseHex(o.WaterColor).ToArgb();
			for (int i = 0; i < array.Length && i < waterVertex.Length; i++)
			{
				if (waterVertex[i])
				{
					array[i] = num;
				}
			}
		}
		if (filledVertex != null && o.ColorFilled)
		{
			int num2 = ColorRamp.ParseHex(o.FilledColor).ToArgb();
			for (int j = 0; j < array.Length && j < filledVertex.Length; j++)
			{
				if (filledVertex[j])
				{
					array[j] = num2;
				}
			}
		}
		return array;
	}
}
