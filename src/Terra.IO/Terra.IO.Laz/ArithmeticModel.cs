using System.IO;

namespace Terra.IO.Laz;

internal sealed class ArithmeticModel
{
	public readonly uint Symbols;

	public readonly uint LastSymbol;

	public readonly uint[] Distribution;

	public readonly uint[] SymbolCount;

	public readonly uint[]? DecoderTable;

	public uint TotalCount;

	public uint UpdateCycle;

	public uint SymbolsUntilUpdate;

	public uint TableSize;

	public uint TableShift;

	public ArithmeticModel(uint symbols)
	{
		if (symbols < 2 || symbols > 2048)
		{
			throw new InvalidDataException("invalid number of symbols in an arithmetic model");
		}
		Symbols = symbols;
		LastSymbol = symbols - 1;
		if (symbols > 16)
		{
			uint num;
			for (num = 3u; symbols > (uint)(1 << (int)(num + 2)); num++)
			{
			}
			TableSize = (uint)(1 << (int)num);
			TableShift = 15 - num;
			DecoderTable = new uint[TableSize + 2];
		}
		Distribution = new uint[symbols];
		SymbolCount = new uint[symbols];
		UpdateCycle = symbols;
		for (int i = 0; i < symbols; i++)
		{
			SymbolCount[i] = 1u;
		}
		Update();
		SymbolsUntilUpdate = (UpdateCycle = symbols + 6 >> 1);
	}

	public void Update()
	{
		TotalCount += UpdateCycle;
		if (TotalCount > 32768)
		{
			TotalCount = 0u;
			for (int i = 0; i < SymbolCount.Length; i++)
			{
				SymbolCount[i] = SymbolCount[i] + 1 >> 1;
				TotalCount += SymbolCount[i];
			}
		}
		uint num = 0u;
		uint num2 = 2147483648u / TotalCount;
		int num3 = 0;
		if (DecoderTable == null)
		{
			for (int j = 0; j < Distribution.Length; j++)
			{
				Distribution[j] = num2 * num >> 16;
				num += SymbolCount[j];
			}
		}
		else
		{
			for (int k = 0; k < Distribution.Length; k++)
			{
				Distribution[k] = num2 * num >> 16;
				num += SymbolCount[k];
				int num4 = (int)(Distribution[k] >> (int)TableShift);
				while (num3 < num4)
				{
					DecoderTable[++num3] = (uint)(k - 1);
				}
			}
			DecoderTable[0] = 0u;
			while (num3 <= TableSize)
			{
				num3++;
				DecoderTable[num3] = Symbols - 1;
			}
		}
		UpdateCycle = 5 * UpdateCycle >> 2;
		uint num5 = Symbols + 6 << 3;
		if (UpdateCycle > num5)
		{
			UpdateCycle = num5;
		}
		SymbolsUntilUpdate = UpdateCycle;
	}
}
