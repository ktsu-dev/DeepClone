// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.DeepClone.Test;

using System.Collections.Concurrent;
using System.Diagnostics;

/// <summary>
/// Tests that cloning from a <see cref="ConcurrentDictionary{TKey, TValue}"/> that another thread is writing to never
/// throws and never yields an entry the source did not hold (ktsu-dev/DeepClone#100).
/// </summary>
/// <remarks>
/// A collection expression such as <c>[.. source]</c> reads <c>Count</c>, allocates, then calls <c>CopyTo</c>. A
/// concurrent dictionary can change size between the two: growth makes <c>CopyTo</c> throw, and shrinkage leaves
/// <c>default</c> pairs at the end of the buffer, which were then cloned into the destination as phantom entries.
/// </remarks>
[TestClass]
public class ConcurrentSourceSnapshotTests
{
	private static readonly TimeSpan StressDuration = TimeSpan.FromSeconds(1);

	[TestMethod]
	public void DictionaryDeepCloneFrom_ConcurrentlyWrittenSource_NeverThrowsOrInventsEntries()
	{
		RunAgainstConcurrentWriter(source =>
		{
			Dictionary<int, int> dest = [];
			dest.DeepCloneFrom(source);
			return dest;
		});
	}

	[TestMethod]
	public void CollectionDeepCloneFrom_ConcurrentlyWrittenSource_NeverThrowsOrInventsEntries()
	{
		RunAgainstConcurrentWriter(source =>
		{
			List<KeyValuePair<int, int>> dest = [];
			dest.DeepCloneFrom(source);
			return dest;
		});
	}

	[TestMethod]
	public void EnumerableDeepClone_ConcurrentlyWrittenSource_NeverThrowsOrInventsEntries()
	{
		RunAgainstConcurrentWriter(source => [.. ((IEnumerable<KeyValuePair<int, int>>)source).DeepClone()]);
	}

	[TestMethod]
	public void ConcurrentStackDeepCloneFrom_ConcurrentlyWrittenSource_NeverThrowsOrInventsEntries()
	{
		RunAgainstConcurrentWriter(source =>
		{
			ConcurrentStack<KeyValuePair<int, int>> dest = new();
			dest.DeepCloneFrom(source);
			return [.. dest];
		});
	}

	/// <summary>
	/// Clones a dictionary of keys 1 to 1000 while another thread adds and removes keys from 1 to 2000, and checks that
	/// every clone completes and holds only pairs whose key is in that range and equals its value. Key 0 is never
	/// written, so a <c>default</c> pair in a clone shows a phantom entry.
	/// </summary>
	private static void RunAgainstConcurrentWriter(Func<ConcurrentDictionary<int, int>, IEnumerable<KeyValuePair<int, int>>> clone)
	{
		ConcurrentDictionary<int, int> source = new();
		for (int i = 1; i <= 1000; i++)
		{
			source[i] = i;
		}

		using CancellationTokenSource stop = new();
		Task writer = Task.Run(() =>
		{
			Random random = new(100);
			while (!stop.IsCancellationRequested)
			{
				int key = 1 + random.Next(2000);
				if (!source.TryRemove(key, out _))
				{
					source[key] = key;
				}
			}
		});

		int runs = 0;
		try
		{
			Stopwatch elapsed = Stopwatch.StartNew();
			while (elapsed.Elapsed < StressDuration)
			{
				foreach (KeyValuePair<int, int> pair in clone(source))
				{
					Assert.IsTrue(pair.Key is >= 1 and <= 2000, $"Run {runs} cloned key {pair.Key}, which the source never held.");
					Assert.AreEqual(pair.Key, pair.Value, $"Run {runs} cloned a pair whose value doesn't match its key.");
				}

				runs++;
			}
		}
		finally
		{
			stop.Cancel();
			writer.Wait();
		}

		Assert.IsTrue(runs > 0);
	}
}
