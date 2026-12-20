namespace Terra.IO.Imaging;

internal sealed class J2kParams
{
	public int Prog;

	public int Layers;

	public int Mct;

	public bool Sop;

	public bool Eph;

	public J2kCompCoding?[] Cod;

	public J2kQuant?[] Qcd;

	public int[] Roi;

	public J2kPoc[]? Poc;

	public bool HasCod;

	public J2kCompCoding? CodDefault;

	public J2kQuant? QcdDefault;

	public bool[] CodExplicit;

	public bool[] QcdExplicit;

	public J2kParams(int n)
	{
		Cod = new J2kCompCoding[n];
		Qcd = new J2kQuant[n];
		Roi = new int[n];
		CodExplicit = new bool[n];
		QcdExplicit = new bool[n];
	}
}
