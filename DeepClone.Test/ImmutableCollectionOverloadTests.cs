// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.DeepClone.Test;

using System.Collections.Immutable;

/// <summary>
/// Tests that <c>.DeepClone()</c> called on an immutable list, array, hash set, sorted set, stack or queue returns
/// the same immutable type, with deep-cloned elements, the source's order and the source's comparer
/// (ktsu-dev/DeepClone#94). Each test assigns the result to the source's type without a cast, so this file stops
/// compiling if a call binds to the <see cref="IEnumerable{T}"/> overload again.
/// </summary>
[TestClass]
public class ImmutableCollectionOverloadTests
{
	private static readonly int[] TopFirstIds = [3, 2, 1];
	private static readonly int[] InsertionOrderIds = [1, 2, 3];
	private static readonly int[] DescendingIds = [3, 2, 1];

	private static SimpleObject Item(int id) => new() { Id = id, Name = $"Item{id}" };

	private static void AssertDeepCloned(IEnumerable<SimpleObject> original, IEnumerable<SimpleObject> clone)
	{
		SimpleObject[] originalItems = [.. original];
		SimpleObject[] cloneItems = [.. clone];
		Assert.HasCount(originalItems.Length, cloneItems);
		for (int i = 0; i < originalItems.Length; i++)
		{
			Assert.AreNotSame(originalItems[i], cloneItems[i]);
			Assert.AreEqual(originalItems[i].Id, cloneItems[i].Id);
			Assert.AreEqual(originalItems[i].Name, cloneItems[i].Name);
		}
	}

	/// <summary>
	/// Tests that an immutable list clones to an immutable list in the same order.
	/// </summary>
	[TestMethod]
	public void ImmutableList_DeepClone_KeepsTypeAndOrderAndClonesItems()
	{
		ImmutableList<SimpleObject> original = [Item(1), Item(2), Item(3)];

		ImmutableList<SimpleObject> clone = original.DeepClone();

		AssertDeepCloned(original, clone);
		Assert.AreSequenceEqual(InsertionOrderIds, clone.Select(x => x.Id));
	}

	/// <summary>
	/// Tests that an immutable array clones to an immutable array in the same order.
	/// </summary>
	[TestMethod]
	public void ImmutableArray_DeepClone_KeepsTypeAndOrderAndClonesItems()
	{
		ImmutableArray<SimpleObject> original = [Item(1), Item(2), Item(3)];

		ImmutableArray<SimpleObject> clone = original.DeepClone();

		AssertDeepCloned(original, clone);
		Assert.AreSequenceEqual(InsertionOrderIds, clone.Select(x => x.Id));
	}

	/// <summary>
	/// Tests that a default (uninitialized) immutable array clones to a default immutable array rather than
	/// throwing when it is enumerated.
	/// </summary>
	[TestMethod]
	public void DefaultImmutableArray_DeepClone_StaysDefault()
	{
		ImmutableArray<SimpleObject> original = default;

		ImmutableArray<SimpleObject> clone = original.DeepClone();

		Assert.IsTrue(clone.IsDefault);
	}

	/// <summary>
	/// Tests that an immutable hash set clones to an immutable hash set with the source's comparer.
	/// </summary>
	[TestMethod]
	public void ImmutableHashSet_DeepClone_KeepsTypeAndComparer()
	{
		ImmutableHashSet<string> original = ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase, "Key");

		ImmutableHashSet<string> clone = original.DeepClone();

