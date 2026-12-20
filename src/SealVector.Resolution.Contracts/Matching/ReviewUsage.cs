namespace SealVector.Resolution.Contracts.Matching;

/// <summary>
/// Nonnegative token counts for one review or a sequence of reviews.
/// </summary>
internal readonly record struct ReviewUsage
{
    /// <summary>
    /// Validates the usage reported by the provider.
    /// </summary>
    /// <param name="input">
    /// Prompt token count.
    /// </param>
    /// <param name="output">
    /// Completion token count.
    /// </param>
    internal ReviewUsage(long input, long output)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(input);
        ArgumentOutOfRangeException.ThrowIfNegative(output);
        Input = input;
        Output = output;
    }

    /// <summary>
    /// Accumulates both counters without silently wrapping.
    /// </summary>
    /// <param name="next">
    /// Usage from the next review.
    /// </param>
    internal ReviewUsage Add(ReviewUsage next) => new(checked(Input + next.Input), checked(Output + next.Output));

    /// <summary>
    /// Prompt tokens consumed.
    /// </summary>
    internal long Input { get; }

    /// <summary>
    /// Completion tokens consumed.
    /// </summary>
    internal long Output { get; }
}
