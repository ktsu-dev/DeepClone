// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.DeepClone;

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

/// <summary>
/// Deep cloning of elements that are themselves collections or tuples (ktsu-dev/DeepClone#96).
/// </summary>
public static partial class DeepCloneContainerExtensions
{
	/// <summary>
	/// The nested collections whose element clone is running on this thread, compared by reference, so a collection
	/// that holds itself is copied as it is rather than overflowing the stack.
	/// </summary>
	[ThreadStatic]
	private static HashSet<object>? nestedSourcesInProgress;

	/// <summary>
	/// Deep clones an element whose runtime type is a nested collection or a tuple, or returns
	/// <see langword="false"/> when it is neither.
	/// </summary>
	/// <typeparam name="T">The element's static type.</typeparam>
	/// <param name="source">The element.</param>
	/// <param name="clone">Its clone.</param>
	/// <returns><see langword="true"/> when <paramref name="source"/> was cloned.</returns>
	/// <remarks>
	/// An element is matched by its exact runtime type: a <see cref="List{T}"/>, <see cref="Dictionary{TKey, TValue}"/>,
	/// <see cref="HashSet{T}"/>, <see cref="SortedSet{T}"/>, <see cref="SortedDictionary{TKey, TValue}"/>, a
	/// single-dimensional array, or a <see cref="ValueTuple"/> or <see cref="Tuple"/> of one to seven components.
	/// Each collection is cloned by its own overload, so it keeps its comparer and a collection reached twice in one
	/// call clones to one collection. A subclass of one of them is left as it is, since cloning it as its base type
	/// would change its type. A collection that holds itself keeps that inner reference to the source. Under
	/// NativeAOT, a type the runtime can't instantiate the cloner for, which is one with a value-type argument, is
	/// copied as it is, as <see cref="CreatePairCloner"/> does for pairs.
	/// </remarks>
	private static bool TryCloneNested<T>(T source, out T clone)
	{
		clone = default!;
		if (!NestedCandidate<T>.MayBeNested || source is null || NestedCloner.For(source.GetType()) is not { } cloner)
		{
			return false;
		}

		nestedSourcesInProgress ??= new HashSet<object>(CloneContext.ReferenceComparer.Instance);
		bool tracked = !typeof(T).IsValueType;
		if (tracked && !nestedSourcesInProgress.Add(source))
		{
			clone = source;
			return true;
		}

		try
		{
			clone = (T)cloner.CloneBoxed(source);
			return true;
		}
		finally
		{
			if (tracked)
			{
				nestedSourcesInProgress.Remove(source);
			}
		}
	}

	/// <summary>
	/// Decides once per static element type whether an element of it can be a nested collection or tuple.
	/// </summary>
	/// <typeparam name="T">The element's static type.</typeparam>
	private static class NestedCandidate<T>
	{
		/// <summary>
		/// Gets a value indicating whether an element of <typeparamref name="T"/> can be a nested collection or tuple:
		/// a value type only when it is a value tuple, and a reference type unless it is <see cref="string"/> or a
		/// sealed, non-generic class.
		/// </summary>
		internal static bool MayBeNested { get; } = Decide();

		private static bool Decide()
		{
			Type type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
			if (type.IsValueType)
			{
				return type.IsGenericType && type.FullName?.StartsWith("System.ValueTuple`", StringComparison.Ordinal) == true;
			}

			return type != typeof(string) && (type.IsArray || type.IsGenericType || !type.IsSealed);
		}
	}

	/// <summary>
	/// Caches, per runtime type, the cloner for a nested collection or tuple.
	/// </summary>
	private static class NestedCloner
	{
		private static readonly ConcurrentDictionary<Type, IBoxedCloner?> Cloners = new();

		/// <summary>
		/// Gets the cloner for an element of <paramref name="runtimeType"/>, or <see langword="null"/> when it is not a
		/// nested collection or tuple the library clones.
		/// </summary>
		/// <param name="runtimeType">The runtime type of the element.</param>
		/// <returns>The cloner, or <see langword="null"/>.</returns>
		internal static IBoxedCloner? For(Type runtimeType) =>
			(runtimeType.IsGenericType || runtimeType.IsArray)
				? Cloners.GetOrAdd(runtimeType, static type => CreateNestedCloner(type))
				: null;
	}

