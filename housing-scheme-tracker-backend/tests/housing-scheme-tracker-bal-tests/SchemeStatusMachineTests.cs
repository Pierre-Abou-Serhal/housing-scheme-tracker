using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Schemes;
using Shouldly;

namespace housing_scheme_tracker_bal_tests;

/// <summary>Every allowed and every refused status change in FSD §4.3 (TSD §10).</summary>
public sealed class SchemeStatusMachineTests
{
    private const Int32 SomeHomes = 10;

    /// <summary>FSD §4.3, as (from, on hold from, to).</summary>
    public static TheoryData<SchemeStatus, SchemeStatus?, SchemeStatus> Allowed => new()
    {
        { SchemeStatus.Appraisal, null, SchemeStatus.Planning },
        { SchemeStatus.Appraisal, null, SchemeStatus.OnHold },
        { SchemeStatus.Appraisal, null, SchemeStatus.Dropped },
        { SchemeStatus.Planning, null, SchemeStatus.Appraisal },
        { SchemeStatus.Planning, null, SchemeStatus.OnSite },
        { SchemeStatus.Planning, null, SchemeStatus.OnHold },
        { SchemeStatus.Planning, null, SchemeStatus.Dropped },
        { SchemeStatus.OnSite, null, SchemeStatus.Planning },
        { SchemeStatus.OnSite, null, SchemeStatus.Complete },
        { SchemeStatus.OnSite, null, SchemeStatus.OnHold },
        { SchemeStatus.OnSite, null, SchemeStatus.Dropped },
        { SchemeStatus.OnHold, SchemeStatus.Appraisal, SchemeStatus.Appraisal },
        { SchemeStatus.OnHold, SchemeStatus.Planning, SchemeStatus.Planning },
        { SchemeStatus.OnHold, SchemeStatus.OnSite, SchemeStatus.OnSite },
        { SchemeStatus.OnHold, SchemeStatus.Appraisal, SchemeStatus.Dropped },
        { SchemeStatus.OnHold, SchemeStatus.Planning, SchemeStatus.Dropped },
        { SchemeStatus.OnHold, SchemeStatus.OnSite, SchemeStatus.Dropped },
    };

    [Theory]
    [MemberData(nameof(Allowed))]
    public void Allowed_moves_are_accepted_and_listed(SchemeStatus from, SchemeStatus? onHoldFrom, SchemeStatus to)
    {
        SchemeStatusMachine.AllowedTransitions(from, onHoldFrom).ShouldContain(to);
        Should.NotThrow(() => SchemeStatusMachine.EnsureCanMove(from, onHoldFrom, to, SomeHomes));
    }

    [Fact]
    public void Every_other_move_is_refused_and_not_listed()
    {
        HashSet<(SchemeStatus, SchemeStatus?, SchemeStatus)> allowed = Allowed.Select(row => ((SchemeStatus)row[0], (SchemeStatus?)row[1], (SchemeStatus)row[2])).ToHashSet();
        SchemeStatus?[] onHoldFroms = [null, SchemeStatus.Appraisal, SchemeStatus.Planning, SchemeStatus.OnSite];
        Int32 refused = 0;

        foreach (SchemeStatus from in SchemeStatusExtensions.All)
        {
            foreach (SchemeStatus? onHoldFrom in from == SchemeStatus.OnHold ? onHoldFroms[1..] : [null])
            {
                foreach (SchemeStatus to in SchemeStatusExtensions.All)
                {
                    if (allowed.Contains((from, onHoldFrom, to)))
                    {
                        continue;
                    }

                    SchemeStatusMachine.AllowedTransitions(from, onHoldFrom).ShouldNotContain(to);
                    Should.Throw<InvalidTransitionException>(() => SchemeStatusMachine.EnsureCanMove(from, onHoldFrom, to, SomeHomes))
                        .Code.ShouldBe("INVALID_TRANSITION");
                    refused++;
                }
            }
        }

        // 5 other statuses x 6 targets, less 11 allowed; On hold from 3 statuses x 6 targets, less 6 allowed.
        refused.ShouldBe((5 * 6) - 11 + (3 * 6) - 6);
    }

    [Theory]
    [InlineData(SchemeStatus.Complete)]
    [InlineData(SchemeStatus.Dropped)]
    public void Final_statuses_allow_no_moves(SchemeStatus status)
    {
        SchemeStatusMachine.AllowedTransitions(status, null).ShouldBeEmpty();
    }

    [Fact]
    public void Skipping_a_stage_is_refused()
    {
        Should.Throw<InvalidTransitionException>(() =>
            SchemeStatusMachine.EnsureCanMove(SchemeStatus.Appraisal, null, SchemeStatus.OnSite, SomeHomes));
    }

    [Fact]
    public void Complete_needs_at_least_one_home_but_is_still_offered()
    {
        SchemeStatusMachine.AllowedTransitions(SchemeStatus.OnSite, null).ShouldContain(SchemeStatus.Complete);

        Should.Throw<NoHomesException>(() => SchemeStatusMachine.EnsureCanMove(SchemeStatus.OnSite, null, SchemeStatus.Complete, 0))
            .Code.ShouldBe("NO_HOMES");
        SchemeStatusMachine.EnsureCanMove(SchemeStatus.OnSite, null, SchemeStatus.Complete, 1).ShouldBeNull();
    }

    [Fact]
    public void Going_on_hold_remembers_where_from_and_resuming_or_dropping_clears_it()
    {
        SchemeStatusMachine.EnsureCanMove(SchemeStatus.Planning, null, SchemeStatus.OnHold, 0).ShouldBe(SchemeStatus.Planning);
        SchemeStatusMachine.EnsureCanMove(SchemeStatus.OnHold, SchemeStatus.Planning, SchemeStatus.Planning, 0).ShouldBeNull();
        SchemeStatusMachine.EnsureCanMove(SchemeStatus.OnHold, SchemeStatus.Planning, SchemeStatus.Dropped, 0).ShouldBeNull();
    }

    [Fact]
    public void On_hold_resumes_only_to_the_status_it_came_from()
    {
        SchemeStatusMachine.AllowedTransitions(SchemeStatus.OnHold, SchemeStatus.OnSite).ShouldBe([SchemeStatus.OnSite, SchemeStatus.Dropped]);
        Should.Throw<InvalidTransitionException>(() =>
            SchemeStatusMachine.EnsureCanMove(SchemeStatus.OnHold, SchemeStatus.OnSite, SchemeStatus.Planning, SomeHomes));
    }
}
