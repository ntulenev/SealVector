using SealVector.Resolution.Contracts.Roster;

namespace Playground.Sports.Matching;

/// <summary>
/// Outcome counts for one set of predictions against a complete answer key.
/// </summary>
internal sealed class DecisionTotals
{
    /// <summary>
    /// Scores each prediction against its corresponding case.
    /// </summary>
    /// <param name="cases">
    /// Expected team identities or known absences.
    /// </param>
    /// <param name="predicted">
    /// One prediction or abstention per case.
    /// </param>
    internal DecisionTotals(IReadOnlyList<Example> cases, IReadOnlyList<TeamId?> predicted)
    {
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(predicted);
        if (cases.Count != predicted.Count)
        {
            throw new ArgumentException("Expected one decision per example.", nameof(predicted));
        }
        Accepted = predicted.Count(x => x is not null);
        Deferred = cases.Count - Accepted;
        Correct = cases.Zip(predicted).Count(p => p.First.Expected is not null && p.First.Expected == p.Second);
        FalseLinks = cases.Zip(predicted).Count(p => p.First.Expected is null && p.Second is not null);
    }

    /// <summary>
    /// Cases assigned to a team.
    /// </summary>
    internal int Accepted { get; }

    /// <summary>
    /// Assignments with the expected identity.
    /// </summary>
    internal int Correct { get; }

    /// <summary>
    /// Cases left unassigned.
    /// </summary>
    internal int Deferred { get; }

    /// <summary>
    /// Assignments for absent teams.
    /// </summary>
    internal int FalseLinks { get; }
}
