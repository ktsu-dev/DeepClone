// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.DeepClone.Test;

using System.Collections.Concurrent;

/// <summary>
/// Tests that one clone operation clones each object once, so cycles end and shared references stay
/// shared, and that separate clone operations share nothing (ktsu-dev/DeepClone#89).
/// </summary>
[TestClass]
public sealed class CloneContextTests
{
	/// <summary>
	/// A node that clones its links naively, with no cycle handling of its own.
	/// </summary>
	private sealed class LinkedNode : DeepCloneable<LinkedNode>
	{
		public string? Name { get; set; }

		public LinkedNode? Next { get; set; }

		public LinkedNode? Parent { get; set; }

		public List<LinkedNode> Children { get; } = [];

		protected override LinkedNode CreateInstance() => new();

		protected override void DeepClone(LinkedNode clone)
		{
			base.DeepClone(clone);
			clone.Name = Name;
			clone.Next = Next?.DeepClone();
			clone.Parent = Parent?.DeepClone();
			clone.Children.DeepCloneFrom(Children);
		}
	}

	/// <summary>
	/// An object holding two references that may point at the same object.
	/// </summary>
	private sealed class Pair : DeepCloneable<Pair>
	{
		public LinkedNode? First { get; set; }

		public LinkedNode? Second { get; set; }

		protected override Pair CreateInstance() => new();

		protected override void DeepClone(Pair clone)
		{
			base.DeepClone(clone);
			clone.First = First?.DeepClone();
			clone.Second = Second?.DeepClone();
		}
	}

	/// <summary>
	/// An object holding two collection references that may point at the same collection (ktsu-dev/DeepClone#149).
	/// </summary>
	private sealed class CollectionPair : DeepCloneable<CollectionPair>
	{
		public List<LinkedNode> List1 { get; set; } = [];

		public List<LinkedNode> List2 { get; set; } = [];

		public Dictionary<string, LinkedNode> Map1 { get; set; } = [];

		public Dictionary<string, LinkedNode> Map2 { get; set; } = [];

		public HashSet<LinkedNode> Set1 { get; set; } = [];

		public HashSet<LinkedNode> Set2 { get; set; } = [];

		public LinkedNode[] Array1 { get; set; } = [];

		public LinkedNode[] Array2 { get; set; } = [];

		public IEnumerable<LinkedNode> Sequence { get; set; } = [];

		protected override CollectionPair CreateInstance() => new();

		protected override void DeepClone(CollectionPair clone)
		{
			base.DeepClone(clone);
			clone.List1 = List1.DeepClone();
			clone.List2 = List2.DeepClone();
			clone.Map1 = Map1.DeepClone();
			clone.Map2 = Map2.DeepClone();
			clone.Set1 = Set1.DeepClone();
			clone.Set2 = Set2.DeepClone();
			clone.Array1 = Array1.DeepClone();
			clone.Array2 = Array2.DeepClone();
			clone.Sequence = Sequence.DeepClone();
		}
	}

	/// <summary>
	/// A type whose instances are all equal, so only reference identity tells them apart.
	/// </summary>
	private sealed class AlwaysEqual : DeepCloneable<AlwaysEqual>
	{
		public int Value { get; set; }

		public override bool Equals(object? obj) => obj is AlwaysEqual;

		public override int GetHashCode() => 0;

		protected override AlwaysEqual CreateInstance() => new();

		protected override void DeepClone(AlwaysEqual clone)
		{
			base.DeepClone(clone);
			clone.Value = Value;
		}
	}

	/// <summary>
	/// A node whose clone throws once <see cref="Fail"/> is set.
	/// </summary>
	private sealed class ThrowingNode : DeepCloneable<ThrowingNode>
	{
		public bool Fail { get; set; }

		public ThrowingNode? Child { get; set; }

		protected override ThrowingNode CreateInstance() => new();

		protected override void DeepClone(ThrowingNode clone)
		{
			base.DeepClone(clone);
			clone.Child = Child?.DeepClone();
			if (Fail)
			{
				throw new InvalidOperationException("clone failed");
			}
		}
	}

	[TestMethod]
	public void TwoNodeCycle_DeepClone_EndsAtTheCloneBeingBuilt()
	{
		LinkedNode a = new() { Name = "a" };
		LinkedNode b = new() { Name = "b" };
		a.Next = b;
		b.Next = a;

		LinkedNode clone = a.DeepClone();

		Assert.AreNotSame(a, clone);
		Assert.AreNotSame(b, clone.Next);
		Assert.AreEqual("b", clone.Next!.Name);
		Assert.AreSame(clone, clone.Next.Next);
	}

	[TestMethod]
	public void SelfReference_DeepClone_PointsAtTheClone()
	{
		LinkedNode node = new() { Name = "self" };
		node.Next = node;

		LinkedNode clone = node.DeepClone();

		Assert.AreNotSame(node, clone);
		Assert.AreSame(clone, clone.Next);
	}

