using Common.Enums;
using Common.Exceptions;

namespace housing_scheme_tracker_bal.Schemes;

/// <summary>
/// The allowed status changes (FSD §4.3, BRD FR-3.1 to FR-3.9), held as data. Both the list offered to
/// users (<see cref="AllowedTransitions"/>) and the server's check (<see cref="EnsureCanMove"/>) come from
/// it, so they can never disagree (TSD §7.1).
/// </summary>
public static class SchemeStatusMachine
{
    private static readonly Dictionary<SchemeStatus, SchemeStatus[]> Moves = new()
    {
        [SchemeStatus.Appraisal] = [SchemeStatus.Planning, SchemeStatus.OnHold, SchemeStatus.Dropped],
        [SchemeStatus.Planning] = [SchemeStatus.Appraisal, SchemeStatus.OnSite, SchemeStatus.OnHold, SchemeStatus.Dropped],
        [SchemeStatus.OnSite] = [SchemeStatus.Planning, SchemeStatus.Complete, SchemeStatus.OnHold, SchemeStatus.Dropped],
        [SchemeStatus.Complete] = [],
        [SchemeStatus.Dropped] = [],
    };

    /// <summary>
    /// The statuses the scheme can move to now. On hold can only resume to the status it came from, or
    /// be dropped. Complete is listed even with no homes, so the user can see why it is refused (FSD D-01).
    /// </summary>
    public static IReadOnlyList<SchemeStatus> AllowedTransitions(SchemeStatus current, SchemeStatus? onHoldFrom) =>
        current == SchemeStatus.OnHold
            ? onHoldFrom is { } resumeTo ? [resumeTo, SchemeStatus.Dropped] : [SchemeStatus.Dropped]
            : Moves[current];

    /// <summary>
    /// Checks a status change and returns the scheme's new <c>onHoldFromStatus</c> (FSD §4.3 steps 1 to 3).
    /// </summary>
    /// <exception cref="InvalidTransitionException">The move is not in the table.</exception>
    /// <exception cref="NoHomesException">Moving to Complete with no homes.</exception>
    public static SchemeStatus? EnsureCanMove(SchemeStatus current, SchemeStatus? onHoldFrom, SchemeStatus to, Int32 totalHomes)
    {
        if (!AllowedTransitions(current, onHoldFrom).Contains(to))
        {
            throw new InvalidTransitionException(current, to);
        }

        if (to == SchemeStatus.Complete && totalHomes < 1)
        {
            throw new NoHomesException();
        }

        // Going on hold remembers where from; resuming or dropping clears it.
        return to == SchemeStatus.OnHold ? current : null;
    }
}
