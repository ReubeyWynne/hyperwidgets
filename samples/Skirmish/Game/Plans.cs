using System.Collections.Immutable;

namespace Skirmish.Game;

/// <summary>
/// Where a war plan stands. A plan starts as proposed, can be scheduled for a launch time, launches every pledged
/// march at once, and resolves when the last of its marches has fought. The author can cancel it before it launches.
/// </summary>
public enum PlanState { Proposed, Scheduled, Launched, Resolved, Cancelled }

/// <summary>One town's promise to send a share of its army when the plan launches.</summary>
public sealed record PledgeView(int TownId, string Name, int Percent, long Troops, bool IsBot);

/// <summary>A war plan as pages see it.</summary>
public sealed record PlanView(
    int Id, Alliance Alliance, int AuthorId, string AuthorName, int TargetId, string TargetName, Alliance TargetAlliance,
    PlanState State, long CreatedMs, long? LaunchAtMs, ImmutableArray<PledgeView> Pledges, int Won, int Lost, long Kills, long Losses)
{
    public string Key => $"plan-{Id}";

    public long PledgedTroops => Pledges.Sum(p => p.Troops);

    public bool IsOpen => State is PlanState.Proposed or PlanState.Scheduled;

    public PledgeView? PledgeOf(int townId) => Pledges.FirstOrDefault(p => p.TownId == townId);

    // What a town may do with this plan. The page shows a control only when its action is allowed, and the
    // commands in World check the same rules again.

    public bool CanPledge(TownView town) => IsOpen && town.Alliance == Alliance && town.Home > 0;

    public bool CanWithdraw(TownView town) => IsOpen && town.Id != AuthorId && PledgeOf(town.Id) is not null;

    public bool CanSchedule(TownView town) => State == PlanState.Proposed && town.Id == AuthorId;

    public bool CanLaunch(TownView town) => IsOpen && town.Id == AuthorId && Pledges.Length > 0;

    public bool CanCancel(TownView town) => IsOpen && town.Id == AuthorId;
}

public sealed partial class World
{
    /// <summary>An alliance can run this many open plans at once.</summary>
    public const int OpenPlansPerAlliance = 4;

    private sealed class Plan
    {
        public required int Id;
        public required Alliance Alliance;
        public required Town Author;
        public required Town Target;
        public required long CreatedMs;
        public PlanState State;
        public long? LaunchAtMs;
        public readonly Dictionary<Town, int> Pledges = [];
        public readonly HashSet<int> Marches = [];
        public int Won, Lost;
        public long Kills, Losses;

        public bool IsOpen() => State.IsOpen();
    }

    private readonly List<Plan> plans = [];

    public enum PlanResult { Done, NotAllowed, Unknown }

    /// <summary>Whether a town may propose a plan against a target. The town card shows the button only when it may.</summary>
    public static bool CanPropose(TownView own, TownView target, Snapshot s) =>
        own.Alliance != target.Alliance
        && s.Plans.Count(p => p.Alliance == own.Alliance && p.IsOpen) < OpenPlansPerAlliance
        && !s.Plans.Any(p => p.Alliance == own.Alliance && p.IsOpen && p.TargetId == target.Id);

    /// <summary>Proposes a plan against a town of another alliance. The author pledges half of their army.</summary>
    public PlanResult Propose(Player player, int targetId, out int planId)
    {
        lock (gate)
        {
            planId = 0;
            var author = TownOf(player);
            if (towns.FirstOrDefault(t => t.Id == targetId) is not { } target) return PlanResult.Unknown;
            if (!Proposable(author, target)) return PlanResult.NotAllowed;
            planId = AddPlan(author, target).Id;
            Commit();
            return PlanResult.Done;
        }
    }

    public PlanResult Pledge(Player player, int planId, int percent) => Act(player, planId, (plan, town) =>
    {
        if (!plan.IsOpen() || town.Alliance != plan.Alliance || town.Troops.Total == 0) return false;
        plan.Pledges[town] = Math.Clamp(percent, 10, 100);
        return true;
    });

    public PlanResult Withdraw(Player player, int planId) => Act(player, planId, (plan, town) =>
        plan.IsOpen() && town != plan.Author && plan.Pledges.Remove(town));

    public PlanResult Schedule(Player player, int planId, int seconds) => Act(player, planId, (plan, town) =>
    {
        if (plan.State != PlanState.Proposed || town != plan.Author) return false;
        plan.State = PlanState.Scheduled;
        plan.LaunchAtMs = NowMs + Math.Clamp(seconds, 10, 600) * 1000L;
        return true;
    });

    public PlanResult LaunchPlan(Player player, int planId) => Act(player, planId, (plan, town) =>
    {
        if (!plan.IsOpen() || town != plan.Author || plan.Pledges.Count == 0) return false;
        Launch(plan, NowMs);
        return true;
    });

    public PlanResult Cancel(Player player, int planId) => Act(player, planId, (plan, town) =>
    {
        if (!plan.IsOpen() || town != plan.Author) return false;
        plan.State = PlanState.Cancelled;
        return true;
    });

