using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.Intent;

/// <summary>A text in both languages. Every sentence the layer shows exists in English and French.</summary>
public sealed class Bilingual
{
	public string En = "";

	public string Fr = "";

	public Bilingual()
	{
	}

	/// <summary>
	/// <see cref="OpHelp.Format"/> writes a decimal point as this mark so that the same number is a point in the English text and a comma in the French one
	/// (QC-1 N-9: "Augmenter de 0.1", "-1.75 m ... (0,4 à 2,4 m)" in one sentence). The constructor settles it; the mark never leaves this class.
	/// </summary>
	internal const char DecimalMark = '\uE000';

	public Bilingual(string en, string fr)
	{
		En = en == null ? "" : en.Replace(DecimalMark, '.');
		Fr = fr == null ? "" : fr.Replace(DecimalMark, ',');
	}

	public string Get(Lang l) => l == Lang.Fr ? (string.IsNullOrEmpty(Fr) ? En : Fr) : En;

	public override string ToString() => En;

	public static Bilingual Join(string sep, IEnumerable<Bilingual> parts)
	{
		List<Bilingual> list = parts.ToList();
		return new Bilingual(string.Join(sep, list.Select(p => p.En)), string.Join(sep, list.Select(p => p.Fr)));
	}

	public static Bilingual operator +(Bilingual a, Bilingual b) => new Bilingual(a.En + b.En, a.Fr + b.Fr);
}

public enum Decision
{
	/// <summary>A plan can be shown; nothing is applied before the person confirms.</summary>
	Act,
	/// <summary>A question must be answered first.</summary>
	Ask,
	/// <summary>Nothing to do: not a request, a request not to do something, or not understood.</summary>
	Nothing,
	/// <summary>The request is understood but the module that does it is not built yet.</summary>
	Unavailable
}

public enum Band
{
	/// <summary>Do not act: ask or say that it was not understood.</summary>
	Low,
	/// <summary>Show the plan with a warning to check it.</summary>
	Probable,
	/// <summary>Show the plan; the request was fully explained.</summary>
	Confident
}

public sealed class ChoiceOption
{
	public string Id = "";

	public Bilingual Label = new Bilingual();

	/// <summary>Slot values that this choice puts into the call.</summary>
	public Dictionary<string, string> Set = new Dictionary<string, string>(StringComparer.Ordinal);
}

/// <summary>A question the person must answer before a plan can be made.</summary>
public sealed class Question
{
	public string Id = "";

	public Bilingual Text = new Bilingual();

	public List<ChoiceOption> Options = new List<ChoiceOption>();

	/// <summary>Index of the call the answer completes (-1 when the question concerns the whole request).</summary>
	public int CallIndex = -1;

	/// <summary>The slot that a typed answer fills (empty when only the options are valid).</summary>
	public string FreeSlot = "";

	public string Code = "";

	/// <summary>The call that the answer completes (what the request already said).</summary>
	public IntentCall Partial;

	/// <summary>The words of the clause the question is about.</summary>
	public string Source = "";
}

/// <summary>One thing the layer decided to do, as an operation id and slot values. Numbers are metres, degrees, years; dates are yyyy-MM-dd.</summary>
public sealed class IntentCall
{
	public string Operation = "";

	public SortedDictionary<string, string> Slots = new SortedDictionary<string, string>(StringComparer.Ordinal);

	public List<Bilingual> Assumptions = new List<Bilingual>();

	public string Source = "";

	public double Evidence = 1.0;

	/// <summary>Detail an operation keeps for its own planning (the material request of the material module).</summary>
	public object Payload;

	public bool Has(string key) => Slots.ContainsKey(key);

	public string Str(string key, string fallback = "") => Slots.TryGetValue(key, out string v) ? v : fallback;

	public double Num(string key, double fallback = double.NaN)
	{
		if (Slots.TryGetValue(key, out string v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
		{
			return d;
		}
		return fallback;
	}

	public bool Bool(string key) => Slots.TryGetValue(key, out string v) && v == "true";

	public IntentCall Set(string key, double value)
	{
		Slots[key] = TextTools.Num(value);
		return this;
	}

	public IntentCall Set(string key, string value)
	{
		Slots[key] = value;
		return this;
	}

	public IntentCall Set(string key, bool value)
	{
		Slots[key] = value ? "true" : "false";
		return this;
	}

	public override string ToString()
	{
		return Operation + (Slots.Count > 0 ? " " + string.Join(" ", Slots.Select(kv => kv.Key + "=" + kv.Value)) : "");
	}
}

/// <summary>The outcome of understanding one request.</summary>
public sealed class ParseResult
{
	public string Input = "";

	public Lang Language;

	public Decision Decision;

	public double Confidence;

	public Band Band
	{
		get
		{
			if (Confidence >= ConfidenceModel.ConfidentAt)
			{
				return Band.Confident;
			}
			return Confidence >= ConfidenceModel.ProbableAt ? Band.Probable : Band.Low;
		}
	}

	public List<IntentCall> Calls = new List<IntentCall>();

	public Question Question;

	/// <summary>Things worth telling the person: a negation that was respected, words that were not used.</summary>
	public List<Bilingual> Notes = new List<Bilingual>();

	/// <summary>For Decision.Unavailable: the operations that are not available yet.</summary>
	public List<string> Unavailable = new List<string>();

	/// <summary>Why the layer decided what it decided (shown on request, and used by tests).</summary>
	public List<string> Trace = new List<string>();

	/// <summary>The code of the message that explains a Nothing or Ask (E/W/I 1110 to 1119).</summary>
	public string Code = "";

	public string Describe()
	{
		return Decision + " " + string.Join(" && ", Calls.Select(c => c.ToString())) + (Question != null ? " ?" + Question.Id : "");
	}
}

/// <summary>An object of the document as the language layer sees it. The host (Rhino shell, a test) fills it in.</summary>
public sealed class SceneItem
{
	public string Id = "";

	public SceneKind Kind;

	public string Name = "";

	public string Layer = "";

	public string GroupId = "";

	/// <summary>Plan position of the centre in metres.</summary>
	public double X;

	public double Y;

	public double Z;

	public bool Selected;

	/// <summary>The figure options when the object is a person made by Terrain Builder.</summary>
	public FigurePersonOptions Person;

	/// <summary>Height in metres of a tree, building or other upright object when known (NaN when not).</summary>
	public double HeightM = double.NaN;

	/// <summary>Footprint outline in plan metres (used for orientation).</summary>
	public List<double[]> Outline = new List<double[]>();
}

/// <summary>What the layer knows about the document and the person when it reads a request.</summary>
public sealed class IntentContext
{
	public DateTime Today = DateTime.Today;

	public Lang Lang = Lang.En;

	public List<SceneItem> Scene = new List<SceneItem>();

	/// <summary>The place of the document (NaN when it has none): needed to say which solstice is the summer one.</summary>
	public double Latitude = double.NaN;

	public double Longitude = double.NaN;

	public string SiteName = "";

	/// <summary>The model's length unit in metres per unit. The Rhino shell fills it with RhinoUnits; the language layer works in metres.</summary>
	public double UnitsPerMetre = 1.0;

	public bool HasSite => !double.IsNaN(Latitude) && !double.IsNaN(Longitude);

	public IEnumerable<SceneItem> Selection => Scene.Where(s => s.Selected);

	public IReadOnlyList<SceneKind> SelectedKinds => Selection.Select(s => s.Kind).Distinct().ToList();
}
