namespace HallowedPath;

// Tracks one excursion. Never write loop counters or re-roll the run's chosen destination.
internal sealed class BossRoute
{
    internal const string Threshold = "champrush";
    internal const string Lucidity = "ultima";
    internal const string SolusWeb = "solusweb";
    internal const string Meadow = "skymeadow";
    internal const string Hatchery = "helminthroost";

    internal enum Phase { Outside, Entering, Harvester, Choice, Providence, Reward }
    internal Phase Current { get; private set; }
    internal string? Destination { get; private set; }

    private bool viaSolus;
    internal bool HarvesterDefeated { get; set; }
    internal bool ProvidenceDefeated { get; set; }

    // Boss history survives both ordinary scene changes and loops.
    internal void ResetRun()
    {
        Reset();
        HarvesterDefeated = ProvidenceDefeated = false;
    }

    internal string? ShortcutTarget(string scene) => scene switch
    {
        Hatchery when !ProvidenceDefeated => Lucidity,
        SolusWeb when !HarvesterDefeated => Threshold,
        _ => null
    };

    internal bool DepartSolus(string? next)
    {
        if (Current != Phase.Outside || HarvesterDefeated || string.IsNullOrEmpty(next) ||
            next is Threshold or Lucidity or SolusWeb) return false;

        // Solus Web is an intermission. Preserve the normal exit even when
        // another route brought the team here with a different clear count.
        viaSolus = true;
        Destination = next;
        Current = Phase.Entering;
        return true;
    }

    internal void Reset()
    {
        viaSolus = false;
        Current = Phase.Outside;
        Destination = null;
    }

    internal static bool IsStageFive(string? scene) => scene is Meadow or Hatchery;

    internal bool BazaarOpen => !HarvesterDefeated && !ProvidenceDefeated;

    internal bool DepartStageFour(int cleared, string? target, string? next, bool fromBazaar = false)
    {
        // The Blue Portal already counted Stage 4 when the party entered the Bazaar.
        if (Current != Phase.Outside || cleared != (fromBazaar ? 4 : 3) ||
            (fromBazaar && !BazaarOpen) || target != Threshold || !IsStageFive(next))
            return false;

        Destination = next;
        Current = Phase.Entering;
        return true;
    }

    internal void Arrive(string scene, int cleared, string? next)
    {
        if ((cleared == 4 || viaSolus) && scene == Threshold && (Current == Phase.Outside || Current == Phase.Entering))
        {
            // Some exits bypass onBeginExit. In that case use the preserved vanilla roll.
            Destination ??= next;
            if (viaSolus || IsStageFive(Destination))
            {
                Current = Phase.Harvester;
                return;
            }
        }
        if ((cleared == 4 || viaSolus) && scene == Lucidity && Current == Phase.Choice)
        {
            Current = Phase.Providence;
            return;
        }
        Reset();
    }

    internal bool FinishHarvester()
    {
        if (Current != Phase.Harvester) return false;
        Current = Phase.Choice;
        return true;
    }

    internal bool FinishProvidence()
    {
        if (Current != Phase.Providence) return false;
        Current = Phase.Reward;
        return true;
    }
}
