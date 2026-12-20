namespace Terra.Core;

/// <summary>
/// Settings of the natural-language commands (TerrainDo). The optional language model is OFF by default, needs a typed consent,
/// and no key is bundled: the key comes from an environment variable of the person's own computer and is never written to a file.
/// </summary>
public sealed class IntentOptions
{
	/// <summary>Use an online language model when the built-in grammar does not understand a request. Off until the person switches it on and consents.</summary>
	public bool LlmEnabled { get; set; }

	/// <summary>The version of the "what is sent" text the person agreed to; 0 means no consent. A new version of the text asks again.</summary>
	public int LlmConsentVersion { get; set; }

	/// <summary>The address of the language model service (https only).</summary>
	public string LlmEndpoint { get; set; } = "https://api.anthropic.com/v1/messages";

	/// <summary>The model to ask.</summary>
	public string LlmModel { get; set; } = "claude-haiku-5-5";

	/// <summary>Name of the environment variable that holds the key. The key itself is never stored in the settings.</summary>
	public string LlmKeyVariable { get; set; } = "TERRAIN_LLM_API_KEY";

	/// <summary>Seconds to wait for the language model.</summary>
	public int LlmTimeoutSeconds { get; set; } = 20;

	/// <summary>Show how a request was understood (the words, the operation, the confidence) in the window.</summary>
	public bool ShowUnderstanding { get; set; } = true;

	/// <summary>Language of the examples in the window: auto follows Rhino, or en, or fr.</summary>
	public string ExampleLanguage { get; set; } = "auto";
}
