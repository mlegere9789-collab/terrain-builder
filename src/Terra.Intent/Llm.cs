using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using Terra.Core;

namespace Terra.Intent;

public enum LlmState
{
	/// <summary>The person has not switched it on. Nothing is ever sent.</summary>
	Off,
	/// <summary>Switched on, but the "what is sent" text was not agreed to (or it changed since).</summary>
	NoConsent,
	/// <summary>Switched on and agreed, but no key is available on this computer.</summary>
	NoKey,
	/// <summary>The endpoint is not an https address.</summary>
	BadEndpoint,
	Ready
}

/// <summary>The words shown to the person before anything can be sent. A change of the text raises Version, which asks for consent again.</summary>
public static class LlmDisclosure
{
	public const int Version = 1;

	/// <summary>
	/// What the person agreed to: a number made from the text version, the address the sentence goes to and the model. Changing the address or the model
	/// changes the number, so the earlier agreement no longer counts and the person is asked again (the key header never goes to a host they did not agree to).
	/// </summary>
	public static int Token(string endpoint, string model)
	{
		unchecked
		{
			uint h = 2166136261u;
			foreach (char c in "v" + Version.ToString(CultureInfo.InvariantCulture) + "|" + (endpoint ?? "").Trim() + "|" + (model ?? "").Trim())
			{
				h = (h ^ c) * 16777619u;
			}
			return (int)(h & 0x7fffffffu) | 1;
		}
	}

	/// <summary>Records agreement to the text for the options' present address and model.</summary>
	public static void Agree(IntentOptions o)
	{
		o.LlmConsentVersion = Token(o.LlmEndpoint, o.LlmModel);
	}

	public static bool IsAgreed(IntentOptions o)
	{
		return o != null && o.LlmConsentVersion != 0 && o.LlmConsentVersion == Token(o.LlmEndpoint, o.LlmModel);
	}

	public static string Text(Lang lang, string endpoint, string model)
	{
		if (lang == Lang.Fr)
		{
			return "Modèle de langage en ligne (facultatif, désactivé par défaut).\n\n"
				+ "Quand la grammaire intégrée ne comprend pas une demande, et seulement alors, la phrase que vous avez tapée peut être envoyée à " + endpoint + " (modèle " + model + ").\n\n"
				+ "CE QUI EST ENVOYÉ : le texte de votre demande ; la liste des opérations et des noms de valeurs que Terrain Builder comprend ; la date du jour ; la langue.\n"
				+ "CE QUI N'EST PAS ENVOYÉ : votre modèle Rhino, ses coordonnées, les noms de fichiers, les nuages de points, la sélection, ni votre clé (qui reste sur cet ordinateur et n'est jamais écrite dans les réglages). Si votre phrase contient un nom de lieu, il part avec elle.\n\n"
				+ "La réponse du modèle est vérifiée par les mêmes règles que vos propres demandes : une opération inconnue ou une valeur hors limites est rejetée, et rien n'est appliqué avant que vous ayez vu le plan et confirmé.\n"
				+ "Aucune clé n'est fournie avec Terrain Builder : vous utilisez la vôtre. Le service peut facturer ses appels et conserver les phrases envoyées selon ses propres conditions.";
		}
		return "Online language model (optional, off by default).\n\n"
			+ "When the built-in grammar does not understand a request, and only then, the sentence you typed can be sent to " + endpoint + " (model " + model + ").\n\n"
			+ "WHAT IS SENT: the text of your request; the list of operations and value names that Terrain Builder understands; today's date; the language.\n"
			+ "WHAT IS NOT SENT: your Rhino model, its coordinates, file names, point clouds, the selection, or your key (which stays on this computer and is never written to the settings). If your sentence contains a place name, it goes with it.\n\n"
			+ "The model's answer is checked by the same rules as your own requests: an unknown operation or a value out of range is rejected, and nothing is applied before you have seen the plan and confirmed.\n"
			+ "No key is bundled with Terrain Builder: you use your own. The service may bill its calls and keep the sentences sent, under its own terms.";
	}
}

/// <summary>Decides whether anything may be sent. Every condition is checked, in this order, every time.</summary>
public static class LlmGate
{
	public static LlmState Check(IntentOptions o, bool hasKey)
	{
		if (o == null || !o.LlmEnabled)
		{
			return LlmState.Off;
		}
		if (!NetworkGate.IsOpen(NetPurpose.Llm, LlmDisclosure.IsAgreed(o)))
		{
			return LlmState.NoConsent;
		}
		if (!IsHttps(o.LlmEndpoint))
		{
			return LlmState.BadEndpoint;
		}
		if (!hasKey)
		{
			return LlmState.NoKey;
		}
		return LlmState.Ready;
	}