		Assert.AreSame(StringComparer.OrdinalIgnoreCase, clone.KeyComparer);
		Assert.IsTrue(clone.Contains("key"));
	}

	/// <summary>
	/// Tests that an immutable hash set's elements are deep cloned.
	/// </summary>
	[TestMethod]
	public void ImmutableHashSet_DeepClone_ClonesItems()
	{
		ImmutableHashSet<SimpleObject> original = [Item(1), Item(2)];

		ImmutableHashSet<SimpleObject> clone = original.DeepClone();

		Assert.HasCount(2, clone);
		foreach (SimpleObject item in clone)
		{
			Assert.IsFalse(original.Any(o => ReferenceEquals(o, item)));
		}

		Assert.AreSequenceEqual(original.Select(x => x.Id).Order(), clone.Select(x => x.Id).Order());
	}

	/// <summary>
	/// Tests that an immutable sorted set clones to an immutable sorted set with the source's comparer and order.
	/// </summary>
	[TestMethod]
	public void ImmutableSortedSet_DeepClone_KeepsTypeComparerAndClonesItems()
	{
		Comparer<SimpleObject> descending = Comparer<SimpleObject>.Create((x, y) => y.Id.CompareTo(x.Id));
		ImmutableSortedSet<SimpleObject> original = ImmutableSortedSet.Create(descending, Item(1), Item(3), Item(2));

		ImmutableSortedSet<SimpleObject> clone = original.DeepClone();

		Assert.AreSame(descending, clone.KeyComparer);
		AssertDeepCloned(original, clone);
		Assert.AreSequenceEqual(DescendingIds, clone.Select(x => x.Id));
	}

	/// <summary>
	/// Tests that an immutable stack clones to an immutable stack that pops in the same order.
	/// </summary>
	[TestMethod]
	public void ImmutableStack_DeepClone_KeepsTypeAndPopOrderAndClonesItems()
	{
		ImmutableStack<SimpleObject> original = ImmutableStack.Create(Item(1), Item(2), Item(3));

		ImmutableStack<SimpleObject> clone = original.DeepClone();

		AssertDeepCloned(original, clone);
		Assert.AreSequenceEqual(TopFirstIds, clone.Select(x => x.Id));
		Assert.AreEqual(3, clone.Peek().Id);
	}

	/// <summary>
	/// Tests that an immutable queue clones to an immutable queue that dequeues in the same order.
	/// </summary>
	[TestMethod]
	public void ImmutableQueue_DeepClone_KeepsTypeAndDequeueOrderAndClonesItems()
	{
		ImmutableQueue<SimpleObject> original = ImmutableQueue.Create(Item(1), Item(2), Item(3));

		ImmutableQueue<SimpleObject> clone = original.DeepClone();

		AssertDeepCloned(original, clone);
		Assert.AreSequenceEqual(InsertionOrderIds, clone.Select(x => x.Id));
		Assert.AreEqual(1, clone.Peek().Id);
	}

	/// <summary>
	/// The README's "Working with Immutable Collections" sample, which did not compile while
	/// <c>References.DeepClone()</c> returned <see cref="IEnumerable{T}"/>.
	/// </summary>
	[TestMethod]
	public void ReadmeImmutablesSample_DeepClone_ClonesReferencesAndAuthors()
	{
		DocumentWithImmutables original = new()
		{
			Title = "Doc",
			Keywords = ["a", "b"],
			References = [new Reference { Citation = "C1", Year = 2001 }],
			Authors = ImmutableDictionary<string, Author>.Empty.Add("x", new Author { Name = "X" }),
		};

		DocumentWithImmutables clone = original.DeepClone();

		Assert.AreNotSame(original.References[0], clone.References[0]);
		Assert.AreEqual("C1", clone.References[0].Citation);
		Assert.AreNotSame(original.Authors["x"], clone.Authors["x"]);
		Assert.AreEqual("X", clone.Authors["x"].Name);
		Assert.AreSequenceEqual(original.Keywords, clone.Keywords);
	}

	private sealed class DocumentWithImmutables : DeepCloneable<DocumentWithImmutables>
	{
		public string? Title { get; set; }
		public ImmutableArray<string> Keywords { get; set; }
		public ImmutableList<Reference> References { get; set; } = [];
		public ImmutableDictionary<string, Author> Authors { get; set; } = [];

		protected override DocumentWithImmutables CreateInstance() => new();

		protected override void DeepClone(DocumentWithImmutables clone)
		{
			ArgumentNullException.ThrowIfNull(clone);

			clone.Title = Title;
			clone.Keywords = Keywords;
			clone.References = References.DeepClone();
			clone.Authors = Authors.DeepClone();
		}
	}

	private sealed class Reference : DeepCloneable<Reference>
	{
		public string? Citation { get; set; }
		public int Year { get; set; }

		protected override Reference CreateInstance() => new();

		protected override void DeepClone(Reference clone)
		{
			ArgumentNullException.ThrowIfNull(clone);
			clone.Citation = Citation;
			clone.Year = Year;
		}
	}

	private sealed class Author : DeepCloneable<Author>
	{
		public string? Name { get; set; }

		protected override Author CreateInstance() => new();

		protected override void DeepClone(Author clone)
		{
			ArgumentNullException.ThrowIfNull(clone);
			clone.Name = Name;
		}
	}
}
