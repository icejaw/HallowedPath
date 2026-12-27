namespace HallowedPath;

// An offer is local to the current scene. Only the first accepted exit can commit it.
internal sealed class TrialRoute
{
    internal const string Quagmire = "mire";
    internal const string Caverns = "fungal";
    internal const string Basilica = "sanctum";

    internal bool Spent { get; private set; }
    internal bool Armed { get; private set; }
    internal string? NextPortal { get; private set; }
    internal string? Offer { get; private set; }
    internal string? Pending { get; private set; }
    internal bool Departing { get; private set; }

    private string? testBranch;

    internal static bool IsBranch(string? name) => name is Quagmire or Caverns;
    internal static bool IsHallowedStage(string? name) => IsBranch(name) || name == Basilica;

    // Only the host debug commands set this. Direct travel represents a
    // committed Stage 2 portal exit without firing trial or reward events.
    internal bool PrepareBranchTest(string branch, bool direct)
    {
        if (Spent || testBranch != null || !IsBranch(branch)) return false;
        if (direct)
        {
            Spent = true;
            Pending = branch;
        }
        else testBranch = branch;
        return true;
    }

    internal bool Arm()
    {
        if (Spent) return false;
        Spent = Armed = true;
        return true;
    }

    internal void CompleteTrial(bool chooseCaverns)
    {
        if (!Armed) return;
        Armed = false;
        Offer = testBranch ?? (chooseCaverns ? Caverns : Quagmire);
        testBranch = null;
    }

    internal string? TakePortalRequest()
    {
        if (NextPortal == null || Departing) return null;
        Offer = NextPortal;
        NextPortal = null;
        return Offer;
    }

    internal void Depart(bool usedRitualPortal, string? target)
    {
        if (Departing || Offer == null) return;
        Departing = true;
        if (usedRitualPortal && target == Offer) Pending = Offer;
        Offer = null;
    }

    internal void Arrive(string scene, int cleared)
    {
        if (cleared != 1) testBranch = null;
        NextPortal = Pending == scene ? (cleared, scene) switch
        {
            (2, Quagmire or Caverns) => Basilica,
            (3, Basilica) => BossRoute.Threshold,
            _ => null
        } : null;
        Pending = Offer = null;
        Armed = Departing = false;
    }
}
