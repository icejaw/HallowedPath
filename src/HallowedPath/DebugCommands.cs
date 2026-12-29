using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using Items = RoR2.RoR2Content.Items;

[assembly: HG.Reflection.SearchableAttribute.OptIn]

namespace HallowedPath;

internal static class DebugCommands
{
    private const string ThresholdUsage = "hp_threshold [meadow|hatchery] — host only, from a fresh Stage 1. " +
                                          "Give all players a test build and enter Soulbound Threshold.";

    private const string StageTwoUsage = "hp_stage2 [quagmire|caverns] — host only, from a fresh Stage 1. " +
                                         "Enter Stage 2 and optionally choose its Ritual Portal destination.";

    private const string BazaarUsage = "hp_bazaar — host only, from a fresh Stage 1. " +
                                       "Enter the Bazaar Between Time after two clears to test the gong.";

    private const string StageThreeUsage = "hp_stage3 <quagmire|caverns> — host only, from a fresh Stage 1. " +
                                           "Enter the chosen Hallowed stage with a Stage 3 build.";

    private const string HatcheryUsage = "hp_hatchery — host only, from a fresh Stage 1. " +
                                         "Give all players a test build and enter Helminth Hatchery.";

    private const string SolusUsage = "hp_solus [meadow|hatchery] — host only, from a fresh Stage 1. " +
                                      "Give all players a test build and enter Neural Sanctum to fight Solus Heart.";

    // Local commands only. Never forward a client's request to the host.
    [ConCommand(commandName = "hp_stage2", flags = ConVarFlags.None, helpText = StageTwoUsage)]
    private static void SkipToStageTwo(ConCommandArgs args)
    {
        if (!CanSkip(args, "hp_stage2", out var run, out var stage, out _)) return;
        if (!Plugin.HostTrial)
        {
            Debug.Log("Enable StageTwoTrial and restart before using hp_stage2.");
            return;
        }

        // The Stage 1 teleporter already rolled this destination. Let the game
        // count its departure and populate Stage 2, including normal shrine placement.
        var next = run.nextStageScene;
        if (!next || next.sceneType != SceneType.Stage || next.stageOrder != 2 ||
            next.preventStageAdvanceCounter || !run.CanPickStage(next))
        {
            Debug.Log("No eligible Stage 2 destination is ready. Wait for Stage 1 to finish loading.");
            return;
        }

        if (args.Count > 0 && !PrepareBranch(args, run, false, out _)) return;
        stage.BeginAdvanceStage(next);
        Debug.Log($"HallowedPath test: entering Stage 2, scene={next.cachedName}.");
    }

    [ConCommand(commandName = "hp_bazaar", flags = ConVarFlags.None, helpText = BazaarUsage)]
    private static void SkipToBazaar(ConCommandArgs args)
    {
        if (!CanSkip(args, "hp_bazaar", out var run, out var stage, out _)) return;
        if (args.Count != 0)
        {
            Debug.Log(BazaarUsage);
            return;
        }
        if (!Plugin.HostTrial)
        {
            Debug.Log("Enable StageTwoTrial and restart before using hp_bazaar.");
            return;
        }

        var bazaar = SceneCatalog.GetSceneDefFromSceneName(TrialRoute.Bazaar);
        var stageTwo = run.nextStageScene;
        if (!bazaar || !run.CanPickStage(bazaar) || !stageTwo || stageTwo.stageOrder != 2)
        {
            Debug.Log("Bazaar or Stage 2 destination unavailable. Wait for Stage 1 to finish loading.");
            return;
        }

        // The Bazaar exit and Seers use the next stage saved by the skipped teleporter.
        var choices = new WeightedSelection<SceneDef>();
        stageTwo.AddDestinationsToWeightedSelection(choices, run.CanPickStage);
        if (choices.Count == 0)
        {
            Debug.Log("No eligible Stage 3 destination for the Bazaar exit.");
            return;
        }
        run.PickNextStageScene(choices);
        var next = run.nextStageScene;
        if (!next || next.sceneType != SceneType.Stage || next.stageOrder != 3 ||
            next.preventStageAdvanceCounter || !run.CanPickStage(next) || TrialRoute.IsHallowedStage(next.cachedName))
        {
            run.nextStageScene = stageTwo;
            Debug.Log("The Bazaar needs an ordinary Stage 3 destination.");
            return;
        }

        // Leaving Stage 1 adds the second clear. Normal Bazaar arrival supplies the gong.
        run.NetworkstageClearCount = 1;
        stage.BeginAdvanceStage(bazaar);
        Debug.Log($"HallowedPath test: entering the Bazaar, regular exit={next.cachedName}.");
    }

