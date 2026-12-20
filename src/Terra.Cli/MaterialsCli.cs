using System;
using Terra.Materials;

internal static class MaterialsCli
{
	public static int Run(string[] a)
	{
		return MaterialsCommandLine.Run(a, Console.Out, Console.Error);
	}
}
