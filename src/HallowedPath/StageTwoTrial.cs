using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using RoR2;
using UnityEngine.Networking;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using TrialCharged = EntityStates.TeleporterCatastrophe.DLC4.Teleporter.ChargedState;

namespace HallowedPath;

public sealed partial class Plugin
{
    private const string RitualCardKey = "RoR2/DLC4/iscChampRushPortal.asset";
    private AsyncOperationHandle<InteractableSpawnCard> ritualHandle;
    private bool trialInstalled;
    private bool trialEnabled;
    private TrialRoute trial = new();
    private TeleporterInteraction? trialTeleporter;
    private SceneExitController? ritualPortal;

    private void InstallTrial()
    {
        // Every hook is inert unless the entire set installs and the run is supported.
        try
        {
            Patch(typeof(TrialCharged), nameof(TrialCharged.OnEnter), nameof(KeepChargedTeleporter), transpiler: true);
            Patch(typeof(DLC4CatastropheProvider), nameof(DLC4CatastropheProvider.TrySpawnShrineCatastrophe), nameof(PlaceShrine));
            Patch(typeof(ShrineCatastropheBehavior), nameof(ShrineCatastropheBehavior.ActivateMajorCatastrophe),
                nameof(OnShrineActivated), postfix: true);
            Patch(typeof(DLC4CatastropheProvider), nameof(DLC4CatastropheProvider.SpawnLesserCatastrophesServer),
                nameof(AllowLesserCatastrophes));
            Patch(typeof(Run), nameof(Run.PickNextStageScene), nameof(FilterOrdinaryStages));
            Patch(typeof(BazaarController), "SetUpSeerStations", nameof(FilterSeers), transpiler: true);
            Patch(typeof(SceneExitController), nameof(SceneExitController.Begin), nameof(AllowExit));
            InstallInteractableFilter();
            Patch(typeof(DLC4ProgressionController), "TrySpawnWake", nameof(AllowWake));
            Patch(typeof(DLC4ProgressionController), "TrySpawnWake", nameof(EnsureBranchWake), postfix: true);
            Patch(typeof(WakeController), nameof(WakeController.AddPeaceFlowers), nameof(AdvanceWake), postfix: true);
            Patch(typeof(Language), nameof(Language.GetLocalizedStringByToken), nameof(DescribePeaceFlower), postfix: true);
            Patch(typeof(InstantiatePrefabBehavior), nameof(InstantiatePrefabBehavior.Start), nameof(HideRitualGong));
            Patch(typeof(InstantiatePrefabBehavior), nameof(InstantiatePrefabBehavior.InstantiatePrefab), nameof(HideRitualGong));
            trialInstalled = true;
            Logger.LogInfo("Stage 2 trial hooks installed.");
            InstallDescentVisuals();
        }
        catch (Exception ex)
        {
            Logger.LogError($"Stage 2 trial unavailable. Keeping vanilla shrine behavior. {ex}");
        }
    }

    // The base belongs to the scene on each peer. The networked gong can be
    // spawned at Start or later by a scene event, even on an inactive spawner.
    private static bool HideRitualGong(InstantiatePrefabBehavior __instance)
    {
        if (instance is not { trialEnabled: true } || !__instance.prefab ||
            !__instance.prefab.GetComponent<TrialGongInteraction>()) return true;

        __instance.gameObject.SetActive(false);
        return false;
    }

    private const string ReliquaryCard = "iscHollowChest";
    private bool interactableFilterInstalled;

    private void InstallInteractableFilter()
    {
        if (interactableFilterInstalled) return;
        Patch(typeof(DirectorCard), nameof(DirectorCard.IsAvailable), nameof(FilterInteractables), postfix: true);
        interactableFilterInstalled = true;
    }

