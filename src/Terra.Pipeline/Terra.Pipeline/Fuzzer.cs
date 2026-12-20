using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Terra.Core;

namespace Terra.Pipeline;

public static class Fuzzer
{
	public sealed class Rng
	{
		private ulong _s;

		public Rng(ulong seed)
		{
			_s = seed;
		}

		public ulong Next()
		{
			ulong num = (_s += 11400714819323198485uL);
			long num2 = (long)(num ^ (num >> 30)) * -4658895280553007687L;
			long num3 = (num2 ^ (num2 >>> 27)) * -7723592293110705685L;
			return (ulong)num3 ^ ((ulong)num3 >> 31);
		}

		public int Int(int n)
		{
			if (n > 1)
			{
				return (int)(Next() % (ulong)n);
			}
			return 0;
		}

		public byte Byte()
		{
			return (byte)Next();
		}
	}

	private sealed record Result(Exception? Error, long Allocated, double Seconds, bool Hung);

	private sealed class Worker
	{
		private readonly Thread _t;

		private readonly SemaphoreSlim _go = new SemaphoreSlim(0);

		private readonly SemaphoreSlim _done = new SemaphoreSlim(0);

		private Action? _job;

		private volatile bool _stop;

		private Result? _res;

		public Worker()
		{
			_t = new Thread(Loop, 67108864)
			{
				IsBackground = true,
				Name = "fuzz-worker"
			};
			_t.Start();
		}

		private void Loop()
		{
			while (true)
			{
				_go.Wait();
				if (_stop)
				{
					break;
				}
				long allocatedBytesForCurrentThread = GC.GetAllocatedBytesForCurrentThread();
				Stopwatch stopwatch = Stopwatch.StartNew();
				Exception error = null;
				try
				{
					_job();
				}
				catch (Exception ex)
				{
					error = ex;
				}
				_res = new Result(error, GC.GetAllocatedBytesForCurrentThread() - allocatedBytesForCurrentThread, stopwatch.Elapsed.TotalSeconds, Hung: false);
				_done.Release();
			}
		}

		public Result Run(Action job, TimeSpan timeout)
		{
			_job = job;
			_res = null;
			_go.Release();
			if (!_done.Wait(timeout))
			{
				_stop = true;
				return new Result(null, 0L, timeout.TotalSeconds, Hung: true);
			}
			return _res;
		}

		public void Stop()
		{
			_stop = true;
			_go.Release();
		}
	}

	private static readonly uint[] Specials = new uint[18]
	{
		0u, 1u, 2u, 3u, 127u, 128u, 255u, 256u, 32767u, 32768u,
		65535u, 65536u, 2147483647u, 2147483648u, 4294967295u, 16777215u, 1073741824u, 1000000u
	};

	public static byte[] Mutate(byte[] seed, Rng r, int headerBias = 512)
	{
		Rng r2 = r;
		byte[] b = (byte[])seed.Clone();
		int num = r2.Int(4) + 1;
		for (int i = 0; i < num; i++)
		{
			if (b.Length == 0)
			{
				break;
			}
			switch (r2.Int(11))
			{
			case 0:
			{
				int num4 = where();
				b[num4] ^= (byte)(1 << r2.Int(8));
				break;
			}
			case 1:
			{
				int num14 = where();
				b[num14] = r2.Byte();
				break;
			}
			case 2:
			{
				int num15 = where();
				int num16 = Math.Min(b.Length - num15, 1 + r2.Int(16));
				byte b4 = (byte)((r2.Int(2) != 0) ? byte.MaxValue : 0);
				for (int num17 = 0; num17 < num16; num17++)
				{
					b[num15 + num17] = b4;
				}
				break;
			}
			case 3:
			{
				int num8 = where();
				int val = 1 << r2.Int(4);
				val = Math.Min(val, 4);
				uint num9 = Specials[r2.Int(Specials.Length)];
				for (int m = 0; m < val && num8 + m < b.Length; m++)
				{
					b[num8 + m] = (byte)(num9 >> 8 * m);
				}
				break;
			}
			case 4:
			{
				int num2 = where();
				uint num3 = Specials[r2.Int(Specials.Length)];
				for (int k = 0; k < 4 && num2 + k < b.Length; k++)
				{
					b[num2 + k] = (byte)(num3 >> 24 - 8 * k);
				}
				break;
			}
			case 5:
			{
				int num18 = where();
				int num19 = Math.Min(b.Length - num18, 1 + r2.Int(64));
				b = Compat.SliceTo(b, num18).Concat(Compat.SliceFrom(b, num18 + num19)).ToArray();
				break;
			}
			case 6:
			{
				int num13 = where();
				byte[] array2 = new byte[1 + r2.Int(32)];
				for (int n = 0; n < array2.Length; n++)
				{
					array2[n] = r2.Byte();
				}
				b = Compat.SliceTo(b, num13).Concat(array2).Concat(Compat.SliceFrom(b, num13))
					.ToArray();
				break;
			}
			case 7:
			{
				int num10 = where();
				int num11 = Math.Min(b.Length - num10, 1 + r2.Int(128));
				int num12 = r2.Int(b.Length);
				b = Compat.SliceTo(b, num12).Concat(Compat.Slice(b, num10, num10 + num11)).Concat(Compat.SliceFrom(b, num12))
					.ToArray();
				break;
			}
			case 8:
			{
				int num5 = r2.Int(b.Length);
				int num6 = r2.Int(b.Length);
				int num7 = Math.Min(Math.Min(b.Length - num5, b.Length - num6), 1 + r2.Int(64));
				for (int l = 0; l < num7; l++)
				{
					ref byte reference = ref b[num5 + l];
					ref byte reference2 = ref b[num6 + l];
					byte b2 = b[num6 + l];
					byte b3 = b[num5 + l];
					reference = b2;
					reference2 = b3;
				}
				break;
			}
			case 9:
				b = Compat.SliceTo(b, r2.Int(b.Length));
				break;
			default:
			{
				byte[] array = new byte[1 + r2.Int(200)];
				for (int j = 0; j < array.Length; j++)
				{
					array[j] = r2.Byte();
				}
				b = b.Concat(array).ToArray();
				break;
			}
			}
		}
		return b;
		int where()
		{
			if (r2.Int(2) != 0)
			{
				return r2.Int(b.Length);
			}
			return r2.Int(Math.Min(b.Length, headerBias));
		}
	}

