namespace Sports;

/// <summary>One incoming provider label.</summary>
/// <param name="Text">Query name.</param>
/// <param name="Expected">Correct record or the empty string for no match.</param>
internal sealed record Example(string Text, string Expected);
