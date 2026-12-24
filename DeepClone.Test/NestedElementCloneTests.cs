// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.DeepClone.Test;

/// <summary>
/// Tests that a collection's elements are deep cloned when they are themselves collections or tuples, not only when
/// they implement <see cref="IDeepCloneable"/> (ktsu-dev/DeepClone#96).
/// </summary>
[TestClass]
public class NestedElementCloneTests
{
	/// <summary>
	/// The lists inside a dictionary are new lists holding clones.
	/// </summary>
	[TestMethod]
	public void DictionaryOfLists_DeepClone_ClonesTheInnerLists()
	{
		SimpleObject item = new() { Id = 1, Name = "One" };
		Dictionary<string, List<SimpleObject>> original = new() { ["k"] = [item] };

		Dictionary<string, List<SimpleObject>> clone = original.DeepClone();

		Assert.AreNotSame(original["k"], clone["k"]);
		Assert.HasCount(1, clone["k"]);
		Assert.AreNotSame(item, clone["k"][0]);
		Assert.AreEqual("One", clone["k"][0].Name);

		clone["k"].Add(new SimpleObject());
		Assert.HasCount(1, original["k"]);
	}

	/// <summary>
	/// A list of lists clones each inner list.
	/// </summary>
	[TestMethod]
	public void ListOfLists_DeepClone_ClonesTheInnerLists()
	{
		SimpleObject item = new() { Id = 2 };
		List<List<SimpleObject>> original = [[item]];

		List<List<SimpleObject>> clone = original.DeepClone();

		Assert.AreNotSame(original[0], clone[0]);
		Assert.AreNotSame(item, clone[0][0]);
	}

	/// <summary>
	/// The inner set and dictionary keep their comparers.
	/// </summary>
	[TestMethod]
	public void InnerSetAndDictionary_DeepClone_KeepTheirComparers()
	{
		List<HashSet<string>> sets = [new(StringComparer.OrdinalIgnoreCase) { "a" }];
		List<Dictionary<string, SimpleObject>> dictionaries = [new(StringComparer.OrdinalIgnoreCase) { ["a"] = new() }];

		List<HashSet<string>> setClone = sets.DeepClone();
		List<Dictionary<string, SimpleObject>> dictionaryClone = dictionaries.DeepClone();

		Assert.AreNotSame(sets[0], setClone[0]);
		Assert.AreSame(StringComparer.OrdinalIgnoreCase, setClone[0].Comparer);
		Assert.AreNotSame(dictionaries[0], dictionaryClone[0]);
		Assert.AreSame(StringComparer.OrdinalIgnoreCase, dictionaryClone[0].Comparer);
		Assert.AreNotSame(dictionaries[0]["A"], dictionaryClone[0]["A"]);
	}

	/// <summary>
	/// Inner sorted sets and sorted dictionaries are cloned, keeping their comparers.
	/// </summary>
	[TestMethod]
	public void InnerSortedCollections_DeepClone_AreCloned()
	{
		List<SortedSet<string>> sets = [new(StringComparer.OrdinalIgnoreCase) { "a" }];
		List<SortedDictionary<string, SimpleObject>> dictionaries = [new(StringComparer.OrdinalIgnoreCase) { ["a"] = new() }];

		List<SortedSet<string>> setClone = sets.DeepClone();
		List<SortedDictionary<string, SimpleObject>> dictionaryClone = dictionaries.DeepClone();

		Assert.AreNotSame(sets[0], setClone[0]);
		Assert.AreSame(StringComparer.OrdinalIgnoreCase, setClone[0].Comparer);
		Assert.AreNotSame(dictionaries[0], dictionaryClone[0]);
		Assert.AreNotSame(dictionaries[0]["a"], dictionaryClone[0]["a"]);
	}

