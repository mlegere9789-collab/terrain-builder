using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.Pipeline;

/// <summary>
/// The folder rule of <c>terra serve --allowed-root</c>: every path the request can make the server read or write (the job path, the output folder and every path
/// inside the job: sources, photos, design files, boundary files, caches) must be inside the allowed folder, after symbolic links are followed.
/// </summary>
public static class ServerPaths
{
	private static readonly Regex PathLike = new Regex("(Path|Paths|File|Files|Folder|Dir|Directory|Cache|CacheDir|DesignFile)$", RegexOptions.CultureInvariant);

	/// <summary>True when <paramref name="full"/> lies inside <paramref name="root"/> (both resolved to real paths; the root itself counts as inside).</summary>
	public static bool IsInside(string root, string full)
	{
		string r = Real(Path.GetFullPath(root));
		string f = Real(Path.GetFullPath(full));
#if TERRA_NETFX
		// .NET Framework cannot follow a link to its target without calling Windows; a link anywhere between the root and the path is refused instead (it may lead out of the folder)
		if (LinkBetween(r, Path.GetFullPath(full)))
		{
			return false;
		}
#endif
		string rel = Compat.GetRelativePath(r, f);
		if (Path.IsPathRooted(rel) || rel == ".." || rel.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || rel.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
		{
			return false;
		}
		return true;
	}

#if TERRA_NETFX
	private static bool LinkBetween(string root, string full)
	{
		string current = full;
		while (current.Length > 0 && !File.Exists(current) && !Directory.Exists(current))
		{
			string up = Path.GetDirectoryName(current);
			if (up == null || up == current)
			{
				return false;
			}
			current = up;
		}
		while (current != null && current.Length > root.Length && current.StartsWith(root, StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
				{
					return true;
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return true;
			}
			current = Path.GetDirectoryName(current);
		}
		return false;
	}
#endif

	/// <summary>Follows symbolic links of the nearest existing ancestor (a path that does not exist yet is judged by where its existing parent really is).</summary>
	public static string Real(string full)
	{
		string existing = full;
		string tail = "";
		while (existing.Length > 0 && !File.Exists(existing) && !Directory.Exists(existing))
		{
			string parent = Path.GetDirectoryName(existing);
			if (parent == null || parent == existing)
			{
				return full;
			}
			tail = Path.Combine(Path.GetFileName(existing), tail);
			existing = parent;
		}
#if !TERRA_NETFX
		try
		{
			FileSystemInfo info = Directory.Exists(existing) ? new DirectoryInfo(existing) : (FileSystemInfo)new FileInfo(existing);
			FileSystemInfo target = info.ResolveLinkTarget(true);
			if (target != null)
			{
				existing = target.FullName;
			}
			else
			{
				// a link higher up in the path
				string dir = Path.GetDirectoryName(existing);
				if (dir != null)
				{
					existing = Path.Combine(Real(dir), Path.GetFileName(existing));
				}
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
		}
#endif
		return tail.Length == 0 ? existing : Path.Combine(existing, tail);
	}

	/// <summary>Every non-empty text in the job that names a file or folder (sources, photos, design files, boundary files, caches ...).</summary>
	public static List<string> PathsIn(Job job)
	{
		List<string> list = new List<string>();
		Walk(job, list, 0, new HashSet<object>(new RefEq()));
		return list;
	}

	private sealed class RefEq : IEqualityComparer<object>
	{
		public new bool Equals(object a, object b)
		{
			return ReferenceEquals(a, b);
		}

		public int GetHashCode(object o)
		{
			return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
		}
	}

	private static void Walk(object o, List<string> list, int depth, HashSet<object> seen)
	{
		if (o == null || depth > 8 || o is string || o.GetType().IsPrimitive || o.GetType().IsEnum || !seen.Add(o))
		{
			return;
		}
		if (o is IDictionary dict)
		{
			foreach (object v in dict.Values)
			{
				Walk(v, list, depth + 1, seen);
			}
			return;
		}
		if (o is IEnumerable en)
		{
			foreach (object v in en)
			{
				if (v is string s && s.Length > 0)
				{
					// a list of texts under a path-like property is handled by the caller property below
					continue;
				}
				Walk(v, list, depth + 1, seen);
			}
			return;
		}
		if (!o.GetType().Namespace?.StartsWith("Terra", StringComparison.Ordinal) ?? true)
		{
			return;
		}
		foreach (PropertyInfo p in o.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
		{
			if (p.GetIndexParameters().Length != 0 || !p.CanRead)
			{
				continue;
			}
			object v;
			try
			{
				v = p.GetValue(o);
			}
			catch (TargetInvocationException)
			{
				continue;
			}
			JobPathAttribute marked = (JobPathAttribute)Attribute.GetCustomAttribute(p, typeof(JobPathAttribute));
			bool pathLike = marked != null || PathLike.IsMatch(p.Name);
			if (v is string s)
			{
				if (s.Length > 0 && pathLike && s.IndexOf("://", StringComparison.Ordinal) < 0 && !(marked != null && marked.NameOrPath && IsRegistryName(s)))
				{
					list.Add(s);
				}
			}
			else if (v is IDictionary texts && pathLike && v is IEnumerable<KeyValuePair<string, string>>)
			{
				foreach (object x in texts.Values)
				{
					if (x is string xs && xs.Length > 0)
					{
						list.Add(xs);
					}
				}
			}
			else if (v is IEnumerable<string> strings && pathLike)
			{
				foreach (string x in strings)
				{
					if (!string.IsNullOrEmpty(x) && x.IndexOf("://", StringComparison.Ordinal) < 0)
					{
						list.Add(x);
					}
				}
			}
			else
			{
				Walk(v, list, depth + 1, seen);
			}
		}
	}

	/// <summary>A bare name (no folder part, no such file in the current folder) that a property may hold instead of a path, such as the name of a bundled height grid.</summary>
	private static bool IsRegistryName(string s)
	{
		if (s.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || s.IndexOf("..", StringComparison.Ordinal) >= 0)
		{
			return false;
		}
		try
		{
			return !File.Exists(Path.GetFullPath(s)) && !Directory.Exists(Path.GetFullPath(s));
		}
		catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
		{
			return false;
		}
	}

	/// <summary>The first path of the job that is outside the root, or null.</summary>
	public static string FirstOutside(string root, Job job)
	{
		foreach (string p in PathsIn(job))
		{
			string full;
			try
			{
				full = Path.GetFullPath(p);
			}
			catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
			{
				return p;
			}
			if (!IsInside(root, full))
			{
				return p;
			}
		}
		return null;
	}
}
