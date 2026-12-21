// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.DeepClone.Test;

using System.Collections.Concurrent;

/// <summary>
/// Tests that a collection shared by several objects, and reached again through a cycle while its own elements are
/// being cloned, still clones to one collection (ktsu-dev/DeepClone#162).
/// </summary>
[TestClass]
public sealed class CyclicSharedCollectionTests
{
	/// <summary>
	/// A member of a group that holds the group's member collection, cloning whichever collection is set.
	/// </summary>
	private sealed class Member : DeepCloneable<Member>
	{
		public string Name { get; set; } = string.Empty;
		public List<Member>? List { get; set; }
		public Member[]? Array { get; set; }
		public Dictionary<string, Member>? Dictionary { get; set; }
		public SortedDictionary<string, Member>? SortedDictionary { get; set; }
		public SortedList<string, Member>? SortedList { get; set; }
		public OrderedDictionary<string, Member>? OrderedDictionary { get; set; }
		public ConcurrentDictionary<string, Member>? ConcurrentDictionary { get; set; }
		public HashSet<Member>? HashSet { get; set; }
		public SortedSet<Member>? SortedSet { get; set; }
		public Queue<Member>? Queue { get; set; }
		public Stack<Member>? Stack { get; set; }
		public LinkedList<Member>? LinkedList { get; set; }
		public ConcurrentQueue<Member>? ConcurrentQueue { get; set; }
		public ConcurrentStack<Member>? ConcurrentStack { get; set; }
		public ConcurrentBag<Member>? ConcurrentBag { get; set; }

		protected override Member CreateInstance() => new();

		protected override void DeepClone(Member clone)
		{
			base.DeepClone(clone);
			clone.Name = Name;
			clone.List = List?.DeepClone();
			clone.Array = Array?.DeepClone();
			clone.Dictionary = Dictionary?.DeepClone();
			clone.SortedDictionary = SortedDictionary?.DeepClone();
			clone.SortedList = SortedList?.DeepClone();
			clone.OrderedDictionary = OrderedDictionary?.DeepClone();
			clone.ConcurrentDictionary = ConcurrentDictionary?.DeepClone();
			clone.HashSet = HashSet?.DeepClone();
			clone.SortedSet = SortedSet?.DeepClone();
			clone.Queue = Queue?.DeepClone();
			clone.Stack = Stack?.DeepClone();
			clone.LinkedList = LinkedList?.DeepClone();
			clone.ConcurrentQueue = ConcurrentQueue?.DeepClone();
			clone.ConcurrentStack = ConcurrentStack?.DeepClone();
			clone.ConcurrentBag = ConcurrentBag?.DeepClone();
		}
	}

	private sealed class ByName : IComparer<Member>
	{
		public static ByName Instance { get; } = new();

		public int Compare(Member? x, Member? y) => string.CompareOrdinal(x?.Name, y?.Name);
	}