	public static bool IsHttps(string endpoint)
	{
		if (string.IsNullOrWhiteSpace(endpoint) || !Uri.TryCreate(endpoint, UriKind.Absolute, out Uri u))
		{
			return false;
		}
		return u.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(u.UserInfo);
	}

	public static Bilingual Explain(LlmState s)
	{
		switch (s)
		{
		case LlmState.Off:
			return new Bilingual("The online language model is off. Nothing is sent.", "Le modèle de langage en ligne est désactivé. Rien n'est envoyé.");
		case LlmState.NoConsent:
			return new Bilingual("Read what is sent and agree to it before the language model can be used.", "Lisez ce qui est envoyé et acceptez-le avant d'utiliser le modèle de langage.");
		case LlmState.NoKey:
			return new Bilingual("No key was found on this computer. Terrain Builder does not include one; put your own in the environment variable named in the settings.", "Aucune clé n'a été trouvée sur cet ordinateur. Terrain Builder n'en fournit pas ; mettez la vôtre dans la variable d'environnement indiquée dans les réglages.");
		case LlmState.BadEndpoint:
			return new Bilingual("The address of the language model service must start with https://.", "L'adresse du service de modèle de langage doit commencer par https://.");
		default:
			return new Bilingual("The online language model is ready and will be asked only when the built-in grammar does not understand.", "Le modèle de langage en ligne est prêt ; il n'est consulté que si la grammaire intégrée ne comprend pas.");
		}
	}
}

public sealed class LlmRequest
{
	public string Url = "";

	/// <summary>Exactly the bytes of the body that would be sent (without the key, which goes in a header).</summary>
	public string Body = "";
}

public interface ILlmClient
{
	/// <summary>Sends the request and returns the body of the answer. Implementations must not send anything else.</summary>
	string Complete(LlmRequest request, string apiKey, int timeoutSeconds, CancellationToken ct);
}

/// <summary>Builds the request. Only the sentence, the catalogue of operations, the date and the language leave the computer.</summary>
public static class LlmRequestBuilder
{
	public static string Catalogue(OperationRegistry reg)
	{
		StringBuilder sb = new StringBuilder();
		foreach (IntentOperation op in reg.Available.Where(o => o.Module != "Intent" || true))
		{
			sb.Append(op.Id).Append(": ");
			sb.Append(string.Join(", ", op.Slots.Select(s => s.Key + (s.Relative ? "[.add|.scale]" : "") + "(" + s.Type.ToString().ToLowerInvariant() + (s.Unit.Length > 0 ? " " + s.Unit : "") + (s.Choices.Length > 0 && s.Choices.Length <= 14 ? " " + string.Join("|", s.Choices) : "") + ")")));
			sb.Append('\n');
		}
		return sb.ToString();
	}

	public static LlmRequest Build(string text, OperationRegistry reg, DateTime today, Lang lang, IntentOptions o)
	{
		string system = "You turn one request about a 3D terrain model into JSON for Terrain Builder. Answer with JSON only: "
			+ "{\"calls\":[{\"operation\":\"<id>\",\"slots\":{\"<name>\":\"<value>\"}}],\"question\":null}. "
			+ "Use only these operations and value names. Lengths are in metres, angles in degrees (counter-clockwise), ages in years, dates yyyy-MM-dd, times HH:mm. "
			+ "A relative change uses name.add (a signed amount) or name.scale (a factor). If the request is unclear or not one of these operations, answer {\"calls\":[],\"question\":\"<short question>\"}. Never invent values. "
			+ "Today is " + today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ". The request language is " + (lang == Lang.Fr ? "French" : "English") + ".\nOperations:\n" + Catalogue(reg);
		using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
		{
			using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
			{
				w.WriteStartObject();
				w.WriteString("model", o.LlmModel);
				w.WriteNumber("max_tokens", 600);
				w.WriteString("system", system);
				w.WriteStartArray("messages");
				w.WriteStartObject();
				w.WriteString("role", "user");
				w.WriteString("content", text ?? "");
				w.WriteEndObject();
				w.WriteEndArray();
				w.WriteEndObject();
			}
			return new LlmRequest { Url = o.LlmEndpoint, Body = Encoding.UTF8.GetString(ms.ToArray()) };
		}
	}
}

