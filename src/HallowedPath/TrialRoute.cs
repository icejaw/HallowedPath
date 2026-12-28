namespace HallowedPath;

// An offer is local to the current scene. Only the first accepted exit can commit it.
internal sealed class TrialRoute
{
    internal const string Bazaar = "bazaar";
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
    private string? bluePortalBranch;
    internal bool InBazaar { get; private set; }

    internal void OfferBazaar(int cleared, BossRoute bosses, string? stageFive, bool chooseCaverns)
    {
        if (!InBazaar || !bosses.BazaarOpen || Departing || Offer != null) return;
        Offer = cleared switch
        {
            2 => bluePortalBranch ?? (chooseCaverns ? Caverns : Quagmire),
            3 => Basilica,
            4 when BossRoute.IsStageFive(stageFive) => BossRoute.Threshold,
            _ => null
        };
    }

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
        if (!usedRitualPortal && target == Bazaar && IsBranch(Offer)) bluePortalBranch = Offer;
        if (usedRitualPortal && target == Offer) Pending = Offer;
        // A Seer can select the other Stage 3 branch independently of the gong.
        if (InBazaar && !usedRitualPortal && ((IsBranch(Offer) && IsBranch(target)) ||
            (Offer == Basilica && target == Basilica))) Pending = target;
        Offer = null;
    }

    internal void Arrive(string scene, int cleared)
    {
        InBazaar = scene == Bazaar;
        if (!InBazaar || cleared != 2) bluePortalBranch = null;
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
