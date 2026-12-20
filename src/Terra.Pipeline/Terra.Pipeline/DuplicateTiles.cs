using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Audit;
using Terra.Core;

namespace Terra.Pipeline;

public static class DuplicateTiles
{
	public static List<AuditItem> Find(List<TileInfo> infos, List<(IElevationSource, string)> sources, out List<TileInfo> auditInfos)
	{
		List<AuditItem> list = new List<AuditItem>();
		auditInfos = infos;
		List<(TileInfo, int)> list2 = (from x in infos.Select((TileInfo t, int i) => (t: t, i: i))
			where x.t.LoadError == null
			select x).ToList();
		if (list2.Count != sources.Count)
		{
			return list;
		}
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		HashSet<int> drop = new HashSet<int>();
		HashSet<int> hashSet = new HashSet<int>();
		for (int j = 0; j < list2.Count; j++)
		{
			var (tileInfo, num) = list2[j];
			if (tileInfo.Sha256.Length != 0)
			{
				if (!dictionary.TryGetValue(tileInfo.Sha256, out var value))
				{
					dictionary[tileInfo.Sha256] = num;
					continue;
				}
				TileInfo tileInfo2 = infos[value];
				drop.Add(num);
				hashSet.Add(j);
				list.Add(new AuditItem("I-13", "Same file loaded twice: " + tileInfo.Name, "WARN", Bi.T($"{tileInfo2.Path} and {tileInfo.Path} have identical content (SHA-256 {tileInfo.Sha256.Substring(0, Math.Min(12, tileInfo.Sha256.Length))}); the second copy is left out of the mosaic", Terra.Core.FrFormat.Invariant($"{tileInfo2.Path} et {tileInfo.Path} ont un contenu identique (SHA-256 {tileInfo.Sha256.Substring(0, Math.Min(12, tileInfo.Sha256.Length))}) ; la seconde copie est laissée hors de la mosaïque")), DuplicateMessages.W394(tileInfo2.Path, tileInfo.Path, tileInfo.Sha256.Substring(0, Math.Min(12, tileInfo.Sha256.Length)))));
			}
		}
		Dictionary<(int, int, string), List<TileInfo>> dictionary2 = new Dictionary<(int, int, string), List<TileInfo>>();
		for (int l = 0; l < list2.Count; l++)
		{
			var (tileInfo3, item) = list2[l];
			if (!drop.Contains(item) && !(tileInfo3.NameInfo == null))
			{
				(int, int, string) key = (tileInfo3.NameInfo.XKm, tileInfo3.NameInfo.YKm, tileInfo3.NameInfo.Product.ToUpperInvariant());
				if (!dictionary2.TryGetValue(key, out var value2))
				{
					value2 = (dictionary2[key] = new List<TileInfo>());
				}
				value2.Add(tileInfo3);
			}
		}
		foreach (KeyValuePair<(int, int, string), List<TileInfo>> item2 in from k in dictionary2
			orderby k.Key.Item1, k.Key.Item2
			select k into kv
			where kv.Value.Count > 1
			select kv)
		{
			string text = $"{item2.Key.Item1}_{item2.Key.Item2}";
			list.Add(new AuditItem("I-13", "Two files for tile " + text, "WARN", string.Join(Bi.T(" and ", " et "), item2.Value.Select((TileInfo v) => v.Path)) + Bi.T(" have different content", " ont un contenu différent"), DuplicateMessages.W395(text, item2.Value[0].Path, item2.Value[1].Path)));
		}
		if (drop.Count > 0)
		{
			for (int num2 = sources.Count - 1; num2 >= 0; num2--)
			{
				if (hashSet.Contains(num2))
				{
					sources.RemoveAt(num2);
				}
			}
			auditInfos = infos.Where((TileInfo t, int i) => !drop.Contains(i)).ToList();
		}
		return list;
	}
}
