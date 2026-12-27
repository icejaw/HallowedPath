using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using EntityStates.Missions.ProvidenceBossEncounter;
using HarmonyLib;
using RoR2;
using RoR2.Achievements;
using RoR2.Items;
using UnityEngine;
using UnityEngine.Networking;

namespace HallowedPath;

public sealed partial class Plugin
{
    private bool hexHooksInstalled;
    private Run? hexFreeRun;
    private ChampRushMissionController? rewardedHarvester;
    private readonly HashSet<BasePerSurvivorClearGameHexesAchievement> hexChallenges = new();

    private static bool HexFree => instance is { hexFreeRun: { } run } && ReferenceEquals(run, Run.instance);

    private bool grantGuardsInstalled;

    private void InstallGrantGuards()
    {
        if (grantGuardsInstalled) return;
        // Direct grants bypass the run's drop tables. The ItemDef overloads delegate to these methods.
        foreach (var name in new[] { nameof(Inventory.GiveItemPermanent), nameof(Inventory.GiveItemRented),
                     nameof(Inventory.GiveItemTemp), nameof(Inventory.GiveItemChanneled) })
        {
            var countType = name == nameof(Inventory.GiveItemTemp) ? typeof(float) : typeof(int);
            Patch(typeof(Inventory), name, nameof(AllowItemGrant), parameters: new[] { typeof(ItemIndex), countType });
        }
        grantGuardsInstalled = true;
    }

    private void InstallHexRemoval()
    {
        // Hooks stay inert if any target is unavailable. Never change shared item or tier definitions.
        try
        {
            Patch(typeof(ChampRushMissionController), nameof(ChampRushMissionController.TryGiveHexes), nameof(AllowHexEvent));
            Patch(typeof(ChampRushMissionController), "SpawnCauldrons", nameof(ReplaceHarvesterShrine));
            Patch(typeof(DLC4ProgressionController), "HandleTeleporterCompleted", nameof(AllowHexEvent));
            Patch(typeof(DLC4ProgressionController), "HandleTeleporterBeginCharging", nameof(AllowHexEvent));
            Patch(typeof(BasicPickupDropTable), "GenerateWeightedSelection", nameof(FillReliquary), postfix: true);

            InstallInteractableFilter();
            InstallGrantGuards();

            foreach (var name in new[] { nameof(CursedBookBodyBehavior.CanUpgradePickup),
                         nameof(CursedBookBodyBehavior.GetUpgradePickupTier), nameof(CursedBookBodyBehavior.AttemptUpgrade) })
                Patch(typeof(CursedBookBodyBehavior), name, nameof(UseAlchemyTier), transpiler: true);

            var challenge = typeof(BasePerSurvivorClearGameHexesAchievement);
            Patch(challenge, "OnBodyRequirementMet", nameof(TrackHexChallenge), postfix: true);
            Patch(challenge, "OnBodyRequirementBroken", nameof(UntrackHexChallenge));
            Patch(challenge, "OnClientGameOverGlobal", nameof(AllowHexEvent));
            Patch(typeof(BossDeath), nameof(BossDeath.OnEnter), nameof(CompleteHexChallenges), postfix: true);
            Patch(typeof(Language), nameof(Language.GetLocalizedStringByToken), nameof(ReplaceHexText), postfix: true);
            hexHooksInstalled = true;
            Logger.LogInfo("Hex removal hooks installed.");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Could not install Hex removal. Keeping vanilla Hex behavior. {ex}");
        }
    }

    private void ResetHexRemoval()
    {
        hexFreeRun = null;
        rewardedHarvester = null;
        hexChallenges.Clear();
    }

    // Run.Start builds its drop tables before onRunStartGlobal. Filter the per-run mask
    // immediately after rule application, including when a peer receives a new rule book.
    private void OnRulesApplied(Run run, RuleBook rules)
    {
        if (instance != this) return;
        hexFreeRun = shortcutRun = null;
        if (!DLC4Content.DLC4 || !run.IsExpansionEnabled(DLC4Content.DLC4) || !SupportedRun(run)) return;

        if (shortcutsInstalled)
        {
            shortcutRun = run;
            foreach (var page in new[] { DLC4Content.Items.PageDie, DLC4Content.Items.PageDieConsumed,
                         DLC4Content.Items.PageDieCooldown })
                if (page) run.availableItems.Remove(page.itemIndex);
        }

        if (!hexHooksInstalled) return;
        int removed = 0;
        for (int i = 0; i < ItemCatalog.itemCount; i++)
        {
            var index = (ItemIndex)i;
            if (IsHex(index) && run.availableItems.Remove(index)) removed++;
        }
        hexFreeRun = run;
        if (trace) Logger.LogInfo($"Removed {removed} Hex items from the run's available items.");
    }

    private static bool IsHex(ItemIndex index)
    {
        var item = ItemCatalog.GetItemDef(index);
        return item && item.tier == ItemTier.Hex;
    }

    private static bool AllowItemGrant(ItemIndex itemIndex) =>
        (!HexFree || !IsHex(itemIndex)) && (!ShortcutsActive || !IsReincarnation(ItemCatalog.GetItemDef(itemIndex)));
    private static bool AllowHexEvent() => !HexFree;