	/// <summary>
	/// Creates the cloner for a nested collection or tuple type, or returns <see langword="null"/> when the type is
	/// not one the library clones, or the runtime can't make the cloner's instantiation.
	/// </summary>
	/// <param name="type">The runtime type of the element.</param>
	/// <returns>The cloner, or <see langword="null"/>.</returns>
	[UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode", Justification = "An instantiation the runtime can't make is caught, and the element is then copied as it is, as for pairs (ktsu-dev/DeepClone#92).")]
	private static IBoxedCloner? CreateNestedCloner(Type type)
	{
		try
		{
			if (type.IsArray)
			{
				return type.GetArrayRank() == 1 && type.GetElementType() is { } elementType
					? (IBoxedCloner?)Activator.CreateInstance(typeof(ArrayElementCloner<>).MakeGenericType(elementType))
					: null;
			}

			Type definition = type.GetGenericTypeDefinition();
			Type[] arguments = type.GetGenericArguments();
			return (IBoxedCloner?)(definition switch
			{
				_ when definition == typeof(List<>) => Activator.CreateInstance(typeof(ListElementCloner<>).MakeGenericType(arguments)),
				_ when definition == typeof(Dictionary<,>) => Activator.CreateInstance(typeof(DictionaryElementCloner<,>).MakeGenericType(arguments)),
				_ when definition == typeof(HashSet<>) => Activator.CreateInstance(typeof(HashSetElementCloner<>).MakeGenericType(arguments)),
				_ when definition == typeof(SortedSet<>) => Activator.CreateInstance(typeof(SortedSetElementCloner<>).MakeGenericType(arguments)),
				_ when definition == typeof(SortedDictionary<,>) => Activator.CreateInstance(typeof(SortedDictionaryElementCloner<,>).MakeGenericType(arguments)),
				_ when definition == typeof(ValueTuple<>) => Activator.CreateInstance(typeof(ValueTupleCloner<>).MakeGenericType(arguments)),
				_ when definition == typeof(ValueTuple<,>) => Activator.CreateInstance(typeof(ValueTupleCloner<,>).MakeGenericType(arguments)),
				_ when definition == typeof(ValueTuple<,,>) => Activator.CreateInstance(typeof(ValueTupleCloner<,,>).MakeGenericType(arguments)),
				_ when definition == typeof(ValueTuple<,,,>) => Activator.CreateInstance(typeof(ValueTupleCloner<,,,>).MakeGenericType(arguments)),
				_ when definition == typeof(ValueTuple<,,,,>) => Activator.CreateInstance(typeof(ValueTupleCloner<,,,,>).MakeGenericType(arguments)),
				_ when definition == typeof(ValueTuple<,,,,,>) => Activator.CreateInstance(typeof(ValueTupleCloner<,,,,,>).MakeGenericType(arguments)),
				_ when definition == typeof(ValueTuple<,,,,,,>) => Activator.CreateInstance(typeof(ValueTupleCloner<,,,,,,>).MakeGenericType(arguments)),
				_ when definition == typeof(Tuple<>) => Activator.CreateInstance(typeof(TupleCloner<>).MakeGenericType(arguments)),
				_ when definition == typeof(Tuple<,>) => Activator.CreateInstance(typeof(TupleCloner<,>).MakeGenericType(arguments)),
				_ when definition == typeof(Tuple<,,>) => Activator.CreateInstance(typeof(TupleCloner<,,>).MakeGenericType(arguments)),
				_ when definition == typeof(Tuple<,,,>) => Activator.CreateInstance(typeof(TupleCloner<,,,>).MakeGenericType(arguments)),
				_ when definition == typeof(Tuple<,,,,>) => Activator.CreateInstance(typeof(TupleCloner<,,,,>).MakeGenericType(arguments)),
				_ when definition == typeof(Tuple<,,,,,>) => Activator.CreateInstance(typeof(TupleCloner<,,,,,>).MakeGenericType(arguments)),
				_ when definition == typeof(Tuple<,,,,,,>) => Activator.CreateInstance(typeof(TupleCloner<,,,,,,>).MakeGenericType(arguments)),
				_ => null,
			});
		}
		catch (NotSupportedException)
		{
			return null;
		}
	}

	/// <summary>
	/// Deep clones a nested single-dimensional array.
	/// </summary>
	/// <typeparam name="TItem">The element type of the array.</typeparam>
	private sealed class ArrayElementCloner<TItem> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source) => source is TItem[] array ? array.DeepClone() : source;
	}

	/// <summary>
	/// Deep clones a nested list.
	/// </summary>
	/// <typeparam name="TItem">The element type of the list.</typeparam>
	private sealed class ListElementCloner<TItem> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source) => ((List<TItem>)source).DeepClone();
	}

	/// <summary>
	/// Deep clones a nested dictionary, keeping its comparer.
	/// </summary>
	/// <typeparam name="TKey">The key type.</typeparam>
	/// <typeparam name="TValue">The value type.</typeparam>
	private sealed class DictionaryElementCloner<TKey, TValue> : IBoxedCloner
		where TKey : notnull
	{
		/// <inheritdoc />
		public object CloneBoxed(object source) => ((Dictionary<TKey, TValue>)source).DeepClone();
	}

	/// <summary>
	/// Deep clones a nested sorted dictionary, keeping its comparer.
	/// </summary>
	/// <typeparam name="TKey">The key type.</typeparam>
	/// <typeparam name="TValue">The value type.</typeparam>
	private sealed class SortedDictionaryElementCloner<TKey, TValue> : IBoxedCloner
		where TKey : notnull
	{
		/// <inheritdoc />
		public object CloneBoxed(object source) => ((SortedDictionary<TKey, TValue>)source).DeepClone();
	}

	/// <summary>
	/// Deep clones a nested hash set, keeping its comparer.
	/// </summary>
	/// <typeparam name="TItem">The element type of the set.</typeparam>
	private sealed class HashSetElementCloner<TItem> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source) => ((HashSet<TItem>)source).DeepClone();
	}

	/// <summary>
	/// Deep clones a nested sorted set, keeping its comparer.
	/// </summary>
	/// <typeparam name="TItem">The element type of the set.</typeparam>
	private sealed class SortedSetElementCloner<TItem> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source) => ((SortedSet<TItem>)source).DeepClone();
	}

	/// <summary>
	/// Deep clones each component of a <see cref="ValueTuple"/> with 1 component.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	private sealed class ValueTupleCloner<T1> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			ValueTuple<T1> tuple = (ValueTuple<T1>)source;
			return new ValueTuple<T1>(DeepClone(tuple.Item1));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="ValueTuple"/> with 2 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	private sealed class ValueTupleCloner<T1, T2> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			ValueTuple<T1, T2> tuple = (ValueTuple<T1, T2>)source;
			return new ValueTuple<T1, T2>(DeepClone(tuple.Item1), DeepClone(tuple.Item2));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="ValueTuple"/> with 3 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	private sealed class ValueTupleCloner<T1, T2, T3> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			ValueTuple<T1, T2, T3> tuple = (ValueTuple<T1, T2, T3>)source;
			return new ValueTuple<T1, T2, T3>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="ValueTuple"/> with 4 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	/// <typeparam name="T4">The type of component 4.</typeparam>
	private sealed class ValueTupleCloner<T1, T2, T3, T4> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			ValueTuple<T1, T2, T3, T4> tuple = (ValueTuple<T1, T2, T3, T4>)source;
			return new ValueTuple<T1, T2, T3, T4>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3), DeepClone(tuple.Item4));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="ValueTuple"/> with 5 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	/// <typeparam name="T4">The type of component 4.</typeparam>
	/// <typeparam name="T5">The type of component 5.</typeparam>
	private sealed class ValueTupleCloner<T1, T2, T3, T4, T5> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			ValueTuple<T1, T2, T3, T4, T5> tuple = (ValueTuple<T1, T2, T3, T4, T5>)source;
			return new ValueTuple<T1, T2, T3, T4, T5>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3), DeepClone(tuple.Item4), DeepClone(tuple.Item5));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="ValueTuple"/> with 6 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	/// <typeparam name="T4">The type of component 4.</typeparam>
	/// <typeparam name="T5">The type of component 5.</typeparam>
	/// <typeparam name="T6">The type of component 6.</typeparam>
	private sealed class ValueTupleCloner<T1, T2, T3, T4, T5, T6> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			ValueTuple<T1, T2, T3, T4, T5, T6> tuple = (ValueTuple<T1, T2, T3, T4, T5, T6>)source;
			return new ValueTuple<T1, T2, T3, T4, T5, T6>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3), DeepClone(tuple.Item4), DeepClone(tuple.Item5), DeepClone(tuple.Item6));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="ValueTuple"/> with 7 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	/// <typeparam name="T4">The type of component 4.</typeparam>
	/// <typeparam name="T5">The type of component 5.</typeparam>
	/// <typeparam name="T6">The type of component 6.</typeparam>
	/// <typeparam name="T7">The type of component 7.</typeparam>
	private sealed class ValueTupleCloner<T1, T2, T3, T4, T5, T6, T7> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			ValueTuple<T1, T2, T3, T4, T5, T6, T7> tuple = (ValueTuple<T1, T2, T3, T4, T5, T6, T7>)source;
			return new ValueTuple<T1, T2, T3, T4, T5, T6, T7>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3), DeepClone(tuple.Item4), DeepClone(tuple.Item5), DeepClone(tuple.Item6), DeepClone(tuple.Item7));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="Tuple"/> with 1 component.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	private sealed class TupleCloner<T1> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			Tuple<T1> tuple = (Tuple<T1>)source;
			return new Tuple<T1>(DeepClone(tuple.Item1));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="Tuple"/> with 2 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	private sealed class TupleCloner<T1, T2> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			Tuple<T1, T2> tuple = (Tuple<T1, T2>)source;
			return new Tuple<T1, T2>(DeepClone(tuple.Item1), DeepClone(tuple.Item2));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="Tuple"/> with 3 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	private sealed class TupleCloner<T1, T2, T3> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			Tuple<T1, T2, T3> tuple = (Tuple<T1, T2, T3>)source;
			return new Tuple<T1, T2, T3>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="Tuple"/> with 4 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	/// <typeparam name="T4">The type of component 4.</typeparam>
	private sealed class TupleCloner<T1, T2, T3, T4> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			Tuple<T1, T2, T3, T4> tuple = (Tuple<T1, T2, T3, T4>)source;
			return new Tuple<T1, T2, T3, T4>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3), DeepClone(tuple.Item4));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="Tuple"/> with 5 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	/// <typeparam name="T4">The type of component 4.</typeparam>
	/// <typeparam name="T5">The type of component 5.</typeparam>
	private sealed class TupleCloner<T1, T2, T3, T4, T5> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			Tuple<T1, T2, T3, T4, T5> tuple = (Tuple<T1, T2, T3, T4, T5>)source;
			return new Tuple<T1, T2, T3, T4, T5>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3), DeepClone(tuple.Item4), DeepClone(tuple.Item5));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="Tuple"/> with 6 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	/// <typeparam name="T4">The type of component 4.</typeparam>
	/// <typeparam name="T5">The type of component 5.</typeparam>
	/// <typeparam name="T6">The type of component 6.</typeparam>
	private sealed class TupleCloner<T1, T2, T3, T4, T5, T6> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			Tuple<T1, T2, T3, T4, T5, T6> tuple = (Tuple<T1, T2, T3, T4, T5, T6>)source;
			return new Tuple<T1, T2, T3, T4, T5, T6>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3), DeepClone(tuple.Item4), DeepClone(tuple.Item5), DeepClone(tuple.Item6));
		}
	}

	/// <summary>
	/// Deep clones each component of a <see cref="Tuple"/> with 7 components.
	/// </summary>
	/// <typeparam name="T1">The type of component 1.</typeparam>
	/// <typeparam name="T2">The type of component 2.</typeparam>
	/// <typeparam name="T3">The type of component 3.</typeparam>
	/// <typeparam name="T4">The type of component 4.</typeparam>
	/// <typeparam name="T5">The type of component 5.</typeparam>
	/// <typeparam name="T6">The type of component 6.</typeparam>
	/// <typeparam name="T7">The type of component 7.</typeparam>
	private sealed class TupleCloner<T1, T2, T3, T4, T5, T6, T7> : IBoxedCloner
	{
		/// <inheritdoc />
		public object CloneBoxed(object source)
		{
			Tuple<T1, T2, T3, T4, T5, T6, T7> tuple = (Tuple<T1, T2, T3, T4, T5, T6, T7>)source;
			return new Tuple<T1, T2, T3, T4, T5, T6, T7>(DeepClone(tuple.Item1), DeepClone(tuple.Item2), DeepClone(tuple.Item3), DeepClone(tuple.Item4), DeepClone(tuple.Item5), DeepClone(tuple.Item6), DeepClone(tuple.Item7));
		}
	}
}
