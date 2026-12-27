using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using Items = RoR2.RoR2Content.Items;

[assembly: HG.Reflection.SearchableAttribute.OptIn]

namespace HallowedPath;

internal static class ThresholdCommand
{
    private const string Usage = "hp_threshold [meadow|hatchery] — host only, from a fresh Stage 1. " +
                                 "Give all players a test build and enter Soulbound Threshold.";

    // A local command. Never forward a client's request to the host.
    [ConCommand(commandName = "hp_threshold", flags = ConVarFlags.None, helpText = Usage)]
    private static void Skip(ConCommandArgs args)
    {
        if (!NetworkServer.active || (args.sender && args.sender.localUser == null))
        {
            Debug.Log("Only the local host can run hp_threshold.");
            return;
        }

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
            Debug.Log(Usage);
            return;
        }

        var run = Run.instance;
        var stage = Stage.instance;
        var teams = TeamManager.instance;
        if (!Plugin.BossExitsActive || !run || !teams || run.isGameOverServer)
        {
            Debug.Log("Start a normal-order Classic or Eclipse run with Hallowed Concepts and BossExits enabled.");
            return;
        }
        if (!stage || !stage.sceneDef || stage.sceneDef.sceneType != SceneType.Stage ||
            stage.sceneDef.stageOrder != 1 || stage.sceneDef.preventStageAdvanceCounter ||
            run.stageClearCount != 0 || stage.completed || !stage.stageAdvanceTime.isPositiveInfinity ||
            SceneExitController.isRunning || !TeleporterInteraction.instance || !TeleporterInteraction.instance.isIdle)
        {
            Debug.Log("Use hp_threshold on Stage 1 before starting the teleporter or leaving the stage.");
            return;
        }

        var threshold = SceneCatalog.GetSceneDefFromSceneName(BossRoute.Threshold);
        var next = SceneCatalog.GetSceneDefFromSceneName(destination);
        if (!threshold || !run.CanPickStage(threshold) || !next || !run.CanPickStage(next))
        {
            Debug.Log("The requested scenes are unavailable. Helminth Hatchery requires Seekers of the Storm.");
            return;
        }

        var inventories = new List<Inventory>();
        foreach (var player in PlayerCharacterMasterController.instances)
        {
            if (!player || !player.isConnected) continue;
            var master = player.master;
            if (!master || !master.inventory || !master.GetBody())
            {
                Debug.Log("Wait for all players to spawn before running hp_threshold.");
                return;
            }
            inventories.Add(master.inventory);
        }
        if (inventories.Count == 0)
        {
            Debug.Log("Wait for a player to spawn before running hp_threshold.");
            return;
        }

        // AdvanceStage counts the departure from Stage 1 as the fourth clear.
        // The hidden realm has no teleporter to reroll the saved Stage 5 scene.
        run.NetworkstageClearCount = 3;
        run.nextStageScene = next;
        run.SetRunStopwatch(25 * 60);
        teams.SetTeamLevel(TeamIndex.Player, 16);
        foreach (var inventory in inventories) GiveBuild(inventory);
        stage.BeginAdvanceStage(threshold);
        Debug.Log($"HallowedPath test: entering Soulbound Threshold, return={destination}, players={inventories.Count}.");
    }

    private static void GiveBuild(Inventory inventory)
    {
        void Give(ItemDef item, int count = 1) => inventory.GiveItemPermanent(item, count);

        // 25 common, 10 uncommon, 1 legendary. Keep equipment and survivor-specific items.
        Give(Items.Syringe, 3);
        Give(Items.CritGlasses, 4);
        Give(Items.Hoof, 3);
        Give(Items.SprintBonus, 2);
        Give(Items.Bear, 2);
        Give(Items.ArmorPlate, 2);
        Give(Items.Medkit, 2);
        Give(Items.Crowbar, 2);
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
