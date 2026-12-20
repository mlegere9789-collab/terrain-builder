using System;
using System.Collections.Generic;
using Rhino;
using Rhino.DocObjects;
using Rhino.DocObjects.Tables;
using Rhino.Geometry;
using Terra.Core;

namespace Terra.RhinoBuild;

/// <summary>
/// Records what a natural-language plan does to the document and takes it back (compile-only shell around <see cref="ChangeJournal"/>, which holds the decisions
/// and has the headless tests). Inside a running command RhinoDoc.BeginUndoRecord returns 0 and RhinoDoc.Undo would undo the record BEFORE the command, so the
/// plan keeps its own record from Rhino's object, layer and block events plus a copy of the document text, the Rhino sun and the earth anchor (AUD-2 M-2).
/// What Rhino does not report (for example a material added to the material table) is not recorded; the report of <see cref="Undo"/> says so when something stayed.
/// </summary>
public sealed class RhinoPlanRecorder : IDisposable
{
	private sealed class Target : IJournalTarget
	{
		private readonly RhinoDoc _doc;

		public Target(RhinoDoc doc)
		{
			_doc = doc;
		}

		public bool IsPresent(Guid id)
		{
			RhinoObject o = _doc.Objects.FindId(id);
			return o != null && !o.IsDeleted;
		}

		public bool Delete(Guid id)
		{
			return _doc.Objects.Delete(id, true);
		}

		public bool Undelete(Guid id, object token)
		{
			if (token is uint serial)
			{
				return _doc.Objects.Undelete(serial);
			}
			return false;
		}

		public bool RestoreGeometry(Guid id, object saved)
		{
			GeometryBase g = saved as GeometryBase;
			return g != null && _doc.Objects.Replace(id, g, true);
		}

		public bool RestoreAttributes(Guid id, object saved)
		{
			ObjectAttributes a = saved as ObjectAttributes;
			return a != null && _doc.Objects.ModifyAttributes(id, a, true);
		}

		public bool RemoveTableItem(JournalTable table, Guid id)
		{
			if (table == JournalTable.Layer)
			{
				Layer layer = _doc.Layers.FindId(id);
				return layer == null || layer.IsDeleted || _doc.Layers.Delete(layer.Index, true);
			}
			InstanceDefinition def = _doc.InstanceDefinitions.Find(id, true);
			if (def == null)
			{
				return true;
			}
			return def.GetReferences(1).Length == 0 && _doc.InstanceDefinitions.Delete(def.Index, false, true);
		}

		public bool RestoreTableItem(JournalTable table, Guid id, object saved)
		{
			Layer old = saved as Layer;
			if (table != JournalTable.Layer || old == null)
			{
				return false;
			}
			Layer now = _doc.Layers.FindId(id);
			return now != null && _doc.Layers.Modify(old, now.Index, true);
		}

		public void Release(object saved)
		{
			(saved as IDisposable)?.Dispose();
		}
	}

	private readonly RhinoDoc _doc;

	private readonly ChangeJournal _journal;

	private bool _listening;

	private bool _paused;

	public RhinoPlanRecorder(RhinoDoc doc)
	{
		_doc = doc ?? throw new ArgumentNullException(nameof(doc));
		_journal = new ChangeJournal(new Target(doc));
	}

	/// <summary>The changes recorded so far (objects and tables).</summary>
	public int Recorded => _journal.Count;

	/// <summary>Takes a copy of the document text, the sun and the earth anchor and starts listening to the document's events.</summary>
	public void Start()
	{
		if (_listening)
		{
			return;
		}
		SnapshotSideStates();
		RhinoDoc.AddRhinoObject += OnAdd;
		RhinoDoc.DeleteRhinoObject += OnDelete;
		RhinoDoc.UndeleteRhinoObject += OnUndelete;
		RhinoDoc.ReplaceRhinoObject += OnReplace;
		RhinoDoc.ModifyObjectAttributes += OnModify;
		RhinoDoc.LayerTableEvent += OnLayer;
		RhinoDoc.InstanceDefinitionTableEvent += OnBlock;
		_listening = true;
	}

	/// <summary>Stops listening. The record stays for <see cref="Undo"/>.</summary>
	public void Stop()
	{
		if (!_listening)
		{
			return;
		}
		RhinoDoc.AddRhinoObject -= OnAdd;
		RhinoDoc.DeleteRhinoObject -= OnDelete;
		RhinoDoc.UndeleteRhinoObject -= OnUndelete;
		RhinoDoc.ReplaceRhinoObject -= OnReplace;
		RhinoDoc.ModifyObjectAttributes -= OnModify;
		RhinoDoc.LayerTableEvent -= OnLayer;
		RhinoDoc.InstanceDefinitionTableEvent -= OnBlock;
		_listening = false;
	}

