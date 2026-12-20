using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Intent;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 M-2: Undo of a plan and the roll-back of a plan that fails half way must really take the plan's changes back, and only the plan's changes.</summary>
public class PlanUndoTests
{
	/// <summary>A model of a Rhino document that fires the same event sequences as Rhino: Add; Delete; Replace followed by Delete and Add of the same id; attribute changes; layers.</summary>
	private sealed class FakeDoc : IJournalTarget
	{
		public sealed class Obj { public string Geometry; public string Attributes; public bool Deleted; public uint Serial; }

		public readonly Dictionary<Guid, Obj> Objects = new Dictionary<Guid, Obj>();
		public readonly Dictionary<Guid, string> Layers = new Dictionary<Guid, string>();
		public readonly Dictionary<string, string> Text = new Dictionary<string, string>();
		public readonly HashSet<Guid> LayersInUse = new HashSet<Guid>();
		public ChangeJournal Journal; // the object that listens (like RhinoPlanRecorder)
		public bool Listening;
		public HashSet<Guid> UndeletableNever = new HashSet<Guid>();
		private uint _serial;

		public Guid Add(string geometry, string attributes = "")
		{
			Guid id = Guid.NewGuid();
			Objects[id] = new Obj { Geometry = geometry, Attributes = attributes, Serial = ++_serial };
			if (Listening) Journal.Added(id);
			return id;
		}

		public void DeleteByUser(Guid id)
		{
			Obj o = Objects[id];
			o.Deleted = true;
			if (Listening) Journal.Deleted(id, o.Serial);
		}

		/// <summary>ObjectTable.Replace: ReplaceRhinoObject, then DeleteRhinoObject, then AddRhinoObject for the same id.</summary>
		public void Replace(Guid id, string geometry)
		{
			Obj old = Objects[id];
			if (Listening)
			{
				Journal.Replacing(id, () => old.Geometry, () => old.Attributes);
				Journal.Deleted(id, old.Serial);
			}
			Objects[id] = new Obj { Geometry = geometry, Attributes = old.Attributes, Serial = ++_serial };
			if (Listening) Journal.Added(id);
		}

		public void ModifyAttributes(Guid id, string attributes)
		{
			Obj o = Objects[id];
			if (Listening) Journal.AttributesChanging(id, () => o.Attributes);
			o.Attributes = attributes;
		}

		public Guid AddLayer(string name)
		{
			Guid id = Guid.NewGuid();
			Layers[id] = name;
			if (Listening) Journal.TableAdded(JournalTable.Layer, id);
			return id;
		}

		public void ModifyLayer(Guid id, string state)
		{
			if (Listening) Journal.TableChanging(JournalTable.Layer, id, () => Layers[id]);
			Layers[id] = state;
		}

		public void SetText(string key, string value) => Text[key] = value;

		public bool IsPresent(Guid id) => Objects.TryGetValue(id, out Obj o) && !o.Deleted;
		public bool Delete(Guid id) { Objects[id].Deleted = true; return true; }
		public bool Undelete(Guid id, object token)
		{
			if (UndeletableNever.Contains(id) || !Objects.TryGetValue(id, out Obj o) || !(token is uint)) return false;
			o.Deleted = false; return true;
		}
		public bool RestoreGeometry(Guid id, object saved) { Objects[id].Geometry = (string)saved; return true; }
		public bool RestoreAttributes(Guid id, object saved) { Objects[id].Attributes = (string)saved; return true; }
		public bool RemoveTableItem(JournalTable table, Guid id)
		{
			if (LayersInUse.Contains(id) || Objects.Values.Any(o => !o.Deleted && o.Attributes == "layer:" + id)) return false;
			return Layers.Remove(id) || true;
		}
		public bool RestoreTableItem(JournalTable table, Guid id, object saved) { Layers[id] = (string)saved; return true; }
		public void Release(object saved) { }

