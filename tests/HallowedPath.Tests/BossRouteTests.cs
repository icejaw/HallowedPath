using HallowedPath;
using static HallowedPath.BossRoute;

internal static class BossRouteTests
{
    public static void Run(Action<bool, string> check)
    {
        const string Basilica = "sanctum";
        foreach (string selected in new[] { Meadow, Hatchery })
        {
            foreach (bool challengeProvidence in new[] { false, true })
            {
                var r = new BossRoute();
                var scenario = selected + (challengeProvidence ? " via Providence" : " via Mortal Portal");
                void Expect(bool condition, string step) => check(condition, $"{scenario} — {step}");

                Expect(!r.FinishHarvester() && !r.FinishProvidence(), "ignore early events");
                Expect(r.DepartStageFour(3, Threshold, selected), "save Stage 5");
                Expect(!r.DepartStageFour(3, Threshold, Meadow), "no second commitment");
                r.Arrive(Threshold, 4, selected == Meadow ? Hatchery : Meadow);
                Expect(r.Current == Phase.Harvester && r.Destination == selected, "preserve original roll");
                Expect(!r.FinishProvidence(), "unrelated boss event");
                Expect(r.FinishHarvester(), "open door with no book check");
                Expect(!r.FinishHarvester() && r.Current == Phase.Choice, "ignore duplicate Harvester event");
                if (challengeProvidence)
                {
                    r.Arrive(Lucidity, 4, null);
                    Expect(r.Current == Phase.Providence, "enter Lucidity");
                    Expect(r.FinishProvidence(), "unlock Providence exit");
                    Expect(!r.FinishProvidence() && r.Current == Phase.Reward, "no second reward");
                }
                Expect(r.Destination == selected, "same return destination");
                r.Arrive(selected, 4, "moon2");
                Expect(r.Current == Phase.Outside && r.Destination == null, "release control on Stage 5");
            }
        }

        var route = new BossRoute();
        foreach (int cleared in new[] { 0, 1, 2, 3, 5, 6 })
        {
            route.Arrive(Threshold, cleared, Meadow);
            check(!route.FinishHarvester() && route.Destination == null, $"ignore visit after {cleared} clears");
        }
        foreach (var invalid in new[] { null, "moon2", "bazaar", Basilica, "customstage" })
        {
            check(!route.DepartStageFour(3, Threshold, invalid), "reject invalid return scene");
            route.Arrive(Threshold, 4, invalid);
            check(route.Current == Phase.Outside && route.Destination == null, "leave custom routes alone");
        }
        check(!route.DepartStageFour(3, "bazaar", Meadow), "do not redirect other portals");
        check(!route.DepartStageFour(2, Threshold, Meadow), "do not arm on Stage 3");
        route.Arrive(Lucidity, 4, Meadow);
        check(!route.FinishProvidence(), "standalone Providence stays vanilla");
        route.Arrive(Threshold, 4, Hatchery);
        check(route.Current == Phase.Harvester && route.Destination == Hatchery, "preserved roll without exit event");
        route.Arrive(Lucidity, 4, Meadow);
        check(!route.FinishProvidence(), "no Harvester kill");
        route.DepartStageFour(3, Threshold, Meadow);
        route.Arrive(Threshold, 4, null);
        route.FinishHarvester();
        route.Reset();
        route.Arrive(Lucidity, 4, Meadow);
        check(!route.FinishProvidence() && route.Destination == null, "restart clears the pending route");
        route.DepartStageFour(3, Threshold, Hatchery);
        route.Arrive(Threshold, 4, null);
        route.FinishHarvester();
        route.Arrive("bazaar", 4, null);
        check(route.Current == Phase.Outside && route.Destination == null, "unexpected exit clears pending route");

        foreach (bool harvester in new[] { false, true })
        foreach (bool providence in new[] { false, true })
        {
            route.ResetRun();
            route.HarvesterDefeated = harvester;
            route.ProvidenceDefeated = providence;
            for (int loop = 0; loop < 3; loop++)
            {
                route.Arrive("golemplains", 0, null);
                route.Reset();
                check(route.ShortcutTarget(Hatchery) == (providence ? null : Lucidity), "workshop checks Providence only");
                check(route.ShortcutTarget(SolusWeb) == (harvester ? null : Threshold), "Logbook checks Harvester only");
                check(route.ShortcutTarget(Meadow) == null, "no shortcut on ordinary stages");
            }
            route.ResetRun();
            check(route.ShortcutTarget(Hatchery) == Lucidity && route.ShortcutTarget(SolusWeb) == Threshold,
                "new run restores both shortcuts");
            route.Arrive(Lucidity, 0, null);
            check(!route.FinishProvidence() && route.Destination == null, "workshop keeps original final teleporter");
        }

        foreach (var invalid in new[] { null, "", SolusWeb, Threshold, Lucidity })
            check(!route.DepartSolus(invalid), "no circular or missing Solus return");
        foreach (int cleared in new[] { 3, 4, 5 })
        foreach (string next in new[] { Meadow, Hatchery, "golemplains" })
        {
            check(route.DepartSolus(next), "save Solus exit");
            check(!route.DepartSolus(Meadow), "cannot overwrite saved exit");
            route.Arrive(Threshold, cleared, null);
            check(route.FinishHarvester() && route.Destination == next, "return from Harvester to Solus destination");
            route.Arrive(Lucidity, cleared, null);
            check(route.FinishProvidence() && route.Destination == next, "same Solus return after Providence");
            route.Arrive(next, cleared, null);
            check(route.Current == Phase.Outside && route.Destination == null, "end Solus detour");
        }
    }
}