	/// <summary>
	/// Builds two members, a and b, that both hold one collection containing both of them, through the property named
	/// <paramref name="kind"/>. Returns a reader for that property.
	/// </summary>
	private static (Member A, Func<Member, object?> Read) BuildGroup(string kind)
	{
		Member a = new() { Name = "a" };
		Member b = new() { Name = "b" };
		Member[] members = [a, b];

		Func<Member, object?> read;
		switch (kind)
		{
			case nameof(Member.List):
				List<Member> list = [.. members];
				a.List = b.List = list;
				read = m => m.List;
				break;
			case nameof(Member.Array):
				Member[] array = [.. members];
				a.Array = b.Array = array;
				read = m => m.Array;
				break;
			case nameof(Member.Dictionary):
				Dictionary<string, Member> dictionary = members.ToDictionary(m => m.Name);
				a.Dictionary = b.Dictionary = dictionary;
				read = m => m.Dictionary;
				break;
			case nameof(Member.SortedDictionary):
				SortedDictionary<string, Member> sortedDictionary = new(members.ToDictionary(m => m.Name), StringComparer.Ordinal);
				a.SortedDictionary = b.SortedDictionary = sortedDictionary;
				read = m => m.SortedDictionary;
				break;
			case nameof(Member.SortedList):
				SortedList<string, Member> sortedList = new(members.ToDictionary(m => m.Name), StringComparer.Ordinal);
				a.SortedList = b.SortedList = sortedList;
				read = m => m.SortedList;
				break;
			case nameof(Member.OrderedDictionary):
				OrderedDictionary<string, Member> orderedDictionary = new(members.ToDictionary(m => m.Name));
				a.OrderedDictionary = b.OrderedDictionary = orderedDictionary;
				read = m => m.OrderedDictionary;
				break;
			case nameof(Member.ConcurrentDictionary):
				ConcurrentDictionary<string, Member> concurrentDictionary = new(members.ToDictionary(m => m.Name));
				a.ConcurrentDictionary = b.ConcurrentDictionary = concurrentDictionary;
				read = m => m.ConcurrentDictionary;
				break;
			case nameof(Member.HashSet):
				HashSet<Member> hashSet = [.. members];
				a.HashSet = b.HashSet = hashSet;
				read = m => m.HashSet;
				break;
			case nameof(Member.SortedSet):
				SortedSet<Member> sortedSet = new(members, ByName.Instance);
				a.SortedSet = b.SortedSet = sortedSet;
				read = m => m.SortedSet;
				break;
			case nameof(Member.Queue):
				Queue<Member> queue = new(members);
				a.Queue = b.Queue = queue;
				read = m => m.Queue;
				break;
			case nameof(Member.Stack):
				Stack<Member> stack = new(members);
				a.Stack = b.Stack = stack;
				read = m => m.Stack;
				break;
			case nameof(Member.LinkedList):
				LinkedList<Member> linkedList = new(members);
				a.LinkedList = b.LinkedList = linkedList;
				read = m => m.LinkedList;
				break;
			case nameof(Member.ConcurrentQueue):
				ConcurrentQueue<Member> concurrentQueue = new(members);
				a.ConcurrentQueue = b.ConcurrentQueue = concurrentQueue;
				read = m => m.ConcurrentQueue;
				break;
			case nameof(Member.ConcurrentStack):
				ConcurrentStack<Member> concurrentStack = new(members);
				a.ConcurrentStack = b.ConcurrentStack = concurrentStack;
				read = m => m.ConcurrentStack;
				break;
			case nameof(Member.ConcurrentBag):
				ConcurrentBag<Member> concurrentBag = [.. members];
				a.ConcurrentBag = b.ConcurrentBag = concurrentBag;
				read = m => m.ConcurrentBag;
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
		}

		return (a, read);
	}

	private static IEnumerable<Member> Members(object collection) => collection switch
	{
		IEnumerable<KeyValuePair<string, Member>> pairs => pairs.Select(p => p.Value),
		IEnumerable<Member> items => items,
		_ => throw new ArgumentException("Not a member collection.", nameof(collection)),
	};

	[TestMethod]
	[DataRow(nameof(Member.List))]
	[DataRow(nameof(Member.Array))]
	[DataRow(nameof(Member.Dictionary))]
	[DataRow(nameof(Member.SortedDictionary))]
	[DataRow(nameof(Member.SortedList))]
	[DataRow(nameof(Member.OrderedDictionary))]
	[DataRow(nameof(Member.ConcurrentDictionary))]
	[DataRow(nameof(Member.HashSet))]
	[DataRow(nameof(Member.SortedSet))]
	[DataRow(nameof(Member.Queue))]
	[DataRow(nameof(Member.Stack))]
	[DataRow(nameof(Member.LinkedList))]
	[DataRow(nameof(Member.ConcurrentQueue))]
	[DataRow(nameof(Member.ConcurrentStack))]
	[DataRow(nameof(Member.ConcurrentBag))]
	public void CollectionSharedThroughACycle_IsClonedOnce(string kind)
	{
		(Member a, Func<Member, object?> read) = BuildGroup(kind);
		object source = read(a)!;

		Member aClone = a.DeepClone();

		object cloned = read(aClone)!;
		Assert.AreNotSame(source, cloned);

		Member[] clonedMembers = [.. Members(cloned)];
		Assert.HasCount(2, clonedMembers);
		Assert.IsTrue(clonedMembers.Any(m => ReferenceEquals(m, aClone)), "a's clone is in its own group.");

		foreach (Member member in clonedMembers)
		{
			Assert.AreSame(cloned, read(member), $"{member.Name}'s clone holds a different {kind}.");
		}
	}

	[TestMethod]
	public void CollectionSharedThroughACycle_KeepsItsOrder()
	{
		(Member a, _) = BuildGroup(nameof(Member.Stack));
		Member[] sourceOrder = [.. a.Stack!];

		Member aClone = a.DeepClone();

		CollectionAssert.AreEqual(sourceOrder.Select(m => m.Name).ToArray(), aClone.Stack!.Select(m => m.Name).ToArray());
	}
}