	[TestMethod]
	public void ParentChildCycle_DeepClone_ChildPointsAtClonedParent()
	{
		LinkedNode root = new() { Name = "root" };
		LinkedNode child = new() { Name = "child", Parent = root };
		root.Children.Add(child);

		LinkedNode clone = root.DeepClone();

		Assert.HasCount(1, clone.Children);
		Assert.AreNotSame(child, clone.Children[0]);
		Assert.AreSame(clone, clone.Children[0].Parent);
	}

	[TestMethod]
	public void ConsecutiveDeepClones_ShareNoObjects()
	{
		LinkedNode root = new() { Name = "root" };
		LinkedNode child = new() { Name = "child", Parent = root };
		root.Children.Add(child);

		LinkedNode first = root.DeepClone();
		root.Name = "root2";
		child.Name = "child2";
		LinkedNode second = root.DeepClone();

		Assert.AreNotSame(first, second);
		Assert.AreNotSame(first.Children[0], second.Children[0]);
		Assert.AreEqual("root2", second.Name);
		Assert.AreEqual("child2", second.Children[0].Name);
		Assert.AreSame(second, second.Children[0].Parent);
		Assert.AreEqual("child", first.Children[0].Name);
		Assert.AreSame(first, first.Children[0].Parent);
	}

	[TestMethod]
	public void SharedReference_InOneObject_IsClonedOnce()
	{
		LinkedNode shared = new() { Name = "shared" };
		Pair pair = new() { First = shared, Second = shared };

		Pair clone = pair.DeepClone();

		Assert.AreNotSame(shared, clone.First);
		Assert.AreSame(clone.First, clone.Second);
	}

	[TestMethod]
	public void ListHoldingOneObjectTwice_DeepClone_YieldsOneCloneTwice()
	{
		LinkedNode x = new() { Name = "x" };
		List<LinkedNode> list = [x, x];

		List<LinkedNode> clone = list.DeepClone();

		Assert.HasCount(2, clone);
		Assert.AreNotSame(x, clone[0]);
		Assert.AreSame(clone[0], clone[1]);
	}

	[TestMethod]
	public void ArrayHoldingOneObjectTwice_DeepClone_YieldsOneCloneTwice()
	{
		LinkedNode x = new() { Name = "x" };
		LinkedNode[] array = [x, x];

		LinkedNode[] clone = array.DeepClone();

		Assert.HasCount(2, clone);
		Assert.AreNotSame(x, clone[0]);
		Assert.AreSame(clone[0], clone[1]);
	}

	[TestMethod]
	public void ConcurrentQueueHoldingOneObjectTwice_DeepClone_YieldsOneCloneTwice()
	{
		LinkedNode x = new() { Name = "x" };
		ConcurrentQueue<LinkedNode> queue = new([x, x]);

		LinkedNode[] clone = [.. queue.DeepClone()];

		Assert.HasCount(2, clone);
		Assert.AreNotSame(x, clone[0]);
		Assert.AreSame(clone[0], clone[1]);
	}

	[TestMethod]
	public void ConcurrentBagHoldingOneObjectTwice_DeepClone_YieldsOneCloneTwice()
	{
		LinkedNode x = new() { Name = "x" };
		ConcurrentBag<LinkedNode> bag = [x, x];

		LinkedNode[] clone = [.. bag.DeepClone()];

		Assert.HasCount(2, clone);
		Assert.AreNotSame(x, clone[0]);
		Assert.AreSame(clone[0], clone[1]);
	}

	[TestMethod]
	public void EnumerableHoldingOneObjectTwice_DeepClone_YieldsOneCloneTwice()
	{
		LinkedNode x = new() { Name = "x" };
		IEnumerable<LinkedNode> source = [x, x];

		LinkedNode[] clone = [.. source.DeepClone()];

		Assert.AreNotSame(x, clone[0]);
		Assert.AreSame(clone[0], clone[1]);
	}

	[TestMethod]
	public void DeepCloneFrom_HoldingOneObjectTwice_YieldsOneCloneTwice()
	{
		LinkedNode x = new() { Name = "x" };
		List<LinkedNode> dest = [];

		dest.DeepCloneFrom([x, x]);

		Assert.HasCount(2, dest);
		Assert.AreNotSame(x, dest[0]);
		Assert.AreSame(dest[0], dest[1]);
	}

	[TestMethod]
	public void DictionaryHoldingOneValueTwice_DeepClone_YieldsOneCloneTwice()
	{
		LinkedNode x = new() { Name = "x" };
		Dictionary<string, LinkedNode> dictionary = new() { ["a"] = x, ["b"] = x };

		Dictionary<string, LinkedNode> clone = dictionary.DeepClone();

		Assert.AreNotSame(x, clone["a"]);
		Assert.AreSame(clone["a"], clone["b"]);
	}

