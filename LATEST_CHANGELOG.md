## v2.8.4 (patch)

Changes since v2.8.3:

- Cover every tuple arity and the element shapes left by reference (Claude)
- [patch] Deep clone elements that are collections or tuples (Claude)
- Merge main into fix/116-netstandard-immutable-dictionaries (Claude)
- Return the same immutable type from DeepClone on immutable lists, arrays, sets, stacks and queues [patch] (Claude)
- Register a collection's clone before cloning its items, so a cycle through it shares one clone [patch] (Claude)
- [patch] Give the netstandard builds the immutable dictionary overloads (Claude)
- Enumerate a source instead of copying it, so a ConcurrentDictionary being written clones cleanly [patch] (Claude)