/// <summary>Reads the model's answer. Whatever it says is validated by the operations themselves; nothing from it is trusted.</summary>
public static class LlmResponseReader
{
	public sealed class Reading
	{
		public ParseResult Result;

		public List<string> Rejected = new List<string>();

		public string Question = "";
	}

	/// <summary>Takes the text of an Anthropic-style answer ("content":[{"type":"text","text":"..."}]) or a bare JSON object.</summary>
	public static string ExtractText(string body)
	{
		try
		{
			using (JsonDocument d = JsonDocument.Parse(body))
			{
				if (d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty("content", out JsonElement c) && c.ValueKind == JsonValueKind.Array)
				{
					StringBuilder sb = new StringBuilder();
					foreach (JsonElement part in c.EnumerateArray())
					{
						if (part.TryGetProperty("text", out JsonElement t) && t.ValueKind == JsonValueKind.String)
						{
							sb.Append(t.GetString());
						}
					}
					return sb.ToString();
				}
				if (d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty("calls", out JsonElement _))
				{
					return body;
				}
			}
		}
		catch (JsonException)
		{
		}
		return body ?? "";
	}

	public static Reading Read(string body, string originalText, OperationRegistry reg, Lang lang)
	{
		Reading r = new Reading();
		string text = ExtractText(body);
		int a = text.IndexOf('{');
		int b = text.LastIndexOf('}');
		ParseResult res = new ParseResult { Input = originalText, Language = lang, Decision = Decision.Nothing, Code = "W1118" };
		r.Result = res;
		if (a < 0 || b <= a)
		{
			r.Rejected.Add("no JSON in the answer");
			return r;
		}
		JsonDocument doc;
		try
		{
			doc = JsonDocument.Parse(text.Substring(a, b - a + 1));
		}
		catch (JsonException ex)
		{
			r.Rejected.Add("the answer is not valid JSON: " + ex.Message);
			return r;
		}
		using (doc)
		{
			JsonElement root = doc.RootElement;
			if (root.ValueKind != JsonValueKind.Object)
			{
				r.Rejected.Add("the answer is not an object");
				return r;
			}
			if (root.TryGetProperty("question", out JsonElement q) && q.ValueKind == JsonValueKind.String && q.GetString().Length > 0)
			{
				r.Question = q.GetString();
			}
			if (!root.TryGetProperty("calls", out JsonElement calls) || calls.ValueKind != JsonValueKind.Array)
			{
				r.Rejected.Add("no calls");
				return r;
			}
			List<IntentCall> good = new List<IntentCall>();
			List<string> unavailable = new List<string>();
			int index = 0;
			foreach (JsonElement c in calls.EnumerateArray())
			{
				index++;
				if (index > 6)
				{
					r.Rejected.Add("more than 6 calls; the rest was ignored");
					break;
				}
				string opId = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("operation", out JsonElement o) && o.ValueKind == JsonValueKind.String ? o.GetString() : "";
				IntentOperation op = reg.Find(opId);
				if (op == null)
				{
					r.Rejected.Add("unknown operation '" + opId + "'");
					continue;
				}
				if (op.Availability == Availability.NotYet)
				{
					unavailable.Add(op.Id);
					continue;
				}
				IntentCall call = new IntentCall { Operation = op.Id, Source = originalText, Evidence = 0.7 };
				if (c.TryGetProperty("slots", out JsonElement slots) && slots.ValueKind == JsonValueKind.Object)
				{
					foreach (JsonProperty p in slots.EnumerateObject())
					{
						string v = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : p.Value.ValueKind == JsonValueKind.Number ? p.Value.GetRawText() : p.Value.ValueKind == JsonValueKind.True ? "true" : p.Value.ValueKind == JsonValueKind.False ? "false" : null;
						if (v == null)
						{
							r.Rejected.Add("value of '" + p.Name + "' is not a plain value");
							call = null;
							break;
						}
						call.Slots[p.Name] = v;
					}
				}
				if (call == null)
				{
					continue;
				}
				string invalid = op.Validate(call);
				if (invalid != null)
				{
					r.Rejected.Add(invalid);
					continue;
				}
				if (op.Module == "Intent")
				{
					r.Rejected.Add("the model may not use " + op.Id);
					continue;
				}
				good.Add(call);
			}
			if (r.Rejected.Count > 0 && good.Count == 0 && unavailable.Count == 0)
			{
				return r;
			}
			if (r.Rejected.Count > 0)
			{
				// a partly invalid answer is not run at all: the person is asked instead
				good.Clear();
				unavailable.Clear();
				return r;
			}
			if (good.Count > 0)
			{
				res.Decision = Decision.Act;
				res.Calls = good;
				res.Confidence = 0.7;
				res.Code = "";
				res.Trace.Add("answered by the language model; checked by the built-in rules");
				res.Unavailable = unavailable;
			}
			else if (unavailable.Count > 0)
			{
				res.Decision = Decision.Unavailable;
				res.Unavailable = unavailable;
				res.Confidence = 0.7;
				res.Code = "E1112";
			}
			return r;
		}
	}
}