    // CompleteReaperFight calls this before opening the exits. Reuse the actual
    // shrine marker, independent of the boss's death position or the door state.
    private static bool ReplaceHarvesterShrine(ChampRushMissionController __instance, Transform ___cauldronSpawnPoint)
    {
        if (!HexFree) return true;
        var plugin = instance!;
        if (!NetworkServer.active || !__instance.reaperSpawned ||
            ReferenceEquals(plugin.rewardedHarvester, __instance)) return false;

        try
        {
            var run = Run.instance;
            int count = run.participatingPlayerCount;
            var pool = run.availableCursedTierDropList; // Hallowed items, separate from the Hex tier.
            var marker = ___cauldronSpawnPoint && ___cauldronSpawnPoint.childCount > 0
                ? ___cauldronSpawnPoint.GetChild(0) : null;
            if (count <= 0 || pool.Count == 0 || !marker)
            {
                plugin.Logger.LogWarning($"Harvester reward unavailable. players={count} pool={pool.Count} marker={marker}");
                return false;
            }

            var origin = marker!.position + Vector3.up * 1.5f;
            var rng = new Xoroshiro128Plus(run.bossRewardRng.nextUlong);
            // Claim this encounter before spawning any networked pickups. A later
            // visit has its own mission controller and can award another set.
            plugin.rewardedHarvester = __instance;
            for (int i = 0; i < count; i++)
            {
                var pickup = rng.NextElementUniform(pool);
                var velocity = Vector3.up * 6f;
                if (count > 1)
                    velocity += Quaternion.AngleAxis(i * 360f / count, Vector3.up) * Vector3.forward * 2.5f;
                PickupDropletController.CreatePickupDroplet(new UniquePickup(pickup), origin, velocity,
                    isDuplicated: false, isRecycled: false);
                if (plugin.trace) plugin.Logger.LogInfo($"Harvester reward {i + 1}/{count} pickup={pickup} origin={origin}");
            }
        }
        catch (Exception ex)
        {
            // A pickup failure must not abort the rest of CompleteReaperFight.
            plugin.Logger.LogError($"Harvester reward failed. Continuing to the exits. {ex}");
        }
        return false;
    }

    // This free chest normally rolls only Hexes. Preserve the original opening, drop
    // count and RNG. Supply a usable pool only if no other mod already supplied one.
    private static void FillReliquary(BasicPickupDropTable __instance, Run run,
        WeightedSelection<UniquePickup> ___selector)
    {
        if (!HexFree || ___selector.Count != 0 || __instance.hexWeight <= 0f ||
            __instance.name != "dtHollowChest") return;
        // Use the same filtered Page pool as ordinary Page drops. Run rules
        // have already removed Reincarnation when BossShortcuts is enabled.
        foreach (var pickup in run.availablePageTierDropList)
            if (__instance.PassesFilter(pickup)) ___selector.AddChoice(new UniquePickup(pickup), 1f);
    }

    // The spell reads previousTier separately for targeting, preview and the actual
    // selection. Preserve its rental checks, tag weighting and extra-copy logic.
    private static IEnumerable<CodeInstruction> UseAlchemyTier(IEnumerable<CodeInstruction> instructions)
    {
        var previous = AccessTools.DeclaredField(typeof(ItemTierDef), nameof(ItemTierDef.previousTier));
        var replacement = AccessTools.DeclaredMethod(typeof(Plugin), nameof(AlchemyTier));
        int matches = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Ldfld && instruction.operand is FieldInfo field && field == previous)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
                matches++;
            }
            yield return instruction;
        }
        if (matches == 0) throw new MissingFieldException("Dark Alchemy no longer reads previousTier.");
    }

    private static ItemTierDef AlchemyTier(ItemTierDef source)
    {
        if (HexFree && source.tier == ItemTier.Cursed)
            return ItemTierCatalog.GetItemTierDef(ItemTier.Boss).previousTier;
        return source.previousTier;
    }

    // Use each local achievement's own survivor requirement and the replicated boss
    // death state. The server-only boss event alone would miss remote players.
    private static void TrackHexChallenge(BasePerSurvivorClearGameHexesAchievement __instance)
    {
        if (HexFree) instance!.hexChallenges.Add(__instance);
    }

    private static void UntrackHexChallenge(BasePerSurvivorClearGameHexesAchievement __instance) =>
        instance?.hexChallenges.Remove(__instance);

    private static void CompleteHexChallenges()
    {
        if (!HexFree || SceneCatalog.GetSceneDefForCurrentScene()?.cachedName != BossRoute.Lucidity) return;
        foreach (var challenge in instance!.hexChallenges) challenge.Grant();
    }

    private static void ReplaceHexText(Language __instance, string token, ref string __result)
    {
        var replacement = token switch
        {
            "HOLLOWCHEST_DESCRIPTION" => "Contains a random Page for N'Tormat. Free.",
            "ACHIEVEMENT_TOOLBOTCLEARGAMEHEXES_DESCRIPTION" => "As MUL-T, defeat Echo of Providence.",
            "ACHIEVEMENT_MERCCLEARGAMEHEXES_DESCRIPTION" => "As Mercenary, defeat Echo of Providence.",
            "ACHIEVEMENT_LOADERCLEARGAMEHEXES_DESCRIPTION" => "As Loader, defeat Echo of Providence.",
            "ACHIEVEMENT_RAILGUNNERCLEARGAMEHEXES_DESCRIPTION" => "As Railgunner, defeat Echo of Providence.",
            "ACHIEVEMENT_VOIDSURVIVORCLEARGAMEHEXES_DESCRIPTION" => "As Void Fiend, defeat Echo of Providence.",
            "ACHIEVEMENT_FALSESONCLEARGAMEHEXES_DESCRIPTION" => "As False Son, defeat Echo of Providence.",
            "ACHIEVEMENT_CLEARGAMEHEXES_DESCRIPTION" => "Defeat Echo of Providence.",
            _ => null
        };
        if (replacement != null && instance is { hexHooksInstalled: true } && __instance.name == "en" &&
            (!Run.instance || HexFree)) __result = replacement;
    }
}