		public string Snapshot() => string.Join("|", Objects.Where(kv => !kv.Value.Deleted).OrderBy(kv => kv.Key).Select(kv => kv.Key.ToString("N").Substring(0, 6) + ":" + kv.Value.Geometry + "/" + kv.Value.Attributes))
			+ "#" + string.Join("|", Layers.OrderBy(kv => kv.Key).Select(kv => kv.Value)) + "#" + string.Join("|", Text.OrderBy(kv => kv.Key.Length).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + kv.Value));
	}

	/// <summary>The plug-in host: BeginPlan starts a journal that listens to the document, UndoPlan undoes the journal.</summary>
	private sealed class Host : IIntentHost
	{
		private readonly FakeDoc _doc;
		private ChangeJournal _journal;
		public int UndoCalls;
		public Host(FakeDoc doc) { _doc = doc; }

		public T Service<T>() where T : class => null;

		public void BeginPlan(string title)
		{
			_journal?.Dispose();
			_journal = new ChangeJournal(_doc);
			var before = new Dictionary<string, string>(_doc.Text);
			_journal.AddSideState("the document text", () =>
			{
				DocTextState.Plan(_doc.Text, before, new[] { "" }, out var del, out var set);
				foreach (string k in del) _doc.Text.Remove(k);
				foreach (var kv in set) _doc.Text[kv.Key] = kv.Value;
				return true;
			});
			_doc.Journal = _journal;
			_doc.Listening = true;
		}

		public void EndPlan() { _doc.Listening = false; }

		public bool UndoPlan()
		{
			UndoCalls++;
			if (_journal == null) return false;
			_doc.Listening = false;
			JournalReport r = _journal.Undo();
			_journal = null;
			return r.Complete;
		}

		public void Report(string text) { }
	}

	private static PlanStep Step(string text, Func<IIntentHost, StepResult> run, bool readOnly = false) => new PlanStep { Operation = text, Text = new Bilingual(text, text), Run = run, ReadOnly = readOnly };

	private static ActionPlan Plan(params PlanStep[] steps)
	{
		var p = new ActionPlan { Request = "test plan" };
		p.Steps.AddRange(steps);
		p.Preview(Lang.En);
		p.Confirm();
		return p;
	}

	private static StepResult Ok(string m = "ok") => StepResult.Done(1, new Bilingual(m, m));

	[Fact]
	public void AFailedPlanRollsBackTheObjectsItAddedTheOnesItReplacedAndDeleted_andLeavesWhatTheUserDidBeforeIt()
	{
		var doc = new FakeDoc();
		Guid userA = doc.Add("A-by-the-user");               // the unrelated thing done before the plan: must survive the roll-back
		Guid wall = doc.Add("wall", "layer:Walls");
		Guid tree = doc.Add("tree");
		doc.SetText("Terra.Job.x", "old");
		string before = doc.Snapshot();
		var host = new Host(doc);
		ActionPlan plan = Plan(
			Step("add two things", h => { doc.Add("new-1"); doc.Add("new-2"); return Ok(); }),
			Step("change a wall and remove a tree", h => { doc.Replace(wall, "taller wall"); doc.ModifyAttributes(wall, "layer:Other"); doc.DeleteByUser(tree); doc.SetText("Terra.Job.x", "new"); doc.SetText("Terra.Extra", "1"); return Ok(); }),
			Step("this one fails", h => { doc.Add("half-done"); return StepResult.Fail(new Bilingual("boom", "boum")); }));
		PlanOutcome o = plan.Apply(host);
		Assert.False(o.Ok);
		Assert.Equal(2, o.StepsRun);
		Assert.Equal(PlanState.Failed, plan.State);
		Assert.Equal(1, host.UndoCalls);
		Assert.Equal(before, doc.Snapshot());                  // the document is exactly as before, including the user's own object A
		Assert.True(doc.IsPresent(userA));
		Assert.Contains(o.Messages, m => m.En.Contains("taken back"));
	}

	[Fact]
	public void AStepThatFailsAfterChangingSomethingIsRolledBackEvenWhenNoStepFinished()
	{
		var doc = new FakeDoc();
		doc.Add("keep");
		string before = doc.Snapshot();
		var host = new Host(doc);
		PlanOutcome o = Plan(Step("breaks half way", h => { doc.Add("x"); doc.SetText("k", "v"); throw new TerraException(new Msg("E1", Severity.Block, "bad", "", "")); })).Apply(host);
		Assert.False(o.Ok);
		Assert.Equal(0, o.StepsRun);
		Assert.Equal(before, doc.Snapshot());
		Assert.Equal(1, host.UndoCalls);
	}

	[Fact]
	public void UndoAfterApplyUsesTheHostThatAppliedThePlan_notANewOne()
	{
		var doc = new FakeDoc();
		Guid a = doc.Add("A");
		string before = doc.Snapshot();
		var applying = new Host(doc);
		ActionPlan plan = Plan(Step("add", h => { doc.Add("n1"); doc.Add("n2"); return Ok(); }), Step("move", h => { doc.Replace(a, "A moved"); return Ok(); }));
		Assert.True(plan.Apply(applying).Ok);
		Assert.NotEqual(before, doc.Snapshot());
		var other = new Host(doc); // what IntentSession's host factory hands out later: it has no record
		Assert.True(plan.Undo(other));
		Assert.Equal(before, doc.Snapshot());
		Assert.Equal(PlanState.Undone, plan.State);
		Assert.Equal(1, applying.UndoCalls);
		Assert.Equal(0, other.UndoCalls);
		Assert.False(plan.Undo(other)); // already undone
	}

	[Fact]
	public void TwoPlansInOneSessionAreUndoneOneAtATime()
	{
		var doc = new FakeDoc();
		string s0 = doc.Snapshot();
		var h1 = new Host(doc);
		ActionPlan p1 = Plan(Step("one", h => { doc.Add("p1"); return Ok(); }));
		Assert.True(p1.Apply(h1).Ok);
		string s1 = doc.Snapshot();
		var h2 = new Host(doc);
		ActionPlan p2 = Plan(Step("two", h => { doc.Add("p2"); doc.SetText("t", "2"); return Ok(); }));
		Assert.True(p2.Apply(h2).Ok);
		Assert.True(p2.Undo(null));
		Assert.Equal(s1, doc.Snapshot());       // only the second plan went
		Assert.True(p1.Undo(null));
		Assert.Equal(s0, doc.Snapshot());
	}

	[Fact]
	public void WhenSomethingCannotBeTakenBackThePlanSaysSoInsteadOfClaimingItWas()
	{
		var doc = new FakeDoc();
		Guid tree = doc.Add("tree");
		doc.UndeletableNever.Add(tree);
		var host = new Host(doc);
		PlanOutcome o = Plan(
			Step("delete the tree", h => { doc.DeleteByUser(tree); return Ok(); }),
			Step("fail", h => StepResult.Fail(new Bilingual("no", "non")))).Apply(host);
		Assert.False(o.Ok);
		Assert.DoesNotContain(o.Messages, m => m.En.Contains("were taken back"));
		Assert.Contains(o.Messages, m => m.En.Contains("could not be taken back"));
		Assert.Contains(o.Messages, m => m.Fr.Contains("n'a pas pu être annulée"));
		// the undo of an applied plan with the same problem returns false
		var doc2 = new FakeDoc();
		Guid t2 = doc2.Add("tree");
		doc2.UndeletableNever.Add(t2);
		var h2 = new Host(doc2);
		ActionPlan p = Plan(Step("delete", h => { doc2.DeleteByUser(t2); return Ok(); }));
		Assert.True(p.Apply(h2).Ok);
		Assert.False(p.Undo(null));
		Assert.NotEqual(PlanState.Undone, p.State);
	}

	[Fact]
	public void ReadOnlyPlansAreNotRecordedAndNothingIsUndone()
	{
		var doc = new FakeDoc();
		var host = new Host(doc);
		ActionPlan p = Plan(Step("look", h => Ok(), readOnly: true));
		Assert.True(p.Apply(host).Ok);
		Assert.Equal(0, host.UndoCalls);
		Assert.False(p.Undo(host));
	}

	[Fact]
	public void TheJournalClassifiesTheReplaceDeleteAddSequenceAsOneObjectThatExistedBefore()
	{
		var doc = new FakeDoc();
		Guid id = doc.Add("v1", "a1");
		var j = new ChangeJournal(doc);
		doc.Journal = j; doc.Listening = true;
		doc.Replace(id, "v2");
		doc.Replace(id, "v3");           // replaced twice: the FIRST state is the one to put back
		doc.ModifyAttributes(id, "a2");
		Guid created = doc.Add("n");
		doc.Replace(created, "n2");      // an object the plan created and then replaced is still just deleted
		Assert.Empty(j.CreatedIds.Except(new[] { created }));
		Assert.Single(j.CreatedIds);
		JournalReport r = j.Undo();
		Assert.True(r.Complete, string.Join(";", r.Problems));
		Assert.Equal("v1", doc.Objects[id].Geometry);
		Assert.Equal("a1", doc.Objects[id].Attributes);
		Assert.False(doc.IsPresent(created));
		Assert.Equal(1, r.Removed);
		Assert.Equal(1, r.GeometryRestored);
		Assert.Equal(1, r.AttributesRestored);
	}

	[Fact]
	public void ObjectsDeletedThenReplacedAreBroughtBackWithTheirFirstState()
	{
		var doc = new FakeDoc();
		Guid id = doc.Add("v1", "a1");
		var j = new ChangeJournal(doc);
		doc.Journal = j; doc.Listening = true;
		doc.Replace(id, "v2");
		doc.DeleteByUser(id);
		Assert.False(doc.IsPresent(id));
		JournalReport r = j.Undo();
		Assert.True(r.Complete);
		Assert.True(doc.IsPresent(id));
		Assert.Equal("v1", doc.Objects[id].Geometry);
		Assert.Equal(1, r.Undeleted);
	}

	[Fact]
	public void LayersAddedByThePlanAreRemovedAfterTheirObjects_andChangedLayersComeBack()
	{
		var doc = new FakeDoc();
		Guid existing = doc.AddLayer("Existing:visible");
		var j = new ChangeJournal(doc);
		doc.Journal = j; doc.Listening = true;
		Guid added = doc.AddLayer("Plants");
		Guid o = doc.Add("shrub", "layer:" + added);   // on the new layer: the layer can only go after the object
		doc.ModifyLayer(existing, "Existing:hidden");
		doc.ModifyLayer(existing, "Existing:locked");
		JournalReport r = j.Undo();
		Assert.True(r.Complete, string.Join(";", r.Problems));
		Assert.False(doc.Layers.ContainsKey(added));
		Assert.Equal("Existing:visible", doc.Layers[existing]);
		Assert.False(doc.IsPresent(o));
		Assert.Equal(1, r.TableItemsRemoved);
		Assert.Equal(1, r.TableItemsRestored);
	}

	[Fact]
	public void ALayerThatIsStillInUseIsReportedNotSilentlyLeft()
	{
		var doc = new FakeDoc();
		var j = new ChangeJournal(doc);
		doc.Journal = j; doc.Listening = true;
		Guid added = doc.AddLayer("Mine");
		doc.LayersInUse.Add(added);
		JournalReport r = j.Undo();
		Assert.False(r.Complete);
		Assert.Single(r.Problems);
	}

	[Fact]
	public void SideStatesAreRestoredLast_andAFailingOneIsReported()
	{
		var doc = new FakeDoc();
		var order = new List<string>();
		var j = new ChangeJournal(doc);
		j.AddSideState("first", () => { order.Add("first"); return true; });
		j.AddSideState("second", () => { order.Add("second"); return false; });
		JournalReport r = j.Undo();
		Assert.Equal(new[] { "second", "first" }, order);
		Assert.False(r.Complete);
		Assert.Contains("second", r.Problems.Single());
		Assert.Equal(0, j.Count); // emptied
	}

	[Fact]
	public void TheHostAndTheRecorderUseTheRecordNotRhinoUndo()
	{
		string hosts = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/IntentHosts.cs"));
		Assert.DoesNotContain("BeginUndoRecord", hosts);
		Assert.DoesNotContain("EndUndoRecord", hosts);
		Assert.DoesNotContain("_doc.Undo()", hosts);
		Assert.Contains("RhinoPlanRecorder", hosts);
		string rec = SourceTree.Code(SourceTree.Path_("src/Terra.Rhino/Terra.RhinoBuild/RhinoPlanRecorder.cs"));
		foreach (string ev in new[] { "AddRhinoObject", "DeleteRhinoObject", "UndeleteRhinoObject", "ReplaceRhinoObject", "ModifyObjectAttributes", "LayerTableEvent", "InstanceDefinitionTableEvent" })
		{
			Assert.Contains("RhinoDoc." + ev + " +=", rec);
			Assert.Contains("RhinoDoc." + ev + " -=", rec);
		}
		string plan = File.ReadAllText(SourceTree.Path_("src/Terra.Intent/Plan.cs"));
		Assert.Contains("AppliedHost", plan);
		string engine = File.ReadAllText(SourceTree.Path_("src/Terra.Intent/Engine.cs"));
		Assert.Contains("p.Undo(", engine);
	}
}

