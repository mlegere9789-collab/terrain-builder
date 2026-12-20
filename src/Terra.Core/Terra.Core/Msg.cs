namespace Terra.Core;

public sealed record Msg(string Code, Severity Severity, string Text, string Evidence, string Fix)
{
	public override string ToString()
	{
		Msg msg = MessageLocalization.Localize(this);
		bool french = Localization.French;
		string text = ((!french) ? msg.Severity.ToString().ToUpperInvariant() : (msg.Severity switch
		{
			Severity.Info => "INFO", 
			Severity.Warn => "AVERTISSEMENT", 
			_ => "BLOCAGE", 
		}));
		string value = text;
		return $"[{msg.Code} {value}] {msg.Text}" + ((msg.Evidence.Length > 0) ? (" (" + msg.Evidence + ")") : "") + ((msg.Fix.Length <= 0) ? "" : (french ? (" Correction : " + msg.Fix) : (" Fix: " + msg.Fix)));
	}
}
