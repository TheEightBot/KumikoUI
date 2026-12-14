// Uno registers dependency properties in a table that is not safe to write from two threads. Tests that create
// controls or touch their static properties would race in the type initializers, so the classes run one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