    // IsAvailable resolves lazy spawn cards before the director sums weights.
    private static void FilterInteractables(DirectorCard __instance, ref bool __result)
    {
        if (!__result || __instance.spawnCard is not InteractableSpawnCard card || !card) return;

        if (instance is { trialEnabled: true } && card.name is "iscShrineCompulsion" or "iscShrineCompulsionRare")
            __result = false;
        else if (card.name == ReliquaryCard && HexFree)
        {
            var book = DLC4Content.KeyItems.CursedBook;
            var run = Run.instance;
            __result = book && run.IsKeyItemAvailable(book.keyItemIndex) && run.availablePageTierDropList.Count > 0;
        }
    }

    // With Compulsion retired the Reliquary is the last card in its category.
    // Scale its final weight after normalization. Don't mutate shared cards.
    private static void ScaleReliquaryWeight(DirectorCard card, ref float weight)
    {
        if (!HostTrial || card.spawnCard is not InteractableSpawnCard spawn || !spawn ||
            spawn.name != ReliquaryCard) return;

        var scene = SceneCatalog.GetSceneDefForCurrentScene();
        if (scene && !IsHallowedScene(scene)) weight /= 3f;
    }

    private static bool IsHallowedScene(SceneDef scene) =>
        scene.requiredExpansion == DLC4Content.DLC4 || TrialRoute.IsHallowedStage(scene.cachedName);

    // Skip the native roll before it consumes RNG or updates the loop's Wake state.
    private static bool AllowWake()
    {
        if (!HostTrial) return true;
        var scene = SceneCatalog.GetSceneDefForCurrentScene();
        return scene && IsHallowedScene(scene);
    }

    // Keep any native spawn. The fallback is exclusive to the two Stage 3 branches.
    private static void EnsureBranchWake(DLC4ProgressionController __instance, SceneDirector director,
        ref bool ___hasWakeSpawned, ref int ___lastSpawnedWakeLoopIndex)
    {
        if (!HostTrial || !director || !director.teleporterSpawnCard) return;
        var run = Run.instance;
        var scene = SceneCatalog.GetSceneDefForCurrentScene();
        if (!run || run.stageClearCountInCurrentLoop != 2 || !scene || !TrialRoute.IsBranch(scene.cachedName)) return;

        var plugin = instance!;
        if (WakeController.instance)
        {
            if (plugin.trace) plugin.Logger.LogInfo($"The Wake already present. scene={scene.cachedName}");
            return;
        }

        try
        {
            var points = WakeSpawnPoint.readOnlyInstancesList;
            var core = DirectorCore.instance;
            var card = __instance.wakeSpawnCard;
            if (!core || !card || points.Count == 0 || !points[0])
            {
                plugin.Logger.LogWarning($"Cannot place The Wake in {scene.cachedName}. Missing director, card or spawn point.");
                return;
            }

            // The altar selects and synchronizes its final location in Start.
            // Use a map marker for initial placement so a failed random node
            // search cannot prevent the event. Leave activation to the player.
            var rule = new DirectorPlacementRule
            {
                placementMode = DirectorPlacementRule.PlacementMode.Direct,
                position = points[0].transform.position
            };
            if (!core.TrySpawnObject(new DirectorSpawnRequest(card, rule, __instance.rng)))
            {
                plugin.Logger.LogWarning($"The Wake failed to spawn in {scene.cachedName}.");
                return;
            }
            ___hasWakeSpawned = true;
            ___lastSpawnedWakeLoopIndex = run.loopClearCount;
            if (plugin.trace) plugin.Logger.LogInfo($"Placed The Wake. scene={scene.cachedName}");
        }
        catch (Exception ex)
        {
            plugin.Logger.LogWarning($"Could not place The Wake in {scene.cachedName}. {ex}");
        }
    }

    private const int SecondsPerFlower = 10;

