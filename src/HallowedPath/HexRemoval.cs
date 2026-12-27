using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using EntityStates.Missions.ProvidenceBossEncounter;
using HarmonyLib;
using RoR2;
using RoR2.Achievements;
using RoR2.Items;

namespace HallowedPath;

public sealed partial class Plugin
{
    private bool hexHooksInstalled;
    private Run? hexFreeRun;
    private readonly HashSet<BasePerSurvivorClearGameHexesAchievement> hexChallenges = new();

    private static bool HexFree => instance is { hexFreeRun: { } run } && ReferenceEquals(run, Run.instance);

    private void InstallHexRemoval()
    {
        // Hooks stay inert if any target is unavailable. Never change shared item or tier definitions.
        try
        {
            Patch(typeof(ChampRushMissionController), nameof(ChampRushMissionController.TryGiveHexes), nameof(AllowHexEvent));
            Patch(typeof(ChampRushMissionController), "SpawnCauldrons", nameof(AllowHexEvent));
            Patch(typeof(DLC4ProgressionController), "HandleTeleporterCompleted", nameof(AllowHexEvent));
            Patch(typeof(DLC4ProgressionController), "HandleTeleporterBeginCharging", nameof(AllowHexEvent));
            Patch(typeof(BasicPickupDropTable), "GenerateWeightedSelection", nameof(FillReliquary), postfix: true);

            // Direct grants bypass the run's drop tables. The ItemDef overloads delegate to these methods.
            foreach (var name in new[] { nameof(Inventory.GiveItemPermanent), nameof(Inventory.GiveItemRented),
                         nameof(Inventory.GiveItemTemp), nameof(Inventory.GiveItemChanneled) })
            {
                var countType = name == nameof(Inventory.GiveItemTemp) ? typeof(float) : typeof(int);
                Patch(typeof(Inventory), name, nameof(AllowItemGrant), parameters: new[] { typeof(ItemIndex), countType });
            }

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
        hexChallenges.Clear();
    }

    // Run.Start builds its drop tables before onRunStartGlobal. Filter the per-run mask
    // immediately after rule application, including when a peer receives a new rule book.
    private void OnRulesApplied(Run run, RuleBook rules)
    {
        if (!hexHooksInstalled || instance != this) return;
        hexFreeRun = null;
        if (!DLC4Content.DLC4 || !run.IsExpansionEnabled(DLC4Content.DLC4) || !SupportedRun(run)) return;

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

    private static bool AllowItemGrant(ItemIndex itemIndex) => !HexFree || !IsHex(itemIndex);
    private static bool AllowHexEvent() => !HexFree;

    // This free chest normally rolls only Hexes. Preserve the original opening, drop
    // count and RNG. Supply a usable pool only if no other mod already supplied one.
    private static void FillReliquary(BasicPickupDropTable __instance, Run run,
        WeightedSelection<UniquePickup> ___selector)
    {
        if (!HexFree || ___selector.Count != 0 || __instance.hexWeight <= 0f ||
            __instance.name != "dtHollowChest") return;
        AddEligible(run.availableTier2DropList);
        if (___selector.Count == 0) AddEligible(run.availableTier1DropList);

        void AddEligible(List<PickupIndex> pool)
        {
            foreach (var pickup in pool)
                if (__instance.PassesFilter(pickup)) ___selector.AddChoice(new UniquePickup(pickup), 1f);
        }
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
            "HOLLOWCHEST_DESCRIPTION" => "Contains a random uncommon item. Free.",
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