	public static FuzzReport Run(string reader, IReadOnlyList<(string name, byte[] bytes)> seeds, string extension, Action<string> read, int iterations, ulong seed = 20260101uL, TimeSpan? timeout = null, long fixedLimit = 100663296L, long perInputByte = 4096L, string? saveFailuresTo = null)
	{
		Action<string> read2 = read;
		if (seeds.Count == 0)
		{
			throw new ArgumentException("no seed files for " + reader);
		}
		TimeSpan valueOrDefault = timeout.GetValueOrDefault();
		if (!timeout.HasValue)
		{
			valueOrDefault = TimeSpan.FromSeconds(20.0);
			timeout = valueOrDefault;
		}
		string fullName = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "fuzz-" + reader + "-" + Guid.NewGuid().ToString("N"))).FullName;
		string path = Path.Combine(fullName, "f" + extension);
		Rng r = new Rng(seed ^ (ulong)StringHash(reader));
		List<FuzzFailure> list = new List<FuzzFailure>();
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		long num5 = 0L;
		double num6 = 0.0;
		Stopwatch stopwatch = Stopwatch.StartNew();
		Worker worker = new Worker();
		try
		{
			int num7 = 0;
			while (num7 < iterations && num3 < 3)
			{
				(string name, byte[] bytes) tuple = seeds[num7 % seeds.Count];
				string item = tuple.name;
				byte[] item2 = tuple.bytes;
				byte[] array = ((num7 < seeds.Count) ? item2 : Mutate(item2, r));
				File.WriteAllBytes(path, array);
				Result result = worker.Run(delegate
				{
					read2(path);
				}, timeout.Value);
				if (result.Hung)
				{
					num3++;
					worker = new Worker();
					list.Add(Fail(reader, num7, "HANG", System.FormattableString.Invariant($"no result within {timeout.Value.TotalSeconds:F0} s (seed {item}, {array.Length} bytes)"), array, saveFailuresTo, extension));
				}
				else
				{
					num5 = Math.Max(num5, result.Allocated);
					num6 = Math.Max(num6, result.Seconds);
					long num8 = fixedLimit + perInputByte * array.Length;
					if (result.Error == null)
					{
						num++;
						if (num7 >= seeds.Count)
						{
						}
					}
					else if (result.Error is TerraException)
					{
						num2++;
					}
					else
					{
						list.Add(Fail(reader, num7, (result.Error is OutOfMemoryException) ? "OUT OF MEMORY" : ("UNCAUGHT " + result.Error.GetType().Name), $"{result.Error.Message} (seed {item}, {array.Length} bytes) at {FirstFrame(result.Error)}", array, saveFailuresTo, extension));
					}
					if (result.Allocated > num8)
					{
						list.Add(Fail(reader, num7, "UNBOUNDED ALLOCATION", System.FormattableString.Invariant($"{(double)result.Allocated / 1048576.0:F0} MB allocated for a {array.Length}-byte file (limit {(double)num8 / 1048576.0:F0} MB; seed {item})"), array, saveFailuresTo, extension));
					}
					if (num7 < seeds.Count && result.Error != null)
					{
						list.Add(Fail(reader, num7, "VALID SEED REFUSED", item + ": " + result.Error.Message, array, saveFailuresTo, extension));
					}
				}
				num7++;
				num4++;
			}
		}
		finally
		{
			worker.Stop();
			try
			{
				Directory.Delete(fullName, recursive: true);
			}
			catch
			{
			}
		}
		return new FuzzReport(reader, num4, num, num2, list, num5, num6, stopwatch.Elapsed.TotalSeconds);
	}

	private static string FirstFrame(Exception e)
	{
		StackFrame stackFrame = new StackTrace(e, fNeedFileInfo: true).GetFrames()?.FirstOrDefault(delegate(StackFrame f)
		{
			MethodBase? method = f.GetMethod();
			return (object)method != null && method.DeclaringType?.Namespace?.StartsWith("Terra") == true;
		});
		if (stackFrame == null)
		{
			return e.StackTrace?.Split('\n').FirstOrDefault()?.Trim() ?? "";
		}
		return $"{stackFrame.GetMethod().DeclaringType.Name}.{stackFrame.GetMethod().Name}:{stackFrame.GetFileLineNumber()}";
	}

	private static long StringHash(string s)
	{
		long num = 1469598103934665603L;
		foreach (char c in s)
		{
			num = (num ^ c) * 1099511628211L;
		}
		return num;
	}

	private static FuzzFailure Fail(string reader, int i, string kind, string detail, byte[] data, string? dir, string ext)
	{
		string text = "";
		if (dir != null)
		{
			Directory.CreateDirectory(dir);
			text = Path.Combine(dir, $"{reader}-{i}{ext}");
			File.WriteAllBytes(text, data);
		}
		return new FuzzFailure(reader, i, kind, detail, text);
	}
}
