using System;
using System.Buffers.Binary;
using Terra.Core;

namespace Terra.IO.Laz;

internal struct Wavepacket
{
	public byte Index;

	public ulong Offset;

	public uint PacketSize;

	public float ReturnPoint;

	public float Dx;

	public float Dy;

	public float Dz;

	public const int SizeBytes = 29;

	public static Wavepacket Read(ReadOnlySpan<byte> s)
	{
		Wavepacket result = default(Wavepacket);
		result.Index = s[0];
		ref ReadOnlySpan<byte> reference = ref s;
		result.Offset = BinaryPrimitives.ReadUInt64LittleEndian(reference.Slice(1, reference.Length - 1));
		reference = ref s;
		result.PacketSize = BinaryPrimitives.ReadUInt32LittleEndian(reference.Slice(9, reference.Length - 9));
		reference = ref s;
		result.ReturnPoint = Compat.ReadSingleLittleEndian(reference.Slice(13, reference.Length - 13));
		reference = ref s;
		result.Dx = Compat.ReadSingleLittleEndian(reference.Slice(17, reference.Length - 17));
		reference = ref s;
		result.Dy = Compat.ReadSingleLittleEndian(reference.Slice(21, reference.Length - 21));
		reference = ref s;
		result.Dz = Compat.ReadSingleLittleEndian(reference.Slice(25, reference.Length - 25));
		return result;
	}

	public void Write(Span<byte> s)
	{
		s[0] = Index;
		ref Span<byte> reference = ref s;
		BinaryPrimitives.WriteUInt64LittleEndian(reference.Slice(1, reference.Length - 1), Offset);
		reference = ref s;
		BinaryPrimitives.WriteUInt32LittleEndian(reference.Slice(9, reference.Length - 9), PacketSize);
		reference = ref s;
		Compat.WriteSingleLittleEndian(reference.Slice(13, reference.Length - 13), ReturnPoint);
		reference = ref s;
		Compat.WriteSingleLittleEndian(reference.Slice(17, reference.Length - 17), Dx);
		reference = ref s;
		Compat.WriteSingleLittleEndian(reference.Slice(21, reference.Length - 21), Dy);
		reference = ref s;
		Compat.WriteSingleLittleEndian(reference.Slice(25, reference.Length - 25), Dz);
	}
}
