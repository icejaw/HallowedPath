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
        foreach (string branch in new[] { Quagmire, Caverns })
        {
            var skip = new TrialRoute();
            check(skip.PrepareBranchTest(branch, true) && skip.Pending == branch && skip.Spent && !skip.Armed,
                  "Stage 3 skip commits just the chosen route");
            check(!skip.PrepareBranchTest(branch, false) && !skip.Arm(), "skip grants no second trial");
            skip.Arrive(branch, 2);
            check(skip.TakePortalRequest() == Basilica && skip.TakePortalRequest() == null, "one Basilica offer after skip");
            skip.Depart(true, Basilica);
            skip.Arrive(Basilica, 3);
            check(skip.TakePortalRequest() == BossRoute.Threshold, "normal route after skip");

            foreach (bool takePortal in new[] { false, true })
            {
                var forced = new TrialRoute();
                check(forced.PrepareBranchTest(branch, false) && !forced.Spent && forced.Pending == null,
                      "forcing the roll leaves the trial optional");
                forced.Arrive("goolake", 1);
                check(forced.Arm(), "trial still required");
                forced.CompleteTrial(branch != Caverns);
                check(forced.Offer == branch, "forced branch overrides opposite random roll");
                forced.Depart(takePortal, takePortal ? branch : "frozenwall");
                forced.Arrive(takePortal ? branch : "frozenwall", 2);
                check(forced.TakePortalRequest() == (takePortal ? Basilica : null), "only portal continues forced route");
            }
        }
        foreach (var invalid in new[] { "", Basilica, "goolake", BossRoute.Threshold })
        {
            var route = new TrialRoute();
            check(!route.PrepareBranchTest(invalid, true) && !route.PrepareBranchTest(invalid, false) &&
                  !route.Spent && route.Pending == null, "invalid test branch leaves the trial untouched");
        }
        check(IsHallowedStage(Quagmire) && IsHallowedStage(Caverns) && IsHallowedStage(Basilica) &&
              !IsHallowedStage("goolake") && !IsHallowedStage(BossRoute.Meadow), "ordinary stage filter");
    }
}
