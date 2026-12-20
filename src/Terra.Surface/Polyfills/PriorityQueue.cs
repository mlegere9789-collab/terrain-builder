#if NETFRAMEWORK
using System;
using System.Collections.Generic;

namespace Terra.Surface;

internal sealed class PriorityQueue<TElement, TPriority>
{
	private (TElement Element, TPriority Priority)[] _nodes;

	private readonly IComparer<TPriority>? _comparer;

	private int _size;

	private const int Arity = 4;

	private const int Log2Arity = 2;

	public int Count => _size;

	public IComparer<TPriority> Comparer => _comparer ?? Comparer<TPriority>.Default;

	public PriorityQueue()
	{
		_nodes = Array.Empty<(TElement, TPriority)>();
		_comparer = InitializeComparer(null);
	}

	public PriorityQueue(int initialCapacity)
		: this(initialCapacity, (IComparer<TPriority>?)null)
	{
	}

	public PriorityQueue(IComparer<TPriority>? comparer)
	{
		_nodes = Array.Empty<(TElement, TPriority)>();
		_comparer = InitializeComparer(comparer);
	}

	public PriorityQueue(int initialCapacity, IComparer<TPriority>? comparer)
	{
		if (initialCapacity < 0)
		{
			throw new ArgumentOutOfRangeException("initialCapacity");
		}
		_nodes = new(TElement, TPriority)[initialCapacity];
		_comparer = InitializeComparer(comparer);
	}

	public void Enqueue(TElement element, TPriority priority)
	{
		int size = _size;
		if (_nodes.Length == size)
		{
			Grow(size + 1);
		}
		_size = size + 1;
		if (_comparer == null)
		{
			MoveUpDefaultComparer((Element: element, Priority: priority), size);
		}
		else
		{
			MoveUpCustomComparer((Element: element, Priority: priority), size);
		}
	}

	public TElement Peek()
	{
		if (_size == 0)
		{
			throw new InvalidOperationException("The queue is empty.");
		}
		return _nodes[0].Element;
	}

	public TElement Dequeue()
	{
		if (_size == 0)
		{
			throw new InvalidOperationException("The queue is empty.");
		}
		TElement item = _nodes[0].Element;
		RemoveRootNode();
		return item;
	}

	public bool TryDequeue(out TElement element, out TPriority priority)
	{
		if (_size != 0)
		{
			(element, priority) = _nodes[0];
			RemoveRootNode();
			return true;
		}
		element = default(TElement);
		priority = default(TPriority);
		return false;
	}

	public bool TryPeek(out TElement element, out TPriority priority)
	{
		if (_size != 0)
		{
			(element, priority) = _nodes[0];
			return true;
		}
		element = default(TElement);
		priority = default(TPriority);
		return false;
	}

	public void Clear()
	{
		Array.Clear(_nodes, 0, _size);
		_size = 0;
	}

	private void Grow(int minCapacity)
	{
		int num = 2 * _nodes.Length;
		if ((uint)num > 2147483591u)
		{
			num = 2147483591;
		}
		num = Math.Max(num, _nodes.Length + 4);
		if (num < minCapacity)
		{
			num = minCapacity;
		}
		Array.Resize(ref _nodes, num);
	}

	private void RemoveRootNode()
	{
		int num = --_size;
		if (num > 0)
		{
			(TElement, TPriority) node = _nodes[num];
			if (_comparer == null)
			{
				MoveDownDefaultComparer(node, 0);
			}
			else
			{
				MoveDownCustomComparer(node, 0);
			}
		}
		_nodes[num] = default((TElement, TPriority));
	}

	private static int GetParentIndex(int index)
	{
		return index - 1 >> 2;
	}

	private static int GetFirstChildIndex(int index)
	{
		return (index << 2) + 1;
	}

	private void MoveUpDefaultComparer((TElement Element, TPriority Priority) node, int nodeIndex)
	{
		(TElement, TPriority)[] nodes = _nodes;
		while (nodeIndex > 0)
		{
			int parentIndex = GetParentIndex(nodeIndex);
			(TElement, TPriority) tuple = nodes[parentIndex];
			if (Comparer<TPriority>.Default.Compare(node.Priority, tuple.Item2) >= 0)
			{
				break;
			}
			nodes[nodeIndex] = tuple;
			nodeIndex = parentIndex;
		}
		nodes[nodeIndex] = node;
	}

	private void MoveUpCustomComparer((TElement Element, TPriority Priority) node, int nodeIndex)
	{
		IComparer<TPriority> comparer = _comparer;
		(TElement, TPriority)[] nodes = _nodes;
		while (nodeIndex > 0)
		{
			int parentIndex = GetParentIndex(nodeIndex);
			(TElement, TPriority) tuple = nodes[parentIndex];
			if (comparer.Compare(node.Priority, tuple.Item2) >= 0)
			{
				break;
			}
			nodes[nodeIndex] = tuple;
			nodeIndex = parentIndex;
		}
		nodes[nodeIndex] = node;
	}

	private void MoveDownDefaultComparer((TElement Element, TPriority Priority) node, int nodeIndex)
	{
		(TElement, TPriority)[] nodes = _nodes;
		int size = _size;
		int num;
		while ((num = GetFirstChildIndex(nodeIndex)) < size)
		{
			(TElement, TPriority) tuple = nodes[num];
			int num2 = num;
			int num3 = Math.Min(num + 4, size);
			while (++num < num3)
			{
				(TElement, TPriority) tuple2 = nodes[num];
				if (Comparer<TPriority>.Default.Compare(tuple2.Item2, tuple.Item2) < 0)
				{
					tuple = tuple2;
					num2 = num;
				}
			}
			if (Comparer<TPriority>.Default.Compare(node.Priority, tuple.Item2) <= 0)
			{
				break;
			}
			nodes[nodeIndex] = tuple;
			nodeIndex = num2;
		}
		nodes[nodeIndex] = node;
	}

	private void MoveDownCustomComparer((TElement Element, TPriority Priority) node, int nodeIndex)
	{
		IComparer<TPriority> comparer = _comparer;
		(TElement, TPriority)[] nodes = _nodes;
		int size = _size;
		int num;
		while ((num = GetFirstChildIndex(nodeIndex)) < size)
		{
			(TElement, TPriority) tuple = nodes[num];
			int num2 = num;
			int num3 = Math.Min(num + 4, size);
			while (++num < num3)
			{
				(TElement, TPriority) tuple2 = nodes[num];
				if (comparer.Compare(tuple2.Item2, tuple.Item2) < 0)
				{
					tuple = tuple2;
					num2 = num;
				}
			}
			if (comparer.Compare(node.Priority, tuple.Item2) <= 0)
			{
				break;
			}
			nodes[nodeIndex] = tuple;
			nodeIndex = num2;
		}
		nodes[nodeIndex] = node;
	}

	private static IComparer<TPriority>? InitializeComparer(IComparer<TPriority>? comparer)
	{
		if (typeof(TPriority).IsValueType)
		{
			if (comparer == Comparer<TPriority>.Default)
			{
				return null;
			}
			return comparer;
		}
		return comparer ?? Comparer<TPriority>.Default;
	}
}

#endif
