#if NETFRAMEWORK
using System;
using System.Globalization;
using System.Numerics;

namespace Terra.Surface;

internal readonly struct Int128 : IEquatable<Int128>, IComparable<Int128>, IComparable
{
	private readonly ulong _lower;

	private readonly ulong _upper;

	public static readonly Int128 Zero = new Int128(0uL, 0uL);

	public static readonly Int128 One = new Int128(0uL, 1uL);

	public static readonly Int128 MinusOne = new Int128(ulong.MaxValue, ulong.MaxValue);

	public static readonly Int128 MaxValue = new Int128(9223372036854775807uL, ulong.MaxValue);

	public static readonly Int128 MinValue = new Int128(9223372036854775808uL, 0uL);

	public ulong Upper => _upper;

	public ulong Lower => _lower;

	public Int128(ulong upper, ulong lower)
	{
		_upper = upper;
		_lower = lower;
	}

	public static implicit operator Int128(int value)
	{
		return new Int128((ulong)((value < 0) ? (-1) : 0), (ulong)value);
	}

	public static implicit operator Int128(long value)
	{
		return new Int128((ulong)((value < 0) ? (-1) : 0), (ulong)value);
	}

	public static implicit operator Int128(uint value)
	{
		return new Int128(0uL, value);
	}

	public static implicit operator Int128(ulong value)
	{
		return new Int128(0uL, value);
	}

	public static explicit operator long(Int128 value)
	{
		return (long)value._lower;
	}

	public static explicit operator ulong(Int128 value)
	{
		return value._lower;
	}

	public static explicit operator int(Int128 value)
	{
		return (int)value._lower;
	}

	public static explicit operator BigInteger(Int128 value)
	{
		BigInteger bigInteger = (new BigInteger(value._upper) << 64) | new BigInteger(value._lower);
		if (!IsNegative(value))
		{
			return bigInteger;
		}
		return bigInteger - (BigInteger.One << 128);
	}

	public static explicit operator Int128(BigInteger value)
	{
		BigInteger bigInteger = value & ((BigInteger.One << 128) - 1);
		return new Int128((ulong)(bigInteger >> 64), (ulong)(bigInteger & ulong.MaxValue));
	}

	public static Int128 operator +(Int128 left, Int128 right)
	{
		ulong num = left._lower + right._lower;
		ulong num2 = (ulong)((num < left._lower) ? 1 : 0);
		return new Int128(left._upper + right._upper + num2, num);
	}

	public static Int128 operator -(Int128 left, Int128 right)
	{
		ulong lower = left._lower - right._lower;
		ulong num = (ulong)((left._lower < right._lower) ? 1 : 0);
		return new Int128(left._upper - right._upper - num, lower);
	}

	public static Int128 operator -(Int128 value)
	{
		return Zero - value;
	}

	public static Int128 operator +(Int128 value)
	{
		return value;
	}

	public static Int128 operator *(Int128 left, Int128 right)
	{
		ulong high;
		ulong lower = MultiplyFull(left._lower, right._lower, out high);
		high += left._lower * right._upper + left._upper * right._lower;
		return new Int128(high, lower);
	}

	private static ulong MultiplyFull(ulong a, ulong b, out ulong high)
	{
		ulong num = a & 0xFFFFFFFFu;
		ulong num2 = a >> 32;
		ulong num3 = b & 0xFFFFFFFFu;
		ulong num4 = b >> 32;
		ulong num5 = num * num3;
		ulong num6 = num * num4;
		ulong num7 = num2 * num3;
		ulong num8 = num2 * num4;
		ulong num9 = (num5 >> 32) + (num6 & 0xFFFFFFFFu) + (num7 & 0xFFFFFFFFu);
		high = num8 + (num6 >> 32) + (num7 >> 32) + (num9 >> 32);
		return (num5 & 0xFFFFFFFFu) | (num9 << 32);
	}

	public static bool IsNegative(Int128 value)
	{
		return (long)value._upper < 0L;
	}

	public static int Sign(Int128 value)
	{
		if (!IsNegative(value))
		{
			return ((value._upper | value._lower) != 0) ? 1 : 0;
		}
		return -1;
	}

	public static bool operator ==(Int128 left, Int128 right)
	{
		if (left._lower == right._lower)
		{
			return left._upper == right._upper;
		}
		return false;
	}

	public static bool operator !=(Int128 left, Int128 right)
	{
		return !(left == right);
	}

	public static bool operator <(Int128 left, Int128 right)
	{
		if ((long)left._upper >= (long)right._upper)
		{
			if (left._upper == right._upper)
			{
				return left._lower < right._lower;
			}
			return false;
		}
		return true;
	}

	public static bool operator >(Int128 left, Int128 right)
	{
		return right < left;
	}

	public static bool operator <=(Int128 left, Int128 right)
	{
		return !(right < left);
	}

	public static bool operator >=(Int128 left, Int128 right)
	{
		return !(left < right);
	}

	public int CompareTo(Int128 other)
	{
		if (!(this < other))
		{
			return (this > other) ? 1 : 0;
		}
		return -1;
	}

	public int CompareTo(object? obj)
	{
		if (obj != null)
		{
			if (!(obj is Int128 other))
			{
				throw new ArgumentException("Object must be of type Int128.");
			}
			return CompareTo(other);
		}
		return 1;
	}

	public bool Equals(Int128 other)
	{
		return this == other;
	}

	public override bool Equals(object? obj)
	{
		if (obj is Int128 @int)
		{
			return this == @int;
		}
		return false;
	}

	public override int GetHashCode()
	{
		return (int)(_lower ^ (_lower >> 32) ^ _upper ^ (_upper >> 32)) * 31;
	}

	public override string ToString()
	{
		return ((BigInteger)this).ToString(CultureInfo.InvariantCulture);
	}
}

#endif