    // AddPeaceFlowers records the accepted count after the conduit applies its donation limit.
    private static void AdvanceWake(WakeController __instance, int count, HoldoutZoneController ___holdoutZoneController)
    {
        if (!HostTrial || count <= 0 || __instance.missionStatus != WakeController.MissionStatus.InProgress) return;
        var zone = ___holdoutZoneController;
        if (!zone || !zone.isActiveAndEnabled || zone.isFullyCharged || !(zone.currentChargeRateServer > 0f)) return;

        // RaiseCharge takes an absolute target and leaves the final tick to the normal success path.
        float before = zone.charge;
        zone.RaiseCharge(before + zone.currentChargeRateServer * SecondsPerFlower * count);
        if (instance!.trace)
            instance.Logger.LogInfo($"Wake donation. flowers={count} charge={before:F4}->{zone.charge:F4}");
    }

    private static void DescribePeaceFlower(Language __instance, string token, ref string __result)
    {
        if (token is not ("ITEM_HELPWAKE_PICKUP" or "ITEM_HELPWAKE_DESC" or "INSPECT_HELPWAKE_DESCRIPTION") ||
            __instance.name != "en" || instance is not { trialEnabled: true }) return;

        if (token == "INSPECT_HELPWAKE_DESCRIPTION")
            __result = "Deposit a Peace Flower at a Soul Conduit to heal it and damage nearby enemies.";
        __result += $" Each deposited flower advances The Wake by <style=cIsUtility>{SecondsPerFlower} seconds</style>.";
    }

    private void ResetTrial()
    {
        ReleaseRitualCard();
        trialEnabled = false;
        trial = new TrialRoute();
        trialTeleporter = null;
        ritualPortal = null;
    }

    private void TrialArrival(SceneDef scene, int cleared)
    {
        trial.Arrive(scene.cachedName, cleared);
        trialTeleporter = null;
        ritualPortal = null;
        if (trial.NextPortal == null) ReleaseRitualCard();
        else if (trace) Logger.LogInfo($"Hallowed path entered. scene={scene.cachedName} nextPortal={trial.NextPortal}");
    }

    internal static bool PrepareBranchTest(string branch, bool direct)
    {
        if (!HostTrial || !instance!.trial.PrepareBranchTest(branch, direct)) return false;
        if (direct) instance.RetainRitualCard();
        return true;
    }

    private void RetainRitualCard()
    {
        try { ritualHandle = Addressables.LoadAssetAsync<InteractableSpawnCard>(RitualCardKey); }
        catch (Exception ex) { Logger.LogWarning($"Could not retain the Ritual Portal card. {ex}"); }
    }

    private void ReleaseRitualCard()
    {
        if (ritualHandle.IsValid()) Addressables.Release(ritualHandle);
        ritualHandle = default;
    }

    private static bool IsStageTwo()
    {
        var run = Run.instance;
        var scene = SceneCatalog.GetSceneDefForCurrentScene();
        return run && run.stageClearCountInCurrentLoop == 1 && scene && scene.sceneType == SceneType.Stage &&
               scene.stageOrder == 2 && !scene.preventStageAdvanceCounter;
    }

    internal static bool HostTrial => NetworkServer.active && instance is { active: true, trialEnabled: true };

    private static bool PlaceShrine(DLC4CatastropheProvider __instance, SceneDirector director, Xoroshiro128Plus rng)
    {
        if (!HostTrial) return true;
        // This is the normal teleporter placement callback. Keep the native eligibility
        // and duplicate checks, but replace the Page threshold with stage eligibility.
        var plugin = instance!;
        if (!IsStageTwo() || plugin.trial.Spent || !director || !director.teleporterSpawnCard ||
            !director.teleporterInstance || !__instance.IsShrineCatastropheValid() ||
            InstanceTracker.Any<ShrineCatastropheBehavior>()) return false;

        var card = __instance.majorCatastropheSpawner;
        var core = DirectorCore.instance;
        if (!card || !core || rng == null)
        {
            plugin.Logger.LogWarning("Shrine placement unavailable. Leaving the normal teleporter intact.");
            return false;
        }

        var placement = new DirectorPlacementRule { placementMode = DirectorPlacementRule.PlacementMode.Random };
        var shrine = core.TrySpawnObject(new DirectorSpawnRequest(card, placement, rng));
        if (!shrine) plugin.Logger.LogWarning("Stage 2 shrine placement failed. Use the normal teleporter.");
        else if (plugin.trace) plugin.Logger.LogInfo($"Shrine of Descent placed at {shrine.transform.position}.");
        return false;
    }

