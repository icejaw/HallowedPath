using HallowedPath;
using static HallowedPath.TrialRoute;

internal static class TrialRouteTests
{
    public static void Run(Action<bool, string> check)
    {
        foreach (string branch in new[] { Quagmire, Caverns })
        foreach (string stageFive in new[] { BossRoute.Meadow, BossRoute.Hatchery })
        foreach (int leaveAt in new[] { 2, 3, 4, 5 })
        {
            var r = new TrialRoute();
            void Expect(bool ok, string label) => check(ok, $"{branch} to {stageFive}, leave at {leaveAt}: {label}");
            r.Arrive("goolake", 1);
            r.CompleteTrial(true);
            Expect(r.Offer == null && r.TakePortalRequest() == null, "no portal without trial");
            Expect(r.Arm() && !r.Arm(), "one activation and one reward");
            r.CompleteTrial(branch == Caverns);
            r.CompleteTrial(branch != Caverns);
            Expect(r.Offer == branch && r.TakePortalRequest() == null, "preserve original roll and native portal");

            foreach (var (stage, ordinary, ritual) in new[]
                     { (2, "frozenwall", branch), (3, "dampcavesimple", Basilica), (4, stageFive, BossRoute.Threshold) })
            {
                if (stage > 2)
                {
                    Expect(r.TakePortalRequest() == ritual, $"stage {stage} offers the next step");
                    Expect(r.TakePortalRequest() == null, "ignore duplicate charge");
                }
                bool usePortal = stage != leaveAt;
                string selected = usePortal ? ritual : ordinary;
                r.Depart(usePortal, selected);
                r.Depart(!usePortal, usePortal ? ordinary : ritual);
                Expect(r.Departing && r.Pending == (usePortal ? ritual : null), "first choice wins");
                r.Arrive(selected, stage);
                Expect(!r.Departing && !r.Arm(), "new exits are enabled, trial stays spent");
                if (!usePortal)
                {
                    Expect(r.TakePortalRequest() == null, "ordinary teleporter ends branch");
                    break;
                }
                if (stage == 4)
                {
                    var boss = new BossRoute();
                    Expect(boss.DepartStageFour(3, selected, stageFive), "Basilica portal preserves Stage 5");
                    boss.Arrive(selected, 4, null);
                    Expect(boss.Current == BossRoute.Phase.Harvester && boss.Destination == stageFive &&
                           r.TakePortalRequest() == null, "boss route takes over");
                }
            }
        }

        foreach (var (portal, destination, arrival, cleared) in new[]
                 { (false, "bazaar", "bazaar", 2), (false, Quagmire, Quagmire, 2),
                   (true, Caverns, Caverns, 2), (true, Quagmire, "bazaar", 2), (true, Quagmire, Quagmire, 3) })
        {
            var r = new TrialRoute();
            r.Arm();
            r.CompleteTrial(false);
            r.Depart(portal, destination);
            r.Arrive(arrival, cleared);
            check(r.TakePortalRequest() == null && r.Spent && r.Pending == null, "no stale portal after unexpected exit");
        }
        check(IsHallowedStage(Quagmire) && IsHallowedStage(Caverns) && IsHallowedStage(Basilica) &&
              !IsHallowedStage("goolake") && !IsHallowedStage(BossRoute.Meadow), "ordinary stage filter");
    }
}
