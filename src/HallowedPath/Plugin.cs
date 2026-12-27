using System;
using BepInEx;
using EntityStates.Missions.ProvidenceBossEncounter;
using EntityStates.TeleporterCatastrophe.DLC4.Teleporter;
using HarmonyLib;
using RoR2;
using UnityEngine.Networking;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace HallowedPath;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInProcess("Risk of Rain 2.exe")]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.icejaw.hallowedpath";
    public const string PluginName = "HallowedPath";
    public const string PluginVersion = "0.3.0";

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

        Run.onRunStartGlobal += OnRunStart;
        Run.onRunDestroyGlobal += OnRunEnd;
        Stage.onServerStageBegin += OnStageBegin;
        Stage.onServerStageComplete += OnStageComplete;
        SceneExitController.onBeginExit += OnExitBegin;
        SpawnCard.onSpawnedServerGlobal += OnSpawned;
        OverchargingState.OverchargingStateChange += OnOvercharge;
        ChampRushMissionController.onRitualCompletedWithReaperServer += OnRitualComplete;
        BossDeath.onProvidenceDefeatedServer += OnProvidenceDefeated;
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded. Boss exits={instance == this}, tracing={trace}.");
    }

    private void OnDestroy()
    {
        Run.onRunStartGlobal -= OnRunStart;
        Run.onRunDestroyGlobal -= OnRunEnd;
        Stage.onServerStageBegin -= OnStageBegin;
        Stage.onServerStageComplete -= OnStageComplete;
        SceneExitController.onBeginExit -= OnExitBegin;
        SpawnCard.onSpawnedServerGlobal -= OnSpawned;
        OverchargingState.OverchargingStateChange -= OnOvercharge;
        ChampRushMissionController.onRitualCompletedWithReaperServer -= OnRitualComplete;
        BossDeath.onProvidenceDefeatedServer -= OnProvidenceDefeated;
        if (instance == this) instance = null;
        ResetRoute();
        patches?.UnpatchSelf();
    }

    private void ResetRoute()
    {
        route.Reset();
        returnStage = null;
        mortalCard = null;
        if (portalHandle.IsValid()) Addressables.Release(portalHandle);
        portalHandle = default;
    }

    private void OnRunStart(Run run)
    {
        ResetRoute();
        active = false;
        if (!NetworkServer.active) return;
        bool dlc = DLC4Content.DLC4 && run.IsExpansionEnabled(DLC4Content.DLC4);
        active = instance == this && dlc && (run.GetType() == typeof(Run) || run is EclipseRun)
                 && run.ruleBook.stageOrder == StageOrder.Normal;
        if (trace) Logger.LogInfo($"Run started. seed={run.seed} dlc4={dlc} bossExits={active}");
    }

    private void OnRunEnd(Run run)
    {
        active = false;
        ResetRoute();
        if (trace && NetworkServer.active) Logger.LogInfo("Run ended.");
    }

    private static string? StageFive(Run run, SceneDef? scene) =>
        scene && BossRoute.IsStageFive(scene!.cachedName) && run.CanPickStage(scene) ? scene.cachedName : null;

    private void OnStageBegin(Stage stage)
    {
        TraceStage("entered", stage);
        var run = Run.instance;
        if (!active || !run || !stage || !stage.sceneDef) return;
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
                Logger.LogWarning("Cannot resolve the saved Stage 5 destination. Keeping vanilla progression.");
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
        if (active && target)
        {
            if (route.DepartStageFour(run.stageClearCountInCurrentLoop, target.cachedName,
                                      StageFive(run, run.nextStageScene)))
                exit.doNotIncrementStageNumber = false;
            else if (route.Current == BossRoute.Phase.Choice && target.cachedName == BossRoute.Lucidity)
                exit.doNotIncrementStageNumber = true;
        }

        if (trace) Logger.LogInfo($"Exit started. object={exit.name} target={SceneName(target)} skipCount={exit.doNotIncrementStageNumber}");
    }

    private void OnSpawned(SpawnCard.SpawnResult result)
    {
        if (!active || !returnStage || !NetworkServer.active || !result.spawnedInstance ||
            result.spawnRequest == null || !result.spawnRequest.spawnCard) return;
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
        if (trace && NetworkServer.active) Logger.LogInfo($"Soul-binding Trial overcharge active={overcharging}");
    }

    private void OnRitualComplete()
    {
        if (trace) Logger.LogInfo("Anima Harvester ritual completed.");
        if (!active || !NetworkServer.active || !returnStage || route.Current != BossRoute.Phase.Harvester) return;
        var mission = ChampRushMissionController.instance;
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
            Chat.SendBroadcastChat(new Chat.SimpleChatMessage
            {
                baseToken = "The door opens. Take the Mortal Portal or enter the Veil of Memory."
            });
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
        if (active && NetworkServer.active) route.FinishProvidence();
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
