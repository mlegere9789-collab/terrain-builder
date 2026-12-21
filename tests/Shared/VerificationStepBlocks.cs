using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Terra.Tests.Shared;

/// <summary>
/// The one rule for the numbering of the steps of docs/RHINO_VERIFICATION.md, used by Terra.Tests.Unit and Terra.Tests.Rhino (QC10-02: the two had their own copies and one fell behind).
/// The steps of the core section ("CO") run in blocks, each numbered from its own start without a hole: CO-1 up to CO-79 (the original steps and the fix rounds that continued them), CO-80 up to CO-89 (the plan
/// features that had no step), CO-90 up to CO-99 (the any-place checks of fix round S and the checks of fix round T) and so on in blocks of ten. Every other prefix is one block from 1.
/// A fix round takes the next free numbers of its block (and says which in its own document); a new block is a new entry of <see cref="CoBlockStarts"/>, nowhere else.
/// </summary>
internal static class VerificationStepBlocks
{
	/// <summary>The first number of each block of the core steps.</summary>
	public static readonly int[] CoBlockStarts = { 1, 80, 90, 100, 110, 120, 130, 140, 150 };

	/// <summary>The blocks of the numbers of one prefix: for CO the numbers cut at <see cref="CoBlockStarts"/>, for any other prefix one block.</summary>
	public static List<(int Start, List<int> Numbers)> Blocks(string prefix, IEnumerable<int> numbers)
	{
		var result = new List<(int, List<int>)>();
		List<int> all = numbers.OrderBy(n => n).ToList();
		if (prefix != "CO")
		{
			result.Add((1, all));
			return result;
		}
		foreach (int start in CoBlockStarts)
		{
			int next = CoBlockStarts.Where(s => s > start).DefaultIfEmpty(int.MaxValue).Min();
			List<int> mine = all.Where(n => n >= start && n < next).ToList();
			if (mine.Count > 0 || start == 1)
			{
				result.Add((start, mine));
			}
		}
		return result;
	}

	/// <summary>Fails when a block has a hole or a number twice, or when a number lies beyond the last block that is declared.</summary>
	public static void AssertNoHoles(string prefix, IEnumerable<int> numbers)
	{
		List<int> all = numbers.OrderBy(n => n).ToList();
		if (prefix == "CO" && all.Count > 0)
		{
			Assert.True(all.Max() < CoBlockStarts.Max() + 10, "CO-" + all.Max() + " is beyond the last block of VerificationStepBlocks.CoBlockStarts");
		}
		foreach ((int start, List<int> mine) in Blocks(prefix, all))
		{
			Assert.True(mine.SequenceEqual(Enumerable.Range(start, mine.Count)), prefix + " block from " + start + " has a hole or a repeated number: " + string.Join(",", mine));
		}
	}
}
