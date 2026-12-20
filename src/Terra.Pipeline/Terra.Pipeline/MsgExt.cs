using Terra.Core;

namespace Terra.Pipeline;

internal static class MsgExt
{
	public static Msg With(this Msg m, Severity s, string evidence)
	{
		return m with
		{
			Severity = s,
			Evidence = evidence
		};
	}
}
