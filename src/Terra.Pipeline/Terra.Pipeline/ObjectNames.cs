using Terra.Core;

namespace Terra.Pipeline;

public static class ObjectNames
{
	public static string For(string name, double exaggeration)
	{
		if (exaggeration != 1.0)
		{
			return name + " EXAG " + ExaggerationStamp.Format(exaggeration);
		}
		return name;
	}
}
