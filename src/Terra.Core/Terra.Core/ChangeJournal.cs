using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

/// <summary>A named table of the document whose entries a plan can add.</summary>
public enum JournalTable
{
	Layer,
	Block
}

/// <summary>What the journal needs from the document to put things back. The Rhino shell implements it; the tests use a model of a document.</summary>
public interface IJournalTarget
{
	/// <summary>The object exists and is not deleted.</summary>
	bool IsPresent(Guid id);

	/// <summary>Deletes the object (it stays in Rhino's own undo history).</summary>
	bool Delete(Guid id);

	/// <summary>Brings a deleted object back. <paramref name="token"/> is what <see cref="ChangeJournal.Deleted"/> was given for the last deletion (Rhino undeletes by the runtime serial number of the deleted object).</summary>
	bool Undelete(Guid id, object token);

	/// <summary>Puts back the geometry that was captured (<paramref name="saved"/> is what <see cref="ChangeJournal.Replacing"/> was given).</summary>
	bool RestoreGeometry(Guid id, object saved);

	bool RestoreAttributes(Guid id, object saved);

	/// <summary>Removes a layer or block definition that the plan added. False when it is still used or cannot be removed.</summary>
	bool RemoveTableItem(JournalTable table, Guid id);

	/// <summary>Puts a layer back to the state it had before the plan changed it.</summary>
	bool RestoreTableItem(JournalTable table, Guid id, object saved);

	/// <summary>Frees a captured state (native copies).</summary>
	void Release(object saved);
}

/// <summary>What <see cref="ChangeJournal.Undo"/> did.</summary>
public sealed class JournalReport
{
	public int Removed;

	public int Undeleted;

	public int GeometryRestored;

	public int AttributesRestored;

	public int TableItemsRemoved;

	public int TableItemsRestored;

	/// <summary>One line per thing that could not be taken back.</summary>
	public List<string> Problems = new List<string>();

	/// <summary>True only when every recorded change was taken back. Nothing recorded is also complete.</summary>
	public bool Complete => Problems.Count == 0;

	public int Changes => Removed + Undeleted + GeometryRestored + AttributesRestored + TableItemsRemoved + TableItemsRestored;

	public override string ToString()
	{
		return string.Format(CultureInfo.InvariantCulture, "removed {0}, restored {1}, geometry {2}, attributes {3}, tables {4}+{5}, problems {6}", Removed, Undeleted, GeometryRestored, AttributesRestored, TableItemsRemoved, TableItemsRestored, Problems.Count);
	}
}

/// <summary>
/// A record of what a natural-language plan did to the document, so that its Undo and the roll-back of a plan that fails half way really take the changes back.
/// RhinoCommon's RhinoDoc.BeginUndoRecord is for changes outside a command and returns 0 inside one, and a running command is already one undo record,
/// so the plan keeps its own record: the objects it added (to delete), the objects it deleted (to undelete), the geometry and attributes of the objects it replaced or
/// changed (captured on the first change, to put back), and the layers and block definitions it added. The first event on an object decides whether the plan
/// created it or found it. The journal holds no Rhino types; captured states are opaque objects handed back to the target.
/// </summary>
public sealed class ChangeJournal : IDisposable
{
	private sealed class Entry
	{
		public bool CreatedByPlan;

		public bool DeletedLast;

		public object UndeleteToken;

		public object Geometry;

		public object Attributes;
	}

	private sealed class TableEntry
	{
		public JournalTable Table;

		public Guid Id;

		public bool Added;

		public object Saved;
	}

	private sealed class SideState
	{
		public string Name;

		public Func<bool> Restore;

		public Action Release;
	}

	private readonly IJournalTarget _target;

	private readonly List<SideState> _sides = new List<SideState>();

	private readonly Dictionary<Guid, Entry> _objects = new Dictionary<Guid, Entry>();

	private readonly List<Guid> _order = new List<Guid>();

	private readonly List<TableEntry> _tables = new List<TableEntry>();

	private bool _disposed;

	public ChangeJournal(IJournalTarget target)
	{
		_target = target ?? throw new ArgumentNullException(nameof(target));
	}

	/// <summary>How many objects and table entries the journal knows about.</summary>
	public int Count => _objects.Count + _tables.Count + _sides.Count;

	/// <summary>The ids of the objects the plan created (still to be deleted by Undo).</summary>
	public IReadOnlyList<Guid> CreatedIds => _order.Where(i => _objects[i].CreatedByPlan).ToList();

	private Entry Touch(Guid id, bool created)
	{
		if (!_objects.TryGetValue(id, out Entry e))
		{
			e = new Entry { CreatedByPlan = created };
			_objects[id] = e;
			_order.Add(id);
		}
		return e;
	}

	/// <summary>An object was added. The first event on an id that was never seen means the plan created it; the add that follows a replace is the same object.</summary>
	public void Added(Guid id)
	{
		Touch(id, true).DeletedLast = false;
	}

	/// <summary>An object was deleted (or is about to be). If it was never seen it existed before the plan.</summary>
	public void Deleted(Guid id, object undeleteToken = null)
	{
		Entry e = Touch(id, false);
		e.DeletedLast = true;
		e.UndeleteToken = undeleteToken;
	}

	/// <summary>An object was undeleted.</summary>
	public void Undeleted(Guid id)
	{
		Touch(id, false).DeletedLast = false;
	}

	/// <summary>An object is about to be replaced or transformed. The captures run only when the object is met for the first time, so they copy its first state.</summary>
	public void Replacing(Guid id, Func<object> captureGeometry, Func<object> captureAttributes)
	{
		bool known = _objects.ContainsKey(id);
		Entry e = Touch(id, false);
		if (known && e.CreatedByPlan)
		{
			return;
		}
		if (e.Geometry == null && captureGeometry != null)
		{
			e.Geometry = captureGeometry();
		}
		if (e.Attributes == null && captureAttributes != null)
		{
			e.Attributes = captureAttributes();
		}
	}