    [ConCommand(commandName = "hp_stage3", flags = ConVarFlags.None, helpText = StageThreeUsage)]
    private static void SkipToStageThree(ConCommandArgs args)
    {
        if (!CanSkip(args, "hp_stage3", out var run, out var stage, out var inventories)) return;
        if (!Plugin.HostTrial)
        {
            Debug.Log("Enable StageTwoTrial and restart before using hp_stage3.");
            return;
        }
        if (!PrepareBranch(args, run, true, out var scene)) return;

        // Departing Stage 1 adds the second clear. The destination teleporter
        // rolls ordinary Stage 4 while the trial route offers Lurid Basilica.
        run.NetworkstageClearCount = 1;
        run.SetRunStopwatch(12 * 60);
        TeamManager.instance.SetTeamLevel(TeamIndex.Player, 10);
        foreach (var inventory in inventories) GiveStageThreeBuild(inventory);
        stage.BeginAdvanceStage(scene);
        Debug.Log($"HallowedPath test: entering {scene.cachedName}, players={inventories.Count}.");
    }

    private static bool PrepareBranch(ConCommandArgs args, Run run, bool direct, out SceneDef scene)
    {
        var branch = args.Count == 1 ? args.GetArgString(0).ToLowerInvariant() switch
        {
            "quagmire" => TrialRoute.Quagmire,
            "caverns" => TrialRoute.Caverns,
            _ => null
        } : null;
        if (branch == null)
        {
            scene = null!;
            Debug.Log(direct ? StageThreeUsage : StageTwoUsage);
            return false;
        }
        scene = SceneCatalog.GetSceneDefFromSceneName(branch);
        if (!scene || !run.CanPickStage(scene) || !Plugin.PrepareBranchTest(branch, direct))
        {
            Debug.Log("The requested Hallowed branch is unavailable.");
            return false;
        }
        if (!direct) Debug.Log($"HallowedPath test: Stage 2 Ritual Portal target={branch}.");
        return true;
    }

    [ConCommand(commandName = "hp_threshold", flags = ConVarFlags.None, helpText = ThresholdUsage)]
    private static void SkipToThreshold(ConCommandArgs args) =>
        SkipWithBuild(args, "hp_threshold", BossRoute.Threshold, ThresholdUsage);

    [ConCommand(commandName = "hp_hatchery", flags = ConVarFlags.None, helpText = HatcheryUsage)]
    private static void SkipToHatchery(ConCommandArgs args) =>
        SkipWithBuild(args, "hp_hatchery", BossRoute.Hatchery, HatcheryUsage);

    [ConCommand(commandName = "hp_solus", flags = ConVarFlags.None, helpText = SolusUsage)]
    private static void SkipToSolus(ConCommandArgs args) =>
        SkipWithBuild(args, "hp_solus", BossRoute.SolusWeb, SolusUsage);

    private static void SkipWithBuild(ConCommandArgs args, string command, string target, string usage)
    {
        if (!CanSkip(args, command, out var run, out var stage, out var inventories)) return;
        if (target != BossRoute.Threshold && !Plugin.ShortcutsActive)
        {
            Debug.Log($"Enable BossShortcuts and restart before using {command}.");
            return;
        }

        // The two hidden realms need a saved Stage 5 roll. Hatchery has its
        // own Primordial Teleporter, which chooses its destination on arrival.
        SceneDef? next = null;
        if (target == BossRoute.Hatchery)
        {
            if (args.Count != 0)
            {
                Debug.Log(usage);
                return;
            }
        }
        else
        {
            var destination = args.Count switch
            {
                0 => BossRoute.Meadow,
                1 => args.GetArgString(0).ToLowerInvariant() switch
                {
                    "meadow" => BossRoute.Meadow,
                    "hatchery" => BossRoute.Hatchery,
                    _ => null
                },
                _ => null
            };
            if (destination == null)
            {
                Debug.Log(usage);
                return;
            }
            next = SceneCatalog.GetSceneDefFromSceneName(destination);
            if (!next || !run.CanPickStage(next))
            {
                Debug.Log("Stage 5 destination unavailable. Helminth Hatchery requires Seekers of the Storm.");
                return;
            }
        }

        var scene = SceneCatalog.GetSceneDefFromSceneName(target);
        if (!scene || !run.CanPickStage(scene) || (target == BossRoute.SolusWeb &&
            (!DLC3Content.DLC3 || !run.IsExpansionEnabled(DLC3Content.DLC3))))
        {
            Debug.Log(target switch
            {
                BossRoute.SolusWeb => "Neural Sanctum unavailable. Solus Heart requires Alloyed Collective.",
                BossRoute.Hatchery => "Helminth Hatchery unavailable. Enable Seekers of the Storm.",
                _ => "Soulbound Threshold unavailable."
            });
            return;
        }

        // AdvanceStage counts departure from Stage 1 as the fourth clear.
        run.NetworkstageClearCount = 3;
        if (next) run.nextStageScene = next;
        run.SetRunStopwatch(25 * 60);
        TeamManager.instance.SetTeamLevel(TeamIndex.Player, 16);
        foreach (var inventory in inventories) GiveBuild(inventory);
        stage.BeginAdvanceStage(scene);
        Debug.Log($"HallowedPath test: entering {target}, return={next?.cachedName ?? "normal"}, players={inventories.Count}.");
    }