    private PlanResult Act(Player player, int planId, Func<Plan, Town, bool> action)
    {
        lock (gate)
        {
            if (plans.FirstOrDefault(p => p.Id == planId) is not { } plan) return PlanResult.Unknown;
            if (!action(plan, TownOf(player))) return PlanResult.NotAllowed;
            Commit();
            return PlanResult.Done;
        }
    }

    private Town TownOf(Player player) => towns.First(t => t.Id == player.TownId);

    private bool Proposable(Town author, Town target) =>
        author.Alliance != target.Alliance
        && plans.Count(p => p.Alliance == author.Alliance && p.IsOpen()) < OpenPlansPerAlliance
        && !plans.Any(p => p.Alliance == author.Alliance && p.IsOpen() && p.Target == target);

    private Plan AddPlan(Town author, Town target)
    {
        var plan = new Plan { Id = nextId++, Alliance = author.Alliance, Author = author, Target = target, CreatedMs = NowMs };
        plan.Pledges[author] = 50;
        plans.Insert(0, plan);
        // Keep the closed plans that pages can still show, and drop the oldest.
        var closed = plans.Where(p => !p.IsOpen() && p.State != PlanState.Launched).Skip(30).ToList();
        foreach (var old in closed) plans.Remove(old);
        return plan;
    }

    /// <summary>Sends every pledged march at once. A town that has no troops at home by now sends nothing.</summary>
    private void Launch(Plan plan, long now)
    {
        foreach (var (town, percent) in plan.Pledges)
            if (Launch(town, plan.Target.Id, percent, plan) == SendResult.Sent)
                plan.Marches.Add(marches[^1].Id);
        plan.State = plan.Marches.Count == 0 ? PlanState.Resolved : PlanState.Launched;
        plan.LaunchAtMs = now;
    }

    /// <summary>Launches the plans whose time has come and resolves the ones whose marches have all fought.</summary>
    private bool TickPlans(long now)
    {
        var changed = false;
        foreach (var plan in plans)
        {
            if (plan.State == PlanState.Scheduled && plan.LaunchAtMs <= now)
            {
                Launch(plan, now);
                changed = true;
            }
            else if (plan.State == PlanState.Launched && plan.Won + plan.Lost >= plan.Marches.Count)
            {
                plan.State = PlanState.Resolved;
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>Records a battle that one of the plan's marches fought.</summary>
    private void Record(Plan plan, bool won, long kills, long losses)
    {
        if (won) plan.Won++; else plan.Lost++;
        plan.Kills += kills;
        plan.Losses += losses;
    }

    /// <summary>
    /// Bots take part in plans: now and then one proposes a plan against a nearby rival, bots pledge to their
    /// alliance's open plans, and a bot that wrote a plan schedules it once it has two pledges.
    /// </summary>
    private bool MovePlanBots()
    {
        var changed = false;
        foreach (var plan in plans.Where(p => p.IsOpen()))
        {
            var helper = towns.FirstOrDefault(t => t.IsBot && t.Alliance == plan.Alliance && !plan.Pledges.ContainsKey(t)
                && t.Troops.Total > t.Garrison.Total * 0.6 && Math.Abs(t.X - plan.Target.X) + Math.Abs(t.Y - plan.Target.Y) <= 24);
            if (helper is not null && random.NextDouble() < 0.25)
            {
                plan.Pledges[helper] = 30 + 10 * random.Next(5);
                changed = true;
            }
            if (plan.State == PlanState.Proposed && plan.Author.IsBot && plan.Pledges.Count >= 2)
            {
                plan.State = PlanState.Scheduled;
                plan.LaunchAtMs = NowMs + (15 + random.Next(30)) * 1000L;
                changed = true;
            }
        }
        if (random.NextDouble() < 0.06)
        {
            var author = towns.Where(t => t.IsBot).OrderBy(_ => random.Next()).First();
            var target = towns.Where(t => t.Alliance != author.Alliance && Math.Abs(t.X - author.X) + Math.Abs(t.Y - author.Y) <= 18)
                .OrderBy(_ => random.Next()).FirstOrDefault();
            // Bots leave room for players: they propose only while their alliance has fewer than two open plans.
            if (target is not null && Proposable(author, target) && plans.Count(p => p.Alliance == author.Alliance && p.IsOpen()) < 2)
            {
                AddPlan(author, target);
                changed = true;
            }
        }
        return changed;
    }

    private ImmutableArray<PlanView> PlanViews() => [.. plans.Select(p => new PlanView(
        p.Id, p.Alliance, p.Author.Id, p.Author.Name, p.Target.Id, p.Target.Name, p.Target.Alliance, p.State, p.CreatedMs, p.LaunchAtMs,
        [.. p.Pledges.Select(kv => new PledgeView(kv.Key.Id, kv.Key.Name, kv.Value, kv.Key.Troops.Times(kv.Value / 100.0).Total, kv.Key.IsBot))
            .OrderByDescending(v => v.Troops)],
        p.Won, p.Lost, p.Kills, p.Losses))];
}

internal static class PlanStates
{
    public static bool IsOpen(this PlanState state) => state is PlanState.Proposed or PlanState.Scheduled;
}