	[TestMethod]
	public void ConsecutiveCollectionClones_ShareNoObjects()
	{
		LinkedNode x = new() { Name = "x" };
		List<LinkedNode> list = [x];

		List<LinkedNode> first = list.DeepClone();
		List<LinkedNode> second = list.DeepClone();

		Assert.AreNotSame(first[0], second[0]);
	}

	[TestMethod]
	public void EqualButDistinctSources_AreClonedSeparately()
	{
		AlwaysEqual one = new() { Value = 1 };
		AlwaysEqual two = new() { Value = 2 };
		List<AlwaysEqual> list = [one, two];

		List<AlwaysEqual> clone = list.DeepClone();

		Assert.AreNotSame(clone[0], clone[1]);
		Assert.AreEqual(1, clone[0].Value);
		Assert.AreEqual(2, clone[1].Value);
	}

	[TestMethod]
	public void FailedClone_LeavesNothingForTheNextClone()
	{
		ThrowingNode child = new();
		ThrowingNode root = new() { Child = child, Fail = true };

		Assert.ThrowsExactly<InvalidOperationException>(root.DeepClone);

		ThrowingNode firstChildClone = child.DeepClone();
		ThrowingNode secondChildClone = child.DeepClone();

		Assert.AreNotSame(firstChildClone, secondChildClone);
	}

	[TestMethod]
	public void SharedList_InOneObject_IsClonedOnce()
	{
		List<LinkedNode> shared = [new() { Name = "x" }];
		CollectionPair pair = new() { List1 = shared, List2 = shared };

		CollectionPair clone = pair.DeepClone();

		Assert.AreNotSame(shared, clone.List1);
		Assert.AreSame(clone.List1, clone.List2);
		Assert.AreSame(clone.List1[0], clone.List2[0]);
	}

	[TestMethod]
	public void SharedDictionarySetAndArray_InOneObject_AreEachClonedOnce()
	{
		LinkedNode x = new() { Name = "x" };
		Dictionary<string, LinkedNode> map = new() { ["x"] = x };
		HashSet<LinkedNode> set = [x];
		LinkedNode[] array = [x];
		CollectionPair pair = new() { Map1 = map, Map2 = map, Set1 = set, Set2 = set, Array1 = array, Array2 = array };

		CollectionPair clone = pair.DeepClone();

		Assert.AreNotSame(map, clone.Map1);
		Assert.AreSame(clone.Map1, clone.Map2);
		Assert.AreNotSame(set, clone.Set1);
		Assert.AreSame(clone.Set1, clone.Set2);
		Assert.AreNotSame(array, clone.Array1);
		Assert.AreSame(clone.Array1, clone.Array2);
	}

	[TestMethod]
	public void SharedList_ClonedAsAnotherCollectionType_IsClonedAsEach()
	{
		List<LinkedNode> shared = [new() { Name = "x" }];
		CollectionPair pair = new() { List1 = shared, Sequence = shared };

		CollectionPair clone = pair.DeepClone();

		Assert.AreNotSame(shared, clone.List1);
		Assert.AreNotSame(shared, clone.Sequence);
		Assert.AreSame(clone.List1[0], clone.Sequence.Single());
	}

	[TestMethod]
	public void SeparateCollectionClones_ShareNothing()
	{
		List<LinkedNode> list = [new() { Name = "x" }];

		List<LinkedNode> first = list.DeepClone();
		List<LinkedNode> second = list.DeepClone();

		Assert.AreNotSame(first, second);
		Assert.AreNotSame(first[0], second[0]);
	}

	[TestMethod]
	public void LargeClone_DropsTheThreadsMap_SmallCloneKeepsIt()
	{
		bool keptAfterSmall = false;
		bool keptAfterLarge = true;
		bool keptAfterSmallAgain = false;

		Thread thread = new(() =>
		{
			List<LinkedNode> small = [new() { Name = "small" }];
			List<LinkedNode> large = [.. Enumerable.Range(0, CloneContext.MaxRetainedEntries + 1).Select(i => new LinkedNode { Name = $"n{i}" })];

			_ = small.DeepClone();
			keptAfterSmall = CloneContext.HasRetainedMap;

			_ = large.DeepClone();
			keptAfterLarge = CloneContext.HasRetainedMap;

			_ = small.DeepClone();
			keptAfterSmallAgain = CloneContext.HasRetainedMap;
		});
		thread.Start();
		thread.Join();

		Assert.IsTrue(keptAfterSmall, "A small clone should keep the map for reuse.");
		Assert.IsFalse(keptAfterLarge, "A clone larger than MaxRetainedEntries should release the map (#156).");
		Assert.IsTrue(keptAfterSmallAgain, "The next clone should open a new map.");
	}
}
