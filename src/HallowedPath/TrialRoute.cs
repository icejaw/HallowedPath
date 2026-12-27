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

    internal static bool IsHallowedStage(string? name) => name is Quagmire or Caverns or Basilica;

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
        Offer = chooseCaverns ? Caverns : Quagmire;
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
