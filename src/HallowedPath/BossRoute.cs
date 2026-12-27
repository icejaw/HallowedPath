namespace HallowedPath;

// Tracks one excursion. Never write loop counters or re-roll the run's chosen destination.
internal sealed class BossRoute
{
    internal const string Threshold = "champrush";
    internal const string Lucidity = "ultima";
    internal const string Meadow = "skymeadow";
    internal const string Hatchery = "helminthroost";

    internal enum Phase { Outside, Entering, Harvester, Choice, Providence, Reward }
    internal Phase Current { get; private set; }
    internal string? Destination { get; private set; }

    internal void Reset()
    {
        Current = Phase.Outside;
        Destination = null;
    }

    internal static bool IsStageFive(string? scene) => scene is Meadow or Hatchery;

    internal bool DepartStageFour(int cleared, string? target, string? next)
    {
        if (Current != Phase.Outside || cleared != 3 || target != Threshold || !IsStageFive(next))
            return false;

        Destination = next;
        Current = Phase.Entering;
        return true;
    }

    internal void Arrive(string scene, int cleared, string? next)
    {
        if (cleared == 4 && scene == Threshold && (Current == Phase.Outside || Current == Phase.Entering))
        {
            // Some exits bypass onBeginExit. In that case use the preserved vanilla roll.
            Destination ??= next;
            if (IsStageFive(Destination))
            {
                Current = Phase.Harvester;
                return;
            }
        }
        if (cleared == 4 && scene == Lucidity && Current == Phase.Choice)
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
