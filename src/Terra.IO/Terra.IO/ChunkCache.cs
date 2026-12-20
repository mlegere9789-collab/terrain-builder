using System;
using System.Collections.Generic;
using System.Threading;

namespace Terra.IO;

public sealed class ChunkCache
{
	private sealed class Entry
	{
		public long Owner;

		public int Index;

		public byte[] Data = Array.Empty<byte>();

		public int RowsReady;
	}

	public const long DefaultMaxBytes = 67108864L;

	public const int DefaultMaxEntries = 256;

	private readonly object _gate = new object();

	private readonly Dictionary<(long, int), LinkedListNode<Entry>> _map = new Dictionary<(long, int), LinkedListNode<Entry>>();

	private readonly LinkedList<Entry> _lru = new LinkedList<Entry>();

	private long _bytes;

	private long _hits;

	private long _misses;

	private long _evictions;

	private long _rejected;

	private static long _nextOwner;

	public const int WholeChunkLimitBytes = 1048576;

	public static ChunkCache Shared { get; } = new ChunkCache(67108864L, 256);


	public static ChunkCache Disabled { get; } = new ChunkCache(0L, 0);


	public long MaxBytes { get; }

	public int MaxEntries { get; }

	public long Hits => Interlocked.Read(ref _hits);

	public long Misses => Interlocked.Read(ref _misses);

	public long Evictions => Interlocked.Read(ref _evictions);

	public long Rejected => Interlocked.Read(ref _rejected);

	public int Count
	{
		get
		{
			lock (_gate)
			{
				return _map.Count;
			}
		}
	}

	public long Bytes
	{
		get
		{
			lock (_gate)
			{
				return _bytes;
			}
		}
	}

	public ChunkCache(long maxBytes, int maxEntries)
	{
		MaxBytes = Math.Max(0L, maxBytes);
		MaxEntries = Math.Max(0, maxEntries);
	}

	internal bool ShouldDecodeWhole(long decodedBytes)
	{
		if (decodedBytes <= 1048576 && decodedBytes <= MaxBytes)
		{
			return MaxEntries > 0;
		}
		return false;
	}

	internal static long NewOwner()
	{
		return Interlocked.Increment(ref _nextOwner);
	}

	internal bool TryGet(long owner, int index, int rowsNeeded, out byte[] data)
	{
		lock (_gate)
		{
			if (_map.TryGetValue((owner, index), out LinkedListNode<Entry> value) && value.Value.RowsReady >= rowsNeeded)
			{
				_lru.Remove(value);
				_lru.AddFirst(value);
				data = value.Value.Data;
				_hits++;
				return true;
			}
			_misses++;
		}
		data = Array.Empty<byte>();
		return false;
	}

	internal void Put(long owner, int index, byte[] data, int rowsReady)
	{
		lock (_gate)
		{
			(long, int) key = (owner, index);
			if (_map.TryGetValue(key, out LinkedListNode<Entry> value))
			{
				if (value.Value.RowsReady >= rowsReady)
				{
					_lru.Remove(value);
					_lru.AddFirst(value);
					return;
				}
				_bytes -= value.Value.Data.LongLength;
				_lru.Remove(value);
				_map.Remove(key);
			}
			if (data.LongLength > MaxBytes || MaxEntries <= 0)
			{
				_rejected++;
				return;
			}
			LinkedListNode<Entry> value2 = _lru.AddFirst(new Entry
			{
				Owner = owner,
				Index = index,
				Data = data,
				RowsReady = rowsReady
			});
			_map[key] = value2;
			_bytes += data.LongLength;
			while ((_bytes > MaxBytes || _map.Count > MaxEntries) && _lru.Last != null)
			{
				LinkedListNode<Entry> last = _lru.Last;
				_lru.RemoveLast();
				_map.Remove((last.Value.Owner, last.Value.Index));
				_bytes -= last.Value.Data.LongLength;
				_evictions++;
			}
		}
	}

	internal void RemoveOwner(long owner)
	{
		lock (_gate)
		{
			LinkedListNode<Entry> linkedListNode = _lru.First;
			while (linkedListNode != null)
			{
				LinkedListNode<Entry>? next = linkedListNode.Next;
				if (linkedListNode.Value.Owner == owner)
				{
					_bytes -= linkedListNode.Value.Data.LongLength;
					_map.Remove((owner, linkedListNode.Value.Index));
					_lru.Remove(linkedListNode);
				}
				linkedListNode = next;
			}
		}
	}

	public void Clear()
	{
		lock (_gate)
		{
			_map.Clear();
			_lru.Clear();
			_bytes = 0L;
		}
	}
}
