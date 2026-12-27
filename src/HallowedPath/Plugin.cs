using BepInEx;
using EntityStates.Missions.ProvidenceBossEncounter;
using EntityStates.TeleporterCatastrophe.DLC4.Teleporter;
using RoR2;
using UnityEngine.Networking;

namespace HallowedPath;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInProcess("Risk of Rain 2.exe")]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.icejaw.hallowedpath";
    public const string PluginName = "HallowedPath";
    public const string PluginVersion = "0.1.0";

    private void Awake()
    {
        bool trace = Config.Bind("Diagnostics", "TraceProgression", true,
            "Log host-side stage, exit and boss events. Restart the game after changing this setting.").Value;
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded. Progression tracing = {trace}. Gameplay unchanged.");
        if (!trace) return;

        Run.onRunStartGlobal += OnRunStart;
        Run.onRunDestroyGlobal += OnRunEnd;
        Stage.onServerStageBegin += OnStageBegin;
        Stage.onServerStageComplete += OnStageComplete;
        SceneExitController.onBeginExit += OnExitBegin;
        OverchargingState.OverchargingStateChange += OnOvercharge;
        ChampRushMissionController.onRitualCompletedWithReaperServer += OnRitualComplete;
        BossDeath.onProvidenceDefeatedServer += OnProvidenceDefeated;
    }

    private void OnDestroy()
    {
        Run.onRunStartGlobal -= OnRunStart;
        Run.onRunDestroyGlobal -= OnRunEnd;
        Stage.onServerStageBegin -= OnStageBegin;
        Stage.onServerStageComplete -= OnStageComplete;
        SceneExitController.onBeginExit -= OnExitBegin;
        OverchargingState.OverchargingStateChange -= OnOvercharge;
        ChampRushMissionController.onRitualCompletedWithReaperServer -= OnRitualComplete;
        BossDeath.onProvidenceDefeatedServer -= OnProvidenceDefeated;
    }

    private void OnRunStart(Run run)
    {
        if (!NetworkServer.active) return;
        bool enabled = DLC4Content.DLC4 && run.IsExpansionEnabled(DLC4Content.DLC4);
        Logger.LogInfo($"Run started. seed={run.seed} dlc4={enabled}");
    }

    private void OnRunEnd(Run run)
    {
        if (NetworkServer.active) Logger.LogInfo("Run ended.");
    }

    private void OnStageBegin(Stage stage) => TraceStage("entered", stage);
    private void OnStageComplete(Stage stage) => TraceStage("completed", stage);

    private void TraceStage(string action, Stage stage)
    {
        var run = Run.instance;
        if (!run || !stage) return;
        Logger.LogInfo($"Stage {action}. scene={SceneName(stage.sceneDef)} cleared={run.stageClearCount} loop={run.loopClearCount}");
    }

    private void OnExitBegin(SceneExitController exit)
    {
        var run = Run.instance;
        if (!NetworkServer.active || !run || !exit) return;

        // An alternate portal can override this candidate. Stage entry records the actual destination.
        var candidate = exit.useRunNextStageScene ? run.nextStageScene : exit.destinationScene;
        Logger.LogInfo($"Exit started. object={exit.name} candidate={SceneName(candidate)} " +
                       $"useRunDestination={exit.useRunNextStageScene} skipCount={exit.doNotIncrementStageNumber}");
    }

    private void OnOvercharge(bool active)
    {
        if (NetworkServer.active) Logger.LogInfo($"Soul-binding Trial overcharge active={active}");
    }

    private void OnRitualComplete() => Logger.LogInfo("Anima Harvester ritual completed.");
    private void OnProvidenceDefeated() => Logger.LogInfo("Echo of Providence defeated.");
    private static string SceneName(SceneDef scene) => scene ? scene.cachedName : "(unset)";
}
