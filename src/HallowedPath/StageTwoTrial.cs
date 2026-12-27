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
            void Patch(Type type, string name, string hook, bool postfix = false, bool transpiler = false)
            {
                var target = AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.Name, name);
                var patch = new HarmonyMethod(AccessTools.DeclaredMethod(typeof(Plugin), hook));
                patches!.Patch(target, prefix: !postfix && !transpiler ? patch : null,
                    postfix: postfix ? patch : null, transpiler: transpiler ? patch : null);
            }

            Patch(typeof(TrialCharged), nameof(TrialCharged.OnEnter), nameof(KeepChargedTeleporter), transpiler: true);
            Patch(typeof(DLC4CatastropheProvider), nameof(DLC4CatastropheProvider.TrySpawnShrineCatastrophe), nameof(PlaceShrine));
            Patch(typeof(ShrineCatastropheBehavior), nameof(ShrineCatastropheBehavior.ActivateMajorCatastrophe),
                nameof(OnShrineActivated), postfix: true);
            Patch(typeof(DLC4CatastropheProvider), "HandleLesserCatastrophesServer", nameof(AllowLesserCatastrophes));
            Patch(typeof(Run), nameof(Run.PickNextStageScene), nameof(FilterOrdinaryStages));
            Patch(typeof(BazaarController), "SetUpSeerStations", nameof(FilterSeers), transpiler: true);
            Patch(typeof(SceneExitController), nameof(SceneExitController.Begin), nameof(AllowExit));
            trialInstalled = true;
            Logger.LogInfo("Stage 2 trial hooks installed.");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Stage 2 trial unavailable. Keeping vanilla shrine behavior. {ex}");
        }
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

    private static bool HostTrial => NetworkServer.active && instance is { active: true, trialEnabled: true };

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
        // Retain the same native portal across the next two scene loads.
        try { plugin.ritualHandle = Addressables.LoadAssetAsync<InteractableSpawnCard>(RitualCardKey); }
        catch (Exception ex) { plugin.Logger.LogWarning($"Could not retain the Ritual Portal card. {ex}"); }
        // Use the same per-player pickups and book deduplication as a completed Wake quest.
        var book = DLC4Content.KeyItems.CursedBook;
        bool rewards = book && Run.instance.IsKeyItemAvailable(book.keyItemIndex) && dlc.pagePickupDropTable;
        if (rewards) dlc.RewardAllPlayersPages(TeamIndex.Player);
        if (plugin.trace) plugin.Logger.LogInfo($"Stage 2 trial armed. Page rewards={rewards}");
    }

    private static bool AllowLesserCatastrophes() =>
        !HostTrial || !instance!.trial.Spent || instance.trial.NextPortal != null;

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
        BindRitualPortal(target);
    }

    private void BindRitualPortal(SceneDef target)
    {
        var run = Run.instance;
        if (!ritualPortal || !target || !run.CanPickStage(target))
        {
            if (ritualPortal) NetworkServer.Destroy(ritualPortal!.gameObject);
            PortalUnavailable();
            return;
        }
        ritualPortal!.useRunNextStageScene = false;
        ritualPortal.isAlternatePath = false;
        ritualPortal.destinationScene = target;
        ritualPortal.doNotIncrementStageNumber = false;
        if (trace) Logger.LogInfo($"Choice ready. teleporter={SceneName(run.nextStageScene)} ritual={trial.Offer}");
        Chat.SendBroadcastChat(new Chat.SimpleChatMessage
        {
            baseToken = "The teleporter is charged. Take the Ritual Portal to follow the Hallowed path."
        });
    }

    private void PortalUnavailable()
    {
        Logger.LogWarning($"Ritual Portal to {trial.Offer} unavailable. The normal teleporter remains charged.");
        Chat.SendBroadcastChat(new Chat.SimpleChatMessage { baseToken = "Use the charged teleporter to continue." });
    }

    // Guard before Begin registers stage-count modifiers or starts a second preload.
    private static bool AllowExit() => !HostTrial || !instance!.trial.Departing;
}
