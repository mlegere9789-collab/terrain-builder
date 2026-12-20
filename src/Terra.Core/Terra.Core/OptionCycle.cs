using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

/// <summary>
/// The next value of an enumeration for a command-line option that cycles through its values on each pick. It walks every member of the enumeration in order, wraps around, and can skip
/// values that make no sense in the current job. A fixed modulus ("% 3") silently drops the members added later and jumps to the wrong one from a member beyond it.
/// </summary>
public static class OptionCycle
{
	/// <summary>The member after <paramref name="current"/> (in declaration order, wrapping) that <paramref name="allowed"/> accepts. When none is allowed the current value is returned.</summary>
	public static T Next<T>(T current, Func<T, bool> allowed = null) where T : struct
	{
		T[] all = Enum.GetValues(typeof(T)).Cast<T>().ToArray();
		int at = Array.IndexOf(all, current);
		for (int step = 1; step <= all.Length; step++)
		{
			T candidate = all[((at < 0 ? -1 : at) + step) % all.Length];
			if (allowed == null || allowed(candidate))
			{
				return candidate;
			}
		}
		return current;
	}

	/// <summary>The whole cycle starting after <paramref name="start"/>, ending when it comes back: for tests.</summary>
	public static List<T> Walk<T>(T start, Func<T, bool> allowed = null) where T : struct
	{
		List<T> seen = new List<T>();
		T cur = start;
		for (int i = 0; i < 64; i++)
		{
			cur = Next(cur, allowed);
			seen.Add(cur);
			if (EqualityComparer<T>.Default.Equals(cur, start))
			{
				break;
			}
		}
		return seen;
	}
}