	/// <summary>
	/// An array inside a list is a new array holding clones.
	/// </summary>
	[TestMethod]
	public void ListOfArrays_DeepClone_ClonesTheInnerArrays()
	{
		SimpleObject item = new() { Id = 3 };
		List<SimpleObject[]> original = [[item]];

		List<SimpleObject[]> clone = original.DeepClone();

		Assert.AreNotSame(original[0], clone[0]);
		Assert.AreNotSame(item, clone[0][0]);
	}

	/// <summary>
	/// The components of a value tuple are cloned.
	/// </summary>
	[TestMethod]
	public void ListOfValueTuples_DeepClone_ClonesTheComponents()
	{
		SimpleObject item = new() { Id = 4, Name = "Four" };
		List<(SimpleObject Item, int Count)> original = [(item, 1)];

		List<(SimpleObject Item, int Count)> clone = original.DeepClone();

		Assert.AreNotSame(item, clone[0].Item);
		Assert.AreEqual("Four", clone[0].Item.Name);
		Assert.AreEqual(1, clone[0].Count);
	}

	/// <summary>
	/// The components of a reference tuple are cloned.
	/// </summary>
	[TestMethod]
	public void ListOfTuples_DeepClone_ClonesTheComponents()
	{
		SimpleObject item = new() { Id = 5 };
		List<Tuple<SimpleObject, string>> original = [Tuple.Create(item, "x")];

		List<Tuple<SimpleObject, string>> clone = original.DeepClone();

		Assert.AreNotSame(original[0], clone[0]);
		Assert.AreNotSame(item, clone[0].Item1);
		Assert.AreEqual("x", clone[0].Item2);
	}

	/// <summary>
	/// A nested list held as <see cref="object"/> is chosen by its runtime type and cloned.
	/// </summary>
	[TestMethod]
	public void BoxedNestedList_DeepClone_IsCloned()
	{
		SimpleObject item = new() { Id = 6 };
		List<SimpleObject> inner = [item];
		List<object> original = [inner, (item, 7)];

		List<object> clone = original.DeepClone();

		List<SimpleObject> innerClone = (List<SimpleObject>)clone[0];
		Assert.AreNotSame(inner, innerClone);
		(SimpleObject tupleItem, _) = ((SimpleObject, int))clone[1];
		Assert.AreSame(innerClone[0], tupleItem, "one object reached twice in one call clones to one clone");
	}

	/// <summary>
	/// A list shared by two owners in one call clones to one list.
	/// </summary>
	[TestMethod]
	public void SharedInnerList_DeepClone_StaysShared()
	{
		List<SimpleObject> inner = [new()];
		List<List<SimpleObject>> original = [inner, inner];

		List<List<SimpleObject>> clone = original.DeepClone();

		Assert.AreNotSame(inner, clone[0]);
		Assert.AreSame(clone[0], clone[1]);
	}

	/// <summary>
	/// A list that holds itself does not overflow the stack.
	/// </summary>
	[TestMethod]
	public void SelfContainingList_DeepClone_Terminates()
	{
		List<object> original = [];
		original.Add(original);

		List<object> clone = original.DeepClone();

		Assert.HasCount(1, clone);
		Assert.AreNotSame(original, clone);
	}

	/// <summary>
	/// A subclass of a supported collection is not cloned as its base type, which would lose its type.
	/// </summary>
	[TestMethod]
	public void SubclassedInnerList_DeepClone_KeepsItsType()
	{
		NamedList inner = [new()];
		List<List<SimpleObject>> original = [inner];

		List<List<SimpleObject>> clone = original.DeepClone();

		Assert.IsInstanceOfType<NamedList>(clone[0]);
	}

