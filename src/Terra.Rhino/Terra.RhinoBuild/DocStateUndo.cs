using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;

namespace Terra.RhinoBuild;

public static class DocStateUndo
{
	public static bool Remember(RhinoDoc doc, string description, params string[] keys)
	{
		try
		{
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (string text in keys)
			{
				dictionary[text] = doc.Strings.GetValue(text);
			}
			doc.AddCustomUndoEvent(description, (EventHandler<CustomUndoEventArgs>)Handler, (object)dictionary);
			return true;
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	private static void Handler(object? sender, CustomUndoEventArgs e)
	{
		if (!(e.Tag is Dictionary<string, string> dictionary))
		{
			return;
		}
		RhinoDoc document = e.Document;
		Dictionary<string, string> dictionary2 = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (KeyValuePair<string, string> item in dictionary)
		{
			dictionary2[item.Key] = document.Strings.GetValue(item.Key);
			if (item.Value == null)
			{
				document.Strings.Delete(item.Key);
			}
			else
			{
				document.Strings.SetString(item.Key, item.Value);
			}
		}
		document.AddCustomUndoEvent(e.ActionDescription, (EventHandler<CustomUndoEventArgs>)Handler, (object)dictionary2);
	}
}
