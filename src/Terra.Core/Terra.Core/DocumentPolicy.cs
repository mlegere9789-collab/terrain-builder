namespace Terra.Core;

public static class DocumentPolicy
{
	public static DocumentActions Decide(DocumentOptions o, bool verified)
	{
		if (!o.GroupResult && !o.LockResult)
		{
			return new DocumentActions(Group: false, Lock: false, "grouping and locking are off");
		}
		if (o.OnlyWhenVerified && !verified)
		{
			return new DocumentActions(Group: false, Lock: false, "the result is not verified, so it is left loose and unlocked (Document.OnlyWhenVerified)");
		}
		return new DocumentActions(Group: true, o.LockResult, o.LockResult ? "grouped and locked" : "grouped");
	}
}