/// <summary>AUD-2 m-7: the command-line form of TerrainDo takes the whole sentence.</summary>
public class TerrainDoLineTests
{
	[Fact]
	public void TheCommandLineSentenceIsReadWithGetLiteralString_soSpacesDoNotEndIt()
	{
		string text = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerrainDo.cs"));
		int run = text.IndexOf("private static Result RunLine(", StringComparison.Ordinal);
		Assert.True(run > 0);
		string body = text.Substring(run, 700);
		Assert.Contains("gs.GetLiteralString()", body);
		Assert.DoesNotContain("gs.Get()", body);
		// every free-text prompt reads the whole line; only single-word prompts (a help topic, an export format) may use the space-terminated Get()
		var singleWord = new[] { "TerrainHelp.cs", "TerrainExport.cs" };
		int prompts = 0;
		foreach (string f in SourceTree.RhinoLayer())
		{
			string[] lines = SourceTree.Code(f).Split('\n');
			for (int i2 = 0; i2 < lines.Length; i2++)
			{
				System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(lines[i2], @"(?:var |GetString )(\w+) = new GetString\(\)");
				if (!m.Success) continue;
				string v = m.Groups[1].Value;
				for (int k = i2 + 1; k < Math.Min(lines.Length, i2 + 25); k++)
				{
					if (System.Text.RegularExpressions.Regex.IsMatch(lines[k], @"\b" + v + @"\.GetLiteralString\(\)")) { prompts++; break; }
					if (System.Text.RegularExpressions.Regex.IsMatch(lines[k], @"\b" + v + @"\.Get\(\)"))
					{
						prompts++;
						Assert.True(singleWord.Contains(SourceTree.Name(f)), "GetString.Get() (a space ends the text) in " + SourceTree.Name(f) + " line " + (i2 + 1));
						break;
					}
				}
			}
		}
		Assert.True(prompts >= 20, "free-text prompts: " + prompts);
	}
}
