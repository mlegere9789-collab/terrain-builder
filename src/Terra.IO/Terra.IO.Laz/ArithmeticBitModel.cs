namespace Terra.IO.Laz;

internal sealed class ArithmeticBitModel
{
	public uint Bit0Count = 1u;

	public uint BitCount = 2u;

	public uint Bit0Prob = 4096u;

	public uint BitsUntilUpdate = 4u;

	public uint UpdateCycle = 4u;

	public void Update()
	{
		BitCount += UpdateCycle;
		if (BitCount > 8192)
		{
			BitCount = BitCount + 1 >> 1;
			Bit0Count = Bit0Count + 1 >> 1;
			if (Bit0Count == BitCount)
			{
				BitCount++;
			}
		}
		uint num = 2147483648u / BitCount;
		Bit0Prob = Bit0Count * num >> 18;
		UpdateCycle = 5 * UpdateCycle >> 2;
		if (UpdateCycle > 64)
		{
			UpdateCycle = 64u;
		}
		BitsUntilUpdate = UpdateCycle;
	}
}
