using System;
using BepInEx;
using EntityStates.Interactables.TrialGong;
using EntityStates.Missions.ProvidenceBossEncounter;
using EntityStates.TeleporterCatastrophe.DLC4.Teleporter;
using HarmonyLib;
using RoR2;
using RoR2.ContentManagement;
using UnityEngine.Networking;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace HallowedPath;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInProcess("Risk of Rain 2.exe")]
public sealed partial class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.icejaw.hallowedpath";
    public const string PluginName = "HallowedPath";
    public const string PluginVersion = "0.15.13";

    private const string PortalKey = "RoR2/DLC4/iscChampRushExitPortal.asset";
    private static Plugin? instance;
    internal static bool BossExitsActive => instance is { active: true };
    private readonly BossRoute route = new();
    private Harmony? patches;
    private bool trace;
    private bool active;
    private SceneDef? returnStage;
    private InteractableSpawnCard? mortalCard;
    private AsyncOperationHandle<InteractableSpawnCard> portalHandle;

    private void Awake()
    {
        // Keep the network sound catalog identical even when peers toggle the trial.
        ContentManager.collectContentPackProviders += CollectGongSounds;
        trace = Config.Bind("Diagnostics", "TraceProgression", true,
            "Log host stage, exit and boss events. Restart after changing this setting.").Value;
        bool enableRoute = Config.Bind("Progression", "BossExits", true,
            "Open the Harvester door and return both paths to Stage 5 after Stage 4. Restart to apply.").Value;
        if (enableRoute)
        {
            try
            {
                patches = new Harmony(PluginGuid);
                var target = AccessTools.DeclaredMethod(typeof(EncounterFinished), nameof(EncounterFinished.OnEnter));
                var prefix = AccessTools.DeclaredMethod(typeof(Plugin), nameof(PrepareProvidenceExit));
                if (target == null || prefix == null)
                    throw new MissingMethodException("Providence exit hook unavailable.");
                patches.Patch(target, prefix: new HarmonyMethod(prefix));
                instance = this;
            }
            catch (Exception ex)
            {
                Logger.LogError($"Could not patch Providence's exit. Keeping vanilla progression. {ex}");
            }
        }

        if (instance == this && Config.Bind("Progression", "StageTwoTrial", true,
                "Enable the Stage 2 trial and optional route, retire Compulsion and Lesser Catastrophes, restrict Ritual Gongs to eligible Bazaar visits, restrict The Wake to Hallowed Concepts stages, let Peace Flowers advance The Wake and reduce Concept Reliquary frequency elsewhere. Restart to apply.").Value)
            InstallTrial();

        if (instance == this && Config.Bind("Progression", "RemoveHexes", true,
                "Remove Hexes, replace Reliquary loot with Pages and use Providence for the six Hex skin challenges. Restart to apply.").Value)
            InstallHexRemoval();

        if (instance == this && Config.Bind("Progression", "BossShortcuts", true,
                "Replace Reincarnation with optional portals in Helminth Hatchery and after Solus Heart. Restart to apply.").Value)
            InstallShortcuts();

        DirectorCardCategorySelection.calcCardWeight += ScaleReliquaryWeight;
        BossGroup.onBossGroupDefeatedServer += OnBossGroupDefeated;
        Run.onRunSetRuleBookGlobal += OnRulesApplied;
        Run.onRunStartGlobal += OnRunStart;
        Run.onRunDestroyGlobal += OnRunEnd;
        TeleporterInteraction.onTeleporterChargedGlobal += OnTeleporterCharged;
        Stage.onServerStageBegin += OnStageBegin;
        Stage.onServerStageComplete += OnStageComplete;
        SceneExitController.onBeginExit += OnExitBegin;
        SpawnCard.onSpawnedServerGlobal += OnSpawned;
        OverchargingState.OverchargingStateChange += OnOvercharge;
        ChampRushMissionController.onRitualCompletedWithReaperServer += OnRitualComplete;
        BossDeath.onProvidenceDefeatedServer += OnProvidenceDefeated;
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded. Boss exits={instance == this}, tracing={trace}.");
    }

    private void Patch(Type type, string name, string hook, bool postfix = false, bool transpiler = false,
        Type[]? parameters = null)
    {
        var target = AccessTools.DeclaredMethod(type, name, parameters) ?? throw new MissingMethodException(type.Name, name);
        var method = AccessTools.DeclaredMethod(typeof(Plugin), hook) ?? throw new MissingMethodException(nameof(Plugin), hook);
        var patch = new HarmonyMethod(method);
        patches!.Patch(target, prefix: !postfix && !transpiler ? patch : null,
            postfix: postfix ? patch : null, transpiler: transpiler ? patch : null);
    }

    private void OnDestroy()
    {
        ContentManager.collectContentPackProviders -= CollectGongSounds;
        DirectorCardCategorySelection.calcCardWeight -= ScaleReliquaryWeight;
        BossGroup.onBossGroupDefeatedServer -= OnBossGroupDefeated;
        Run.onRunSetRuleBookGlobal -= OnRulesApplied;
        Run.onRunStartGlobal -= OnRunStart;
        Run.onRunDestroyGlobal -= OnRunEnd;
        TeleporterInteraction.onTeleporterChargedGlobal -= OnTeleporterCharged;
        Stage.onServerStageBegin -= OnStageBegin;
        Stage.onServerStageComplete -= OnStageComplete;
        SceneExitController.onBeginExit -= OnExitBegin;
        SpawnCard.onSpawnedServerGlobal -= OnSpawned;
        OverchargingState.OverchargingStateChange -= OnOvercharge;
        ChampRushMissionController.onRitualCompletedWithReaperServer -= OnRitualComplete;
        BossDeath.onProvidenceDefeatedServer -= OnProvidenceDefeated;
        ResetTrial();
        ReleaseDescentVisuals();
        ReleaseGongBank();
        ResetHexRemoval();
        ResetShortcutStage();
        shortcutRun = null;
        if (instance == this) instance = null;
        ResetRoute();
        patches?.UnpatchSelf();
    }

    private void ResetRoute(bool newRun = false)
    {
        if (newRun) route.ResetRun();
        else route.Reset();
        returnStage = null;
        mortalCard = null;
        if (portalHandle.IsValid()) Addressables.Release(portalHandle);
        portalHandle = default;
    }

    private static bool SupportedRun(Run run) =>
        (run.GetType() == typeof(Run) || run is EclipseRun) && run.ruleBook.stageOrder == StageOrder.Normal;

    private void OnRunStart(Run run)
    {
        ResetTrial();
        ResetShortcutStage();
        ResetRoute(newRun: true);
        active = false;
        bool dlc = DLC4Content.DLC4 && run.IsExpansionEnabled(DLC4Content.DLC4);
        bool supported = instance == this && dlc && SupportedRun(run);
        trialEnabled = trialInstalled && supported;
        if (!NetworkServer.active) return;
        active = supported;
        if (trace) Logger.LogInfo($"Run started. seed={run.seed} dlc4={dlc} bossExits={active} stageTwoTrial={trialEnabled} removeHexes={HexFree} bossShortcuts={ShortcutsActive}");
    }

    private void OnRunEnd(Run run)
    {
        active = false;
        ResetHexRemoval();
        ResetShortcutStage();
        shortcutRun = null;
        ResetTrial();
        ResetRoute();
        if (trace && NetworkServer.active) Logger.LogInfo("Run ended.");
    }

    private static string? StageFive(Run run, SceneDef? scene) =>
        scene && BossRoute.IsStageFive(scene!.cachedName) && run.CanPickStage(scene) ? scene.cachedName : null;

    private void OnStageBegin(Stage stage)
    {
        ResetShortcutStage();
        TraceStage("entered", stage);
        var run = Run.instance;
        if (!active || !run || !stage || !stage.sceneDef) return;
        if (trialEnabled) TrialArrival(stage, run.stageClearCountInCurrentLoop);
        route.Arrive(stage.sceneDef.cachedName, run.stageClearCountInCurrentLoop, StageFive(run, run.nextStageScene));
        if (route.Current == BossRoute.Phase.Outside)
        {
            ResetRoute();
            return;
        }

        if (route.Current == BossRoute.Phase.Harvester)
        {
            returnStage = SceneCatalog.GetSceneDefFromSceneName(route.Destination);
            if (!returnStage || !run.CanPickStage(returnStage))
            {
                Logger.LogWarning("Cannot resolve the saved return destination. Keeping vanilla progression.");
                ResetRoute();
                return;
            }
            // Keep the Mortal Portal asset alive when the Threshold scene unloads.
            try { portalHandle = Addressables.LoadAssetAsync<InteractableSpawnCard>(PortalKey); }
            catch (Exception ex) { Logger.LogWarning($"Could not retain the Mortal Portal asset. {ex}"); }
        }
        if (trace) Logger.LogInfo($"Boss route={route.Current} return={route.Destination}");
    }

    private void OnStageComplete(Stage stage) => TraceStage("completed", stage);

    private void TraceStage(string action, Stage stage)
    {
        var run = Run.instance;
        if (!trace || !run || !stage) return;
        Logger.LogInfo($"Stage {action}. scene={SceneName(stage.sceneDef)} cleared={run.stageClearCount} loop={run.loopClearCount}");
    }

    private void OnExitBegin(SceneExitController exit)
    {
        var run = Run.instance;
        if (!NetworkServer.active || !run || !exit) return;
        // Begin has already resolved the destination. The count modifier reads its flag later.
        var target = exit.destinationScene;
        if (trialEnabled && trial.Offer != null)
        {
            trial.Depart(exit == ritualPortal, target ? target.cachedName : null);
            if (trace) Logger.LogInfo($"Trial exit accepted. ritual={trial.Pending != null} target={SceneName(target)}");
        }
        if (active && target)
        {
            if (shortcutPortal && exit == shortcutPortal && target.cachedName == BossRoute.Threshold)
            {
                route.DepartSolus(shortcutReturn);
                exit.doNotIncrementStageNumber = true;
            }
            else if (route.DepartStageFour(run.stageClearCountInCurrentLoop, target.cachedName,
                                      StageFive(run, run.nextStageScene), trialEnabled && trial.InBazaar))
                exit.doNotIncrementStageNumber = trialEnabled && trial.InBazaar;
            else if (route.Current == BossRoute.Phase.Choice && target.cachedName == BossRoute.Lucidity)
                exit.doNotIncrementStageNumber = true;
        }

        if (trace) Logger.LogInfo($"Exit started. object={exit.name} target={SceneName(target)} skipCount={exit.doNotIncrementStageNumber}");
    }

    private void OnSpawned(SpawnCard.SpawnResult result)
    {
        if (!active || !NetworkServer.active || !result.spawnedInstance ||
            result.spawnRequest == null || !result.spawnRequest.spawnCard) return;
        if (trialEnabled && result.spawnRequest.spawnCard is InteractableSpawnCard { name: ReliquaryCard })
        {
            // Only successful placements count. Scene population precedes OnStageBegin.
            var scene = SceneCatalog.GetSceneDefForCurrentScene();
            if (scene && !IsHallowedScene(scene)) reliquaryScene = SceneInfo.instance;
            if (trace) Logger.LogInfo($"Concept Reliquary placed. scene={SceneName(scene)}");
        }
        if (trialEnabled && trial.InBazaar && bazaarGong && !ritualPortal &&
            bazaarGong!.trialGongState is GongRungState && result.spawnRequest.spawnCard == bazaarGong.portalSpawnCard)
        {
            ritualPortal = result.spawnedInstance.GetComponentInChildren<SceneExitController>(true);
            if (ritualPortal)
            {
                ritualPortal!.isAlternatePath = false;
                ritualPortal.doNotIncrementStageNumber = true;
                if (trace) Logger.LogInfo($"Bazaar Ritual Portal opened. target={trial.Offer}");
            }
            else NetworkServer.Destroy(result.spawnedInstance);
        }
        if (trialEnabled && trial.Armed && trialTeleporter && trialTeleporter!.mainStateMachine &&
            trialTeleporter.mainStateMachine.state is OverchargingState state &&
            result.spawnRequest.spawnCard == state.portalSpawnCard)
            ritualPortal = result.spawnedInstance.GetComponentInChildren<SceneExitController>(true);
        if (!returnStage) return;
        if (route.Current == BossRoute.Phase.Harvester)
        {
            var mission = ChampRushMissionController.instance;
            if (!mission || !mission.exitPortal) return;
            var card = mission.exitPortal.PortalSpawnCard;
            if (!card || result.spawnRequest.spawnCard != card) return;
            mortalCard = card;
        }
        else if (route.Current != BossRoute.Phase.Reward || result.spawnRequest.spawnCard != mortalCard)
            return;

        var exit = result.spawnedInstance.GetComponentInChildren<SceneExitController>(true);
        if (!exit)
        {
            Logger.LogError("Mortal Portal is missing its scene exit.");
            return;
        }
        // Bind the actual spawned object before the game resolves the preload destination.
        exit.useRunNextStageScene = false;
        exit.isAlternatePath = false;
        exit.destinationScene = returnStage;
        exit.doNotIncrementStageNumber = true;
        if (trace) Logger.LogInfo($"Mortal Portal prepared for {route.Destination}.");
    }

    private void OnOvercharge(bool overcharging)
    {
        if (!overcharging && trialEnabled && IsTrialTeleporter())
        {
            TeleporterInteraction.instance.isOverCharged = false;
            if (NetworkServer.active) CompleteTrial();
        }
        if (trace && NetworkServer.active) Logger.LogInfo($"Soul-binding Trial overcharge active={overcharging}");
    }

    private void ShowHarvesterExitObjective(ChampRushMissionController mission)
    {
        // The game selects the exit objective before raising the Harvester event.
        // Its enum is private. Use the public sync property so each peer localizes EXIT2.
        try
        {
            var status = typeof(ChampRushMissionController).GetProperty("NetworkcompletionStatus")
                ?? throw new MissingMemberException("Harvester completion status unavailable.");
            status.SetValue(mission, Enum.Parse(status.PropertyType, "Bonus"));
        }
        catch (Exception ex)
        {
            Logger.LogWarning($"Could not update the Harvester exit objective. {ex}");
        }
    }

    private void OnRitualComplete()
    {
        if (!active || !NetworkServer.active) return;
        route.HarvesterDefeated = true;
        if (trace) Logger.LogInfo("Anima Harvester ritual completed.");
        var mission = ChampRushMissionController.instance;
        if (mission) ShowHarvesterExitObjective(mission);
        if (!returnStage || route.Current != BossRoute.Phase.Harvester) return;
        if (!mission || !mission.orbController || !mission.orbController.orbMover ||
            !mission.explodingDoorStateMachine || !mission.orbOpenDoorPosition)
        {
            Logger.LogWarning("Harvester door sequence unavailable. Leave through the Mortal Portal.");
            return;
        }
        try
        {
            // Vanilla has completed the ritual and attempted the normal exit before raising this event.
            mission.orbController.OpenPortal(true);
            route.FinishHarvester();
            if (mission.doorSacrificeZone) mission.doorSacrificeZone.SetDisabled(true);
            if (trace) Logger.LogInfo("Requested the Harvester door sequence.");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Harvester door sequence failed. The Mortal Portal is independent. {ex}");
        }
    }

    private void OnProvidenceDefeated()
    {
        if (trace) Logger.LogInfo("Echo of Providence defeated.");
        if (active && NetworkServer.active)
        {
            route.ProvidenceDefeated = true;
            route.FinishProvidence();
        }
    }

    // Change only this encounter state's spawn card. Vanilla still grants Echoing Essence,
    // sets ULTIMA_COMPLETED and removes the projectiles and arena walls.
    private static void PrepareProvidenceExit(EncounterFinished __instance)
    {
        if (!NetworkServer.active || instance is not { active: true } plugin ||
            plugin.route.Current != BossRoute.Phase.Reward || !plugin.returnStage) return;

        var handle = plugin.portalHandle;
        var card = handle.IsValid() && handle.Status == AsyncOperationStatus.Succeeded
            ? handle.Result : plugin.mortalCard;
        if (!card || !card!.prefab || !card.prefab.GetComponentInChildren<SceneExitController>(true))
        {
            plugin.Logger.LogWarning("Mortal Portal unavailable. Keeping Providence's original exit.");
            return;
        }
        plugin.mortalCard = card;
        __instance.teleporterCard = card;
    }

    private static string SceneName(SceneDef scene) => scene ? scene.cachedName : "(unset)";
}
