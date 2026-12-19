namespace Sports;

/// <summary>
/// Unresolved provider input, independent of the evaluation answer.
/// </summary>
/// <param name="Text">
/// Original label.
/// </param>
/// <param name="Squad">
/// Known squad attributes, possibly incomplete.
/// </param>
internal sealed record TeamLabel(string Text, Squad Squad);
