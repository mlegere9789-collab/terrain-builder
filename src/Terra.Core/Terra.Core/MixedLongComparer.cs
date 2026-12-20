using System.Collections.Generic;

namespace Terra.Core;

public sealed class MixedLongComparer : IEqualityComparer<long>
{
	public static readonly MixedLongComparer Instance = new MixedLongComparer();

	public bool Equals(long x, long y)
	{
		return x == y;
	}

	public int GetHashCode(long v)
	{
		long num = v + -7046029254386353131L;
		long num2 = (num ^ (num >>> 30)) * -4658895280553007687L;
		long num3 = (num2 ^ (num2 >>> 27)) * -7723592293110705685L;
		return (int)(num3 ^ (num3 >>> 31));
	}
}
