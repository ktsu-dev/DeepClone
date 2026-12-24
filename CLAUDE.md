# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

**ktsu.DeepClone** is a lightweight .NET library providing a generic interface for implementing deep cloning functionality. It uses the Curiously Recurring Template Pattern (CRTP) for type-safe cloning in inheritance hierarchies.

The library is part of the ktsu.dev ecosystem and uses the custom `ktsu.Sdk` for standardized build configuration.

## Build and Test Commands

```bash
# Build the project
dotnet build

# Run all tests
dotnet test

# Run a specific test by filter
dotnet test --filter "FullyQualifiedName~DeepCloneTests.SimpleObject_DeepClone_ShouldCreateIndependentCopy"

# Build for release
dotnet build --configuration Release

# Create NuGet package
dotnet pack --configuration Release --output ./staging
```

## Architecture

### Core Components

- **`IDeepCloneable`** (`DeepClone/IDeepCloneable.cs`) - Non-generic interface defining `object DeepClone()` for polymorphic cloning
- **`DeepCloneable<TDerived>`** (`DeepClone/DeepCloneable.cs`) - Abstract base class implementing CRTP pattern with:
  - `TDerived DeepClone()` - Public method returning strongly-typed clone
  - `CreateInstance()` - Abstract factory method for derived types to implement
  - `DeepClone(TDerived clone)` - Virtual method for copying properties
- **`DeepCloneContainerExtensions`** (`DeepClone/DeepCloneContainerExtensions.cs`) - Extension methods for cloning collections (List, Dictionary, HashSet, Stack, etc.)

### Implementation Pattern

Classes inherit from `DeepCloneable<T>` using CRTP and implement two methods:

```csharp
public class MyClass : DeepCloneable<MyClass>
{
    protected override MyClass CreateInstance() => new MyClass();

    protected override void DeepClone(MyClass clone)
    {
        base.DeepClone(clone);  // Always call base first in derived classes
        clone.Property = Property;
        clone.NestedObject = NestedObject?.DeepClone();
        clone.Collection.DeepCloneFrom(Collection);  // Use extension for collections
    }
}
```

### Key Design Decisions

- **CRTP Pattern**: Enables type-safe cloning without casting in inheritance hierarchies
- **Factory Method**: `CreateInstance()` separates object creation from property copying
- **Extension Methods**: `DeepCloneFrom()` handles in-place collection cloning; `DeepClone()` returns new collections.
  `DeepClone()` keeps the source's comparer, while `DeepCloneFrom()` keeps the destination's, so `DeepCloneFrom()`
  throws `ArgumentException` when a `HashSet`, `SortedSet`, `Dictionary`, `SortedDictionary`, `SortedList`,
  `ConcurrentDictionary` or (.NET 9+) `OrderedDictionary` source uses a different comparer from a destination of the
  same kind (#139, #143). `StringComparer.Ordinal` and the default
  string comparer count as the same. Pinned by `DeepCloneFromComparerTests`
- **NativeAOT**: the library builds with `IsAotCompatible` on net8.0 and later, so an AOT or trimming warning fails
  the build. A `KeyValuePair` element reached through a generic `T` is cloned by a cloner made with
  `MakeGenericType`, which NativeAOT can't make for a value-type key or value. That case is caught and the pair is
  copied as it is, and the `IEnumerable<KeyValuePair<TKey, TValue>>` / `ICollection<KeyValuePair<TKey, TValue>>`
  overloads clone pairs without reflection (#92). Pinned by `KeyValuePairOverloadTests`
- **Nested elements**: an element that is itself a `List<>`, `Dictionary<,>`, `HashSet<>`, `SortedSet<>`,
  `SortedDictionary<,>`, single-dimensional array, or a `ValueTuple`/`Tuple` of one to seven components is cloned
  through that collection's own overload (keeping its comparer and the clone context), chosen by the element's exact
  runtime type, so a subclass is left as it is (#96). The cloner is built with `MakeGenericType` and copied as it is
  when NativeAOT can't make it, as for pairs. A collection holding itself keeps that inner reference. Code lives in
  `DeepCloneContainerExtensions.Nested.cs`; pinned by `NestedElementCloneTests`
- **Polymorphic Support**: Non-generic `IDeepCloneable` interface enables cloning through base type references
- **Clone Context**: `CloneContext` (internal, thread-static) maps each source to its clone for one top-level `DeepClone()` call or collection extension call. `DeepCloneable.DeepClone()` registers the clone before calling the override, so cycles resolve and shared references stay shared; the outermost scope clears the map, or drops it when it held more than `MaxRetainedEntries` (1,024) so one large clone does not keep its memory or slow later clones on that thread (#156). Each collection `DeepClone()` overload also looks up and registers the collection itself, so a collection shared by two owners clones to one collection (#149). The mutable collection overloads (`List`, arrays, `Dictionary`, `SortedDictionary`, `SortedList`, `OrderedDictionary`, `HashSet`, `SortedSet`, `Queue`, `Stack`, `LinkedList` and the concurrent collections) register the empty clone before cloning the items, as `DeepCloneable.DeepClone()` does, so a collection reached again through a cycle while its items are cloned is the same clone (#162). Immutable, frozen and interface-typed results are built from the cloned items, so a cycle through one of those is cloned once per path. Pinned by `CyclicSharedCollectionTests` A clone is reused only by an overload returning the same type, so a list cloned once as `List<T>` and once as `IEnumerable<T>` gets one clone of each. Pinned by `CloneContextTests`

## Project Structure

```
DeepClone/
├── DeepClone/                 # Main library
│   ├── IDeepCloneable.cs
│   ├── DeepCloneable.cs
│   └── DeepCloneContainerExtensions.cs
├── DeepClone.Test/            # MSTest test project
│   ├── DeepCloneTests.cs
│   ├── HierarchicalDeepCloneTests.cs
│   ├── ImmutableCollectionTests.cs
│   ├── SpecializedCollectionTests.cs
│   ├── ThreadSafetyTests.cs
│   └── Mocks/                 # Test helper classes
└── DeepClone.Test.NetStandard/ # Links DeepClone.Test files, runs them against the netstandard2.0 build
```

## Testing

Tests use MSTest.Sdk. Test categories:
- **DeepCloneTests** - Core functionality (simple objects, nested objects, polymorphism, circular references)
- **HierarchicalDeepCloneTests** - Inheritance hierarchy cloning
- **ImmutableCollectionTests** - ImmutableArray, ImmutableList, ImmutableDictionary support
- **SpecializedCollectionTests** - HashSet, SortedSet, Stack, Queue, LinkedList, ConcurrentDictionary
- **ThreadSafetyTests** - Multi-threaded cloning scenarios

## Multi-targeting

The library targets: `net10.0`, `net9.0`, `net8.0`, `netstandard2.1`, `netstandard2.0`. A .NET 5-7 app, .NET Framework, Unity or Mono restores a `netstandard` build, so `#if NET` code is not what those consumers run.

Tests target only `net10.0`. `DeepClone.Test` runs against the net10.0 build. `DeepClone.Test.NetStandard`
compiles a few of the same files (linked, not copied) against the netstandard2.0 build, through
`SetTargetFramework` on its project reference, so an overload or comparer that exists only under `#if NET`
fails there (ktsu-dev/DeepClone#116). Link another test file into it when it covers code with a netstandard path.