    private static bool CanSkip(ConCommandArgs args, string command, out Run run, out Stage stage,
        out List<Inventory> inventories)
    {
        run = Run.instance;
        stage = Stage.instance;
        inventories = new List<Inventory>();
        if (!NetworkServer.active || (args.sender && args.sender.localUser == null))
        {
            Debug.Log($"Only the local host can run {command}.");
            return false;
        }

        if (!Plugin.BossExitsActive || !run || !TeamManager.instance || run.isGameOverServer)
        {
            Debug.Log("Start a normal-order Classic or Eclipse run with Hallowed Concepts and BossExits enabled.");
            return false;
        }
        if (!stage || !stage.sceneDef || stage.sceneDef.sceneType != SceneType.Stage ||
            stage.sceneDef.stageOrder != 1 || stage.sceneDef.preventStageAdvanceCounter ||
            run.stageClearCount != 0 || stage.completed || !stage.stageAdvanceTime.isPositiveInfinity ||
            SceneExitController.isRunning || !TeleporterInteraction.instance || !TeleporterInteraction.instance.isIdle)
        {
            Debug.Log($"Use {command} on Stage 1 before starting the teleporter or leaving the stage.");
            return false;
        }

        foreach (var player in PlayerCharacterMasterController.instances)
        {
            if (!player || !player.isConnected) continue;
            var master = player.master;
            if (!master || !master.inventory || !master.GetBody())
            {
                Debug.Log($"Wait for all players to spawn before running {command}.");
                return false;
            }
            inventories.Add(master.inventory);
        }
        if (inventories.Count == 0)
        {
            Debug.Log($"Wait for a player to spawn before running {command}.");
            return false;
        }
        return true;
    }

    private static void GiveStageThreeBuild(Inventory inventory)
    {
        void Give(ItemDef item, int count = 1) => inventory.GiveItemPermanent(item, count);

        // 17 common, 5 uncommon. No simulated Page, book or event rewards.
        Give(Items.Syringe, 2);
        Give(Items.CritGlasses, 2);
        Give(Items.Hoof, 2);
        Give(Items.SprintBonus);
        Give(Items.Bear);
        Give(Items.ArmorPlate);
        Give(Items.Medkit);
        Give(Items.Crowbar, 5);
        Give(Items.StickyBomb);
        Give(Items.NearbyDamageBonus);
        Give(Items.Feather);
        Give(Items.Missile);
        Give(Items.ChainLightning);
        Give(Items.FireRing);
        Give(Items.IceRing);
    }

    private static void GiveBuild(Inventory inventory)
    {
        void Give(ItemDef item, int count = 1) => inventory.GiveItemPermanent(item, count);

        // 35 common, 10 uncommon, 1 legendary. Keep equipment and survivor-specific items.
        Give(Items.Syringe, 3);
        Give(Items.CritGlasses, 4);
        Give(Items.Hoof, 3);
        Give(Items.SprintBonus, 2);
        Give(Items.Bear, 2);
        Give(Items.ArmorPlate, 2);
        Give(Items.Medkit, 2);
        Give(Items.Crowbar, 12);
        Give(Items.StickyBomb, 3);
        Give(Items.NearbyDamageBonus, 2);

        Give(Items.Feather);
        Give(Items.Missile, 2);
        Give(Items.ChainLightning);
        Give(Items.HealOnCrit, 2);
        Give(Items.FireRing);
        Give(Items.IceRing);
        Give(Items.SprintArmor);
        Give(Items.ExplodeOnDeath);

        Give(Items.AlienHead);
    }
}
