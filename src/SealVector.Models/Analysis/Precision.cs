namespace SealVector.Models.Analysis;

/// <summary>
/// Coordinate storage in a packed flat scan.
/// </summary>
public enum Precision
{
    /// <summary>
    /// Original single precision.
    /// </summary>
    Float32,
    /// <summary>
    /// Half precision with finite range checks.
    /// </summary>
    Half,
    /// <summary>
    /// Symmetric signed bytes with one scale per record.
    /// </summary>
    Int8
}
