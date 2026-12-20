using System;
using Terra.Render;

internal static class RenderCli
{
	public static int Run(string[] a)
	{
		return RenderCommandLine.Run(a, Console.Out, Console.Error);
	}
}