/// <summary>The optional online helper. It is asked only when the gate is ready AND the built-in grammar did not understand.</summary>
public sealed class LlmAssist
{
	private readonly Func<IntentOptions> _options;

	private readonly Func<string> _key;

	private readonly ILlmClient _client;

	public LlmAssist(Func<IntentOptions> options, Func<string> key, ILlmClient client)
	{
		_options = options;
		_key = key;
		_client = client;
	}

	/// <summary>Number of requests sent so far (the window shows it).</summary>
	public int Sent { get; private set; }

	public string LastBody { get; private set; } = "";

	public LlmState State => LlmGate.Check(_options(), !string.IsNullOrEmpty(_key()));

	/// <summary>The exact body that would be sent for this text; never sends.</summary>
	public LlmRequest Preview(string text, OperationRegistry reg, DateTime today, Lang lang)
	{
		return LlmRequestBuilder.Build(text, reg, today, lang, _options());
	}

	/// <summary>Returns a better parse, or null when nothing was sent or the answer was not usable.</summary>
	public LlmResponseReader.Reading TryAssist(string text, OperationRegistry reg, IntentContext ctx, ParseResult local, CancellationToken ct)
	{
		if (State != LlmState.Ready)
		{
			return null;
		}
		if (local.Decision == Decision.Act || local.Decision == Decision.Unavailable)
		{
			return null;
		}
		// a refusal ("don't add a dog") is never turned into an action by a second opinion
		if (local.Decision == Decision.Nothing && local.Code == "W1111")
		{
			return null;
		}
		IntentOptions o = _options();
		LlmRequest req = LlmRequestBuilder.Build(text, reg, ctx.Today, local.Language, o);
		LastBody = req.Body;
		string answer;
		try
		{
			Sent++;
			answer = _client.Complete(req, _key(), Math.Max(3, o.LlmTimeoutSeconds), ct);
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception)
		{
			return new LlmResponseReader.Reading { Result = new ParseResult { Input = text, Language = local.Language, Decision = Decision.Nothing, Code = "W1118" }, Rejected = { "the service did not answer" } };
		}
		return LlmResponseReader.Read(answer, text, reg, local.Language);
	}
}

/// <summary>Sends the request over https. Used by the plug-in only; the tests use a fake client.</summary>
public sealed class HttpLlmClient : ILlmClient
{
	public string Complete(LlmRequest request, string apiKey, int timeoutSeconds, CancellationToken ct)
	{
		if (!LlmGate.IsHttps(request.Url))
		{
			throw new InvalidOperationException("The language model address must be https.");
		}
		NetworkGate.Record(NetPurpose.Llm, new Uri(request.Url).Host);
		using (System.Net.Http.HttpClient http = new System.Net.Http.HttpClient(SafeHttp.NewHandler()) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) })
		{
			using (System.Net.Http.HttpRequestMessage m = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, request.Url))
			{
				m.Headers.TryAddWithoutValidation("x-api-key", apiKey);
				m.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
				m.Content = new System.Net.Http.StringContent(request.Body, Encoding.UTF8, "application/json");
				using (System.Net.Http.HttpResponseMessage r = http.SendAsync(m, ct).GetAwaiter().GetResult())
				{
					if (!r.IsSuccessStatusCode)
					{
						throw new System.Net.Http.HttpRequestException("HTTP " + ((int)r.StatusCode).ToString(CultureInfo.InvariantCulture));
					}
					return SafeHttp.Decode(SafeHttp.ReadCappedAsync(r.Content, 1024 * 1024, ct).GetAwaiter().GetResult(), r.Content);
				}
			}
		}
	}
}