    private static void OnShrineActivated()
    {
        if (!HostTrial || !IsStageTwo()) return;
        var plugin = instance!;
        var tp = TeleporterInteraction.instance;
        var dlc = DLC4ProgressionController.instance;
        if (!tp || !tp.isIdle || !dlc || !dlc.catastropheProvider ||
            !dlc.catastropheProvider.WillTriggerMajorCatastrophe() || !plugin.trial.Arm()) return;

        plugin.trialTeleporter = tp;
        plugin.RetainRitualCard();
        // Use the same per-player pickups and book deduplication as a completed Wake quest.
        var book = DLC4Content.KeyItems.CursedBook;
        bool rewards = book && Run.instance.IsKeyItemAvailable(book.keyItemIndex) && dlc.pagePickupDropTable;
        if (rewards) dlc.RewardAllPlayersPages(TeamIndex.Player);
        if (plugin.trace) plugin.Logger.LogInfo($"Stage 2 trial armed. Page rewards={rewards}");
    }

    // The shrine's major trial uses a separate teleporter state.
    private static bool AllowLesserCatastrophes() => !HostTrial;

    // Filter a local copy before the normal roll, preserving the game's weights and RNG.
    // A custom pool with no alternative still needs a usable destination.
    private static void FilterOrdinaryStages(ref WeightedSelection<SceneDef> choices)
    {
        if (!HostTrial || choices.Count == 0) return;
        var ordinary = new WeightedSelection<SceneDef>(choices.Count);
        for (int i = 0; i < choices.Count; i++)
        {
            var choice = choices.GetChoice(i);
            if (choice.value && !TrialRoute.IsHallowedStage(choice.value.cachedName)) ordinary.AddChoice(choice);
        }
        if (ordinary.Count > 0 && ordinary.Count < choices.Count) choices = ordinary;
    }

