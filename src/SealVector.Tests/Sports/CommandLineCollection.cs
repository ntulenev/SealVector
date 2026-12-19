namespace SealVector.Tests;

// The CLI owns the process console and reads cache overrides relative to the working directory.
[CollectionDefinition(nameof(CommandLineCollection), DisableParallelization = true)]
public sealed class CommandLineCollection
{
}