	/// <summary>The attributes of an object are about to change.</summary>
	public void AttributesChanging(Guid id, Func<object> captureAttributes)
	{
		bool known = _objects.ContainsKey(id);
		Entry e = Touch(id, false);
		if (known && e.CreatedByPlan)
		{
			return;
		}
		if (e.Attributes == null && captureAttributes != null)
		{
			e.Attributes = captureAttributes();
		}
	}

	/// <summary>A layer or block definition was added by the plan.</summary>
	public void TableAdded(JournalTable table, Guid id)
	{
		if (!_tables.Any(t => t.Table == table && t.Id == id))
		{
			_tables.Add(new TableEntry { Table = table, Id = id, Added = true });
		}
	}

	/// <summary>A layer is about to change; the capture runs once, on the first change.</summary>
	public void TableChanging(JournalTable table, Guid id, Func<object> capture)
	{
		if (!_tables.Any(t => t.Table == table && t.Id == id))
		{
			_tables.Add(new TableEntry { Table = table, Id = id, Added = false, Saved = capture() });
		}
	}

	/// <summary>
	/// State outside the objects that the plan may change (the document text, the Rhino sun, the earth anchor): <paramref name="restore"/> puts it back and returns false when it cannot,
	/// <paramref name="release"/> frees what was captured. Restored after the objects, in the opposite order of registration.
	/// </summary>
	public void AddSideState(string name, Func<bool> restore, Action release = null)
	{
		_sides.Add(new SideState { Name = name, Restore = restore, Release = release });
	}

	/// <summary>
	/// Takes everything back, newest first: objects the plan created are deleted, objects it deleted are undeleted, replaced and changed objects get their first geometry and attributes back, then
	/// the layers and blocks the plan added are removed (after their objects are gone) and changed layers are restored. Never throws for one failed item: the report lists what stayed.
	/// The journal is empty afterwards.
	/// </summary>
	public JournalReport Undo()
	{
		JournalReport r = new JournalReport();
		for (int i = _order.Count - 1; i >= 0; i--)
		{
			Guid id = _order[i];
			Entry e = _objects[id];
			try
			{
				if (e.CreatedByPlan)
				{
					if (_target.IsPresent(id))
					{
						if (_target.Delete(id)) r.Removed++;
						else r.Problems.Add("could not delete " + id.ToString("D", CultureInfo.InvariantCulture));
					}
					continue;
				}
				if (!_target.IsPresent(id))
				{
					if (_target.Undelete(id, e.UndeleteToken)) r.Undeleted++;
					else
					{
						r.Problems.Add("could not bring back " + id.ToString("D", CultureInfo.InvariantCulture));
						continue;
					}
				}
				if (e.Geometry != null)
				{
					if (_target.RestoreGeometry(id, e.Geometry)) r.GeometryRestored++;
					else r.Problems.Add("could not restore the geometry of " + id.ToString("D", CultureInfo.InvariantCulture));
				}
				if (e.Attributes != null)
				{
					if (_target.RestoreAttributes(id, e.Attributes)) r.AttributesRestored++;
					else r.Problems.Add("could not restore the attributes of " + id.ToString("D", CultureInfo.InvariantCulture));
				}
			}
			catch (Exception ex) when (!(ex is OutOfMemoryException))
			{
				r.Problems.Add(id.ToString("D", CultureInfo.InvariantCulture) + ": " + ex.Message);
			}
		}
		for (int i = _tables.Count - 1; i >= 0; i--)
		{
			TableEntry t = _tables[i];
			try
			{
				if (t.Added)
				{
					if (_target.RemoveTableItem(t.Table, t.Id)) r.TableItemsRemoved++;
					else r.Problems.Add("could not remove the " + t.Table.ToString().ToLowerInvariant() + " " + t.Id.ToString("D", CultureInfo.InvariantCulture));
				}
				else if (t.Saved != null)
				{
					if (_target.RestoreTableItem(t.Table, t.Id, t.Saved)) r.TableItemsRestored++;
					else r.Problems.Add("could not restore the " + t.Table.ToString().ToLowerInvariant() + " " + t.Id.ToString("D", CultureInfo.InvariantCulture));
				}
			}
			catch (Exception ex) when (!(ex is OutOfMemoryException))
			{
				r.Problems.Add(t.Id.ToString("D", CultureInfo.InvariantCulture) + ": " + ex.Message);
			}
		}
		for (int i = _sides.Count - 1; i >= 0; i--)
		{
			SideState side = _sides[i];
			try
			{
				if (!side.Restore())
				{
					r.Problems.Add("could not restore " + side.Name);
				}
			}
			catch (Exception ex) when (!(ex is OutOfMemoryException))
			{
				r.Problems.Add(side.Name + ": " + ex.Message);
			}
		}
		Dispose();
		return r;
	}

	/// <summary>Frees the captured states.</summary>
	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		foreach (Entry e in _objects.Values)
		{
			if (e.Geometry != null) _target.Release(e.Geometry);
			if (e.Attributes != null && !ReferenceEquals(e.Attributes, e.Geometry)) _target.Release(e.Attributes);
		}
		foreach (TableEntry t in _tables)
		{
			if (t.Saved != null) _target.Release(t.Saved);
		}
		foreach (SideState side in _sides)
		{
			side.Release?.Invoke();
		}
		_sides.Clear();
		_objects.Clear();
		_order.Clear();
		_tables.Clear();
	}
}