    // Read the extra exclusion only during Seer selection. Leave shared SceneDefs alone.
    private static IEnumerable<CodeInstruction> FilterSeers(IEnumerable<CodeInstruction> instructions)
    {
        var field = AccessTools.DeclaredField(typeof(SceneDef), nameof(SceneDef.filterOutOfBazaar));
        int matches = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Ldfld && instruction.operand is System.Reflection.FieldInfo f && f == field)
            {
                matches++;
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.DeclaredMethod(typeof(Plugin), nameof(HideFromSeers));
            }
            yield return instruction;
        }
        if (matches != 1) throw new InvalidOperationException("Unknown Bazaar Seer selection.");
    }

    private static bool HideFromSeers(SceneDef scene) =>
        scene.filterOutOfBazaar || (HostTrial && TrialRoute.IsHallowedStage(scene.cachedName));

    private bool IsTrialTeleporter()
    {
        var tp = TeleporterInteraction.instance;
        if (!tp || !IsStageTwo()) return false;
        if (NetworkServer.active) return trialTeleporter == tp && trial.Spent;
        // Clients receive the provider's synchronized major-event flag, not the host's route object.
        var dlc = DLC4ProgressionController.instance;
        return dlc && dlc.catastropheProvider && dlc.catastropheProvider.HasSpawnedMajorCatastrophe;
    }

    // The DLC state already supports a functional teleporter on Conduit Canyon.
    // Extend that one branch after the vanilla charge callback and karma award.
    private static IEnumerable<CodeInstruction> KeepChargedTeleporter(IEnumerable<CodeInstruction> instructions)
    {
        var field = AccessTools.DeclaredField(typeof(TrialCharged), "isConduitCanyon");
        int matches = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Stfld && instruction.operand is System.Reflection.FieldInfo f && f == field)
            {
                matches++;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(Plugin), nameof(UseNormalCharge)));
            }
            yield return instruction;
        }
        if (matches != 1) throw new InvalidOperationException("Unknown DLC4 charged teleporter state.");
    }

    private static bool UseNormalCharge(bool conduit) =>
        conduit || (instance is { trialEnabled: true } plugin && plugin.IsTrialTeleporter());

    private void CompleteTrial()
    {
        if (!trial.Armed) return;
        // The spawn callback precedes vanilla's champrush assignment. The overcharge
        // exit callback runs after it and before the portal can be used.
        trial.CompleteTrial(PortalRng().nextBool);
        BindRitualPortal(SceneCatalog.GetSceneDefFromSceneName(trial.Offer));
    }

    private static Xoroshiro128Plus PortalRng() =>
        new(Run.instance.seed ^ (ulong)Run.instance.stageClearCount ^ 0x48414C4CUL);

    private void OnTeleporterCharged(TeleporterInteraction tp)
    {
        if (!HostTrial || !tp || tp != TeleporterInteraction.instance) return;
        // Stage 2 already spawns its portal in OverchargingState. Later stages only
        // offer another portal after arriving via the preceding Ritual Portal.
        var request = trial.TakePortalRequest();
        if (request == null) return;

        var run = Run.instance;
        var target = SceneCatalog.GetSceneDefFromSceneName(request);
        var card = ritualHandle.IsValid() && ritualHandle.Status == AsyncOperationStatus.Succeeded
            ? ritualHandle.Result : null;
        if (!card || !DirectorCore.instance || !target || !run.CanPickStage(target) ||
            (request == BossRoute.Threshold && StageFive(run, run.nextStageScene) == null))
        {
            PortalUnavailable();
            return;
        }

        var rule = new DirectorPlacementRule
        {
            placementMode = DirectorPlacementRule.PlacementMode.Approximate,
            position = tp.transform.position, minDistance = 10f, maxDistance = 40f
        };
        var spawned = DirectorCore.instance.TrySpawnObject(new DirectorSpawnRequest(card, rule, PortalRng()));
        if (spawned)
        {
            ritualPortal = spawned.GetComponentInChildren<SceneExitController>(true);
            if (!ritualPortal) NetworkServer.Destroy(spawned);
        }
        // OverchargingState already announces the Stage 2 portal. Only
        // announce the later portals that we spawn ourselves.
        if (BindRitualPortal(target))
            Chat.SendBroadcastChat(new Chat.SimpleChatMessage { baseToken = "PORTAL_CHAMP_RUSH_SPAWN" });
    }

    private bool BindRitualPortal(SceneDef target)
    {
        var run = Run.instance;
        if (!ritualPortal || !target || !run.CanPickStage(target))
        {
            if (ritualPortal) NetworkServer.Destroy(ritualPortal!.gameObject);
            PortalUnavailable();
            return false;
        }
        ritualPortal!.useRunNextStageScene = false;
        ritualPortal.isAlternatePath = false;
        ritualPortal.destinationScene = target;
        ritualPortal.doNotIncrementStageNumber = false;
        if (trace) Logger.LogInfo($"Choice ready. teleporter={SceneName(run.nextStageScene)} ritual={trial.Offer}");
        return true;
    }

    private void PortalUnavailable()
    {
        Logger.LogWarning($"Ritual Portal to {trial.Offer} unavailable. The normal teleporter remains charged.");
    }

    // Guard before Begin registers stage-count modifiers or starts a second preload.
    private static bool AllowExit() => !HostTrial || !instance!.trial.Departing;
}