	/// <summary>
	/// Every value tuple arity from one to seven clones each of its components.
	/// </summary>
	[TestMethod]
	public void ValueTuplesOfEveryArity_DeepClone_CloneEachComponent()
	{
		SimpleObject a = new() { Id = 1 };
		object[] tuples =
		[
			ValueTuple.Create(a),
			(a, a),
			(a, a, a),
			(a, a, a, a),
			(a, a, a, a, a),
			(a, a, a, a, a, a),
			(a, a, a, a, a, a, a),
		];

		object[] clones = tuples.DeepClone();

		for (int arity = 1; arity <= tuples.Length; arity++)
		{
			System.Runtime.CompilerServices.ITuple clone = (System.Runtime.CompilerServices.ITuple)clones[arity - 1];
			Assert.AreEqual(arity, clone.Length);
			for (int i = 0; i < arity; i++)
			{
				Assert.AreNotSame(a, clone[i], $"arity {arity}, component {i}");
				Assert.AreSame(clone[0], clone[i], "one object reached twice in one call clones to one clone");
			}
		}
	}

	/// <summary>
	/// Every reference tuple arity from one to seven clones each of its components.
	/// </summary>
	[TestMethod]
	public void TuplesOfEveryArity_DeepClone_CloneEachComponent()
	{
		SimpleObject a = new() { Id = 1 };
		object[] tuples =
		[
			Tuple.Create(a),
			Tuple.Create(a, a),
			Tuple.Create(a, a, a),
			Tuple.Create(a, a, a, a),
			Tuple.Create(a, a, a, a, a),
			Tuple.Create(a, a, a, a, a, a),
			Tuple.Create(a, a, a, a, a, a, a),
		];

		object[] clones = tuples.DeepClone();

		for (int arity = 1; arity <= tuples.Length; arity++)
		{
			Assert.AreNotSame(tuples[arity - 1], clones[arity - 1]);
			System.Runtime.CompilerServices.ITuple clone = (System.Runtime.CompilerServices.ITuple)clones[arity - 1];
			Assert.AreEqual(arity, clone.Length);
			for (int i = 0; i < arity; i++)
			{
				Assert.AreNotSame(a, clone[i], $"arity {arity}, component {i}");
			}
		}
	}

	/// <summary>
	/// A nullable value tuple is cloned when it has a value, and stays null when it has none.
	/// </summary>
	[TestMethod]
	public void ListOfNullableValueTuples_DeepClone_ClonesThePresentOnes()
	{
		SimpleObject item = new() { Id = 8 };
		List<(SimpleObject Item, int Count)?> original = [(item, 1), null];

		List<(SimpleObject Item, int Count)?> clone = original.DeepClone();

		Assert.AreNotSame(item, clone[0]!.Value.Item);
		Assert.IsNull(clone[1]);
	}

	/// <summary>
	/// Arrays the library does not clone as nested elements, a multi-dimensional one and a single-dimensional one
	/// with a non-zero lower bound, are copied by reference.
	/// </summary>
	[TestMethod]
	public void UnsupportedArrayShapes_DeepClone_AreCopiedByReference()
	{
		Array grid = Array.CreateInstance(typeof(SimpleObject), 1, 1);
		Array offset = Array.CreateInstance(typeof(SimpleObject), [1], [1]);
		List<object> original = [grid, offset];

		List<object> clone = original.DeepClone();

		Assert.AreSame(grid, clone[0]);
		Assert.AreSame(offset, clone[1]);
	}

	/// <summary>
	/// An element of a generic type that is not a supported collection or tuple, and of a sealed non-generic type,
	/// is copied by reference.
	/// </summary>
	[TestMethod]
	public void UnsupportedElementTypes_DeepClone_AreCopiedByReference()
	{
		Queue<SimpleObject> queue = new();
		Uri uri = new("https://example.com/");
		List<object> original = [queue, uri];
		List<Uri> uris = [uri];

		List<object> clone = original.DeepClone();
		List<Uri> uriClone = uris.DeepClone();

		Assert.AreSame(queue, clone[0]);
		Assert.AreSame(uri, clone[1]);
		Assert.AreSame(uri, uriClone[0]);
	}

	/// <summary>
	/// A list subclass the library does not know how to clone.
	/// </summary>
	private sealed class NamedList : List<SimpleObject>;
}