	private void SnapshotSideStates()
	{
		Dictionary<string, string> text = new Dictionary<string, string>(StringComparer.Ordinal);
		for (int i = 0; i < _doc.Strings.Count; i++)
		{
			string key = _doc.Strings.GetKey(i);
			if (key != null)
			{
				text[key] = _doc.Strings.GetValue(key);
			}
		}
		_journal.AddSideState(Terra.Core.Localization.T("plan.side.doctext"), () =>
		{
			Dictionary<string, string> now = new Dictionary<string, string>(StringComparer.Ordinal);
			for (int i = 0; i < _doc.Strings.Count; i++)
			{
				string key = _doc.Strings.GetKey(i);
				if (key != null)
				{
					now[key] = _doc.Strings.GetValue(key);
				}
			}
			DocTextState.Plan(now, text, new[] { "" }, out List<string> toDelete, out Dictionary<string, string> toSet);
			foreach (string key in toDelete)
			{
				_doc.Strings.Delete(key);
			}
			foreach (KeyValuePair<string, string> kv in toSet)
			{
				_doc.Strings.SetString(kv.Key, kv.Value);
			}
			return true;
		});
		Rhino.Render.Sun sun = _doc.Lights.Sun;
		if (sun != null)
		{
			Rhino.Render.Sun copy = new Rhino.Render.Sun();
			copy.CopyFrom(sun);
			_journal.AddSideState(Terra.Core.Localization.T("plan.side.sun"), () =>
			{
				Rhino.Render.Sun live = _doc.Lights.Sun;
				if (live == null)
				{
					return false;
				}
				live.CopyFrom(copy);
				return true;
			}, () => copy.Dispose());
		}
		EarthAnchorPoint anchor = _doc.EarthAnchorPoint;
		EarthAnchorPoint saved = new EarthAnchorPoint
		{
			EarthBasepointLatitude = anchor.EarthBasepointLatitude,
			EarthBasepointLongitude = anchor.EarthBasepointLongitude,
			EarthBasepointElevation = anchor.EarthBasepointElevation,
			EarthBasepointElevationZero = anchor.EarthBasepointElevationZero,
			ModelBasePoint = anchor.ModelBasePoint,
			ModelNorth = anchor.ModelNorth,
			ModelEast = anchor.ModelEast,
			Name = anchor.Name,
			Description = anchor.Description
		};
		_journal.AddSideState(Terra.Core.Localization.T("plan.side.anchor"), () =>
		{
			_doc.EarthAnchorPoint = saved;
			return true;
		}, () => saved.Dispose());
	}

	private bool Mine(RhinoDoc d) => !_paused && d != null && ReferenceEquals(d, _doc);

	private void OnAdd(object sender, RhinoObjectEventArgs e)
	{
		if (Mine(e.TheObject?.Document))
		{
			_journal.Added(e.ObjectId);
		}
	}

	private void OnDelete(object sender, RhinoObjectEventArgs e)
	{
		if (Mine(e.TheObject?.Document))
		{
			_journal.Deleted(e.ObjectId, e.TheObject.RuntimeSerialNumber);
		}
	}

	private void OnUndelete(object sender, RhinoObjectEventArgs e)
	{
		if (Mine(e.TheObject?.Document))
		{
			_journal.Undeleted(e.ObjectId);
		}
	}

	private void OnReplace(object sender, RhinoReplaceObjectEventArgs e)
	{
		if (!Mine(e.Document))
		{
			return;
		}
		RhinoObject old = e.OldRhinoObject;
		_journal.Replacing(e.ObjectId, () => old?.Geometry?.Duplicate(), () => old?.Attributes?.Duplicate());
	}

	private void OnModify(object sender, RhinoModifyObjectAttributesEventArgs e)
	{
		if (!Mine(e.Document) || e.RhinoObject == null)
		{
			return;
		}
		ObjectAttributes before = e.OldAttributes;
		_journal.AttributesChanging(e.RhinoObject.Id, () => before?.Duplicate());
	}

	private void OnLayer(object sender, LayerTableEventArgs e)
	{
		if (!Mine(e.Document))
		{
			return;
		}
		if (e.EventType == LayerTableEventType.Added && e.NewState != null)
		{
			_journal.TableAdded(JournalTable.Layer, e.NewState.Id);
		}
		else if (e.EventType == LayerTableEventType.Modified && e.OldState != null)
		{
			Layer before = e.OldState;
			_journal.TableChanging(JournalTable.Layer, before.Id, () => new Layer
			{
				Name = before.Name,
				Color = before.Color,
				IsVisible = before.IsVisible,
				IsLocked = before.IsLocked,
				PlotColor = before.PlotColor,
				PlotWeight = before.PlotWeight,
				ParentLayerId = before.ParentLayerId,
			});
		}
	}

	private void OnBlock(object sender, InstanceDefinitionTableEventArgs e)
	{
		if (!Mine(e.Document))
		{
			return;
		}
		if (e.EventType == InstanceDefinitionTableEventType.Added && e.NewState != null)
		{
			_journal.TableAdded(JournalTable.Block, e.NewState.Id);
		}
	}

	/// <summary>Takes back what was recorded. The document is not recorded while it does this. Returns what was done and what stayed.</summary>
	public JournalReport Undo()
	{
		Stop();
		_paused = true;
		try
		{
			JournalReport r = _journal.Undo();
			_doc.Views.Redraw();
			return r;
		}
		finally
		{
			_paused = false;
		}
	}

	public void Dispose()
	{
		Stop();
		_journal.Dispose();
	}
}
