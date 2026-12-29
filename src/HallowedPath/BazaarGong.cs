using System;
using System.Collections;
using EntityStates;
using EntityStates.Interactables.TrialGong;
using RoR2;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace HallowedPath;

public sealed partial class Plugin
{
    private InstantiatePrefabBehavior? bazaarSpawner;
    private TrialGongInteraction? bazaarGong;
    private bool spawningGong;

    private void InstallBazaarGong()
    {
        Patch(typeof(InstantiatePrefabBehavior), nameof(InstantiatePrefabBehavior.Start), nameof(HideRitualGong));
        Patch(typeof(InstantiatePrefabBehavior), nameof(InstantiatePrefabBehavior.InstantiatePrefab), nameof(HideRitualGong));
        Patch(typeof(TrialGongInteraction), "Awake", nameof(ConfigureBazaarGong), postfix: true);
        Patch(typeof(TrialGongInteraction), nameof(TrialGongInteraction.GetInteractability), nameof(BazaarInteractability));
        Patch(typeof(GongWaitForInteraction), nameof(GongWaitForInteraction.GetContextString), nameof(BazaarPrompt));
        Patch(typeof(GongRungState), nameof(GongRungState.OnEnter), nameof(PrepareGongPortal));
        Patch(typeof(GongRungState), nameof(GongRungState.OnEnter), nameof(PlayBazaarGong), postfix: true);
        Patch(typeof(Language), nameof(Language.GetLocalizedStringByToken), nameof(DescribeBazaarGong), postfix: true);
    }

    private static bool InBazaar => instance is { trialEnabled: true } &&
        SceneCatalog.GetSceneDefForCurrentScene()?.cachedName == TrialRoute.Bazaar;

    // The Bazaar's expansion switch owns a dedicated area containing the
    // platform, both braziers and the spawner. Hide their colliders and effects
    // together. Fall back to just the spawner if the scene layout changes.
    private static UnityEngine.GameObject BazaarGongArea(InstantiatePrefabBehavior spawner)
    {
        var area = spawner.transform.parent;
        return area && area.name == "ConditionalArea" && area.parent && area.parent.name == "HOLDER: TrialGong"
            ? area.gameObject : spawner.gameObject;
    }

    // On guests the replicated gong can arrive before or after the local spawner.
    private static bool HideRitualGong(InstantiatePrefabBehavior __instance)
    {
        if (instance is not { trialEnabled: true } plugin || !__instance.prefab ||
            !__instance.prefab.GetComponent<TrialGongInteraction>()) return true;

        if (InBazaar)
        {
            if (plugin.spawningGong && __instance == plugin.bazaarSpawner) return true;
            plugin.bazaarSpawner = __instance;
            BazaarGongArea(__instance).SetActive(plugin.bazaarGong);
            return false;
        }
        __instance.gameObject.SetActive(false);
        return false;
    }

    private void PrepareBazaar(Stage stage, int cleared)
    {
        RememberBossKills();
        var run = Run.instance;
        trial.OfferBazaar(cleared, route, StageFive(run, run.nextStageScene), PortalRng().nextBool);
        if (trial.Offer == null) return;
        if (!ritualHandle.IsValid()) RetainRitualCard();
        StartCoroutine(SpawnBazaarGong(stage));
    }

    private IEnumerator SpawnBazaarGong(Stage stage)
    {
        // Wait for scene Start callbacks and for the Ritual Portal asset.
        yield return null;
        if (ritualHandle.IsValid() && !ritualHandle.IsDone) yield return ritualHandle;
        if (!HostTrial || !stage || Stage.instance != stage || stage.completed ||
            !trial.InBazaar || trial.Departing || trial.Offer == null || bazaarGong) yield break;

        var target = SceneCatalog.GetSceneDefFromSceneName(trial.Offer);
        if (!bazaarSpawner || !target || !Run.instance.CanPickStage(target) || !ritualHandle.IsValid() ||
            ritualHandle.Status != AsyncOperationStatus.Succeeded || !ritualHandle.Result)
        {
            Logger.LogWarning("Bazaar gong or Ritual Portal unavailable. Keeping the regular exit.");
            yield break;
        }
        try
        {
            spawningGong = true;
            BazaarGongArea(bazaarSpawner!).SetActive(true);
            bazaarSpawner!.InstantiatePrefab();
            if (!bazaarGong) Logger.LogWarning("The Bazaar gong did not spawn. Keeping the regular exit.");
            else if (trace) Logger.LogInfo($"Bazaar gong ready. target={target.cachedName} cleared={Run.instance.stageClearCountInCurrentLoop}");
        }
        catch (Exception ex)
        {
            Logger.LogWarning($"Could not spawn the Bazaar gong. Keeping the regular exit. {ex}");
        }
        finally
        {
            spawningGong = false;
            if (!bazaarGong && bazaarSpawner) BazaarGongArea(bazaarSpawner!).SetActive(false);
        }
    }

    private static void ConfigureBazaarGong(TrialGongInteraction __instance)
    {
        if (!InBazaar) return;
        var plugin = instance!;
        plugin.bazaarGong = __instance;
        plugin.ConfigureGongAudio(__instance);
        if (plugin.bazaarSpawner) BazaarGongArea(plugin.bazaarSpawner!).SetActive(true);
        // Skip the Winnowing picker and timer. Keep the native hit detection,
        // animation and replicated state machine.
        __instance.gongStateMachine.initialStateType = new SerializableEntityStateType(typeof(GongWaitForInteraction));
        if (!NetworkServer.active) return;
        // A basic shot can fall below the stock 30% threshold. Keep this positive
        // because Interact creates a hit worth 1.5 times the same threshold.
        __instance.minHealthCoefficientForInteraction = 0.001f;
        __instance.Network_available = true;
        if (__instance.portalIndicatorChild) __instance.portalIndicatorChild.gameObject.SetActive(true);
    }

    private static bool BazaarInteractability(TrialGongInteraction __instance, Interactor activator, ref Interactability __result)
    {
        if (instance?.bazaarGong != __instance) return true;
        // DisableTrialGong and the original timer belong to the Winnowings.
        __result = !__instance.IsLocked() && __instance.trialGongState is GongWaitForInteraction waiting
            ? waiting.GetInteractability(activator) : Interactability.Disabled;
        return false;
    }

    private static bool BazaarPrompt(GongWaitForInteraction __instance, ref string __result)
    {
        if (!InBazaar) return true;
        __result = Language.currentLanguage.name == "en" ? "Hit the Gong" : Language.GetString("TRIALGONG_NAME");
        return false;
    }

    private static void DescribeBazaarGong(Language __instance, string token, ref string __result)
    {
        if (token == "INSPECT_TRIALGONG_DESCRIPTION" && InBazaar)
            __result = __instance.name == "en" ? "Opens a Ritual Portal." : __instance.GetLocalizedStringByToken("PORTAL_CHAMP_RUSH_NAME");
    }

    private static bool PrepareGongPortal(GongRungState __instance)
    {
        if (!HostTrial || !InBazaar) return true;
        var plugin = instance!;
        var gong = plugin.bazaarGong;
        if (!gong || gong!.gongStateMachine != __instance.outer || gong.portalConsumedServer ||
            plugin.ritualPortal || plugin.trial.Departing || plugin.trial.Offer == null ||
            SceneExitController.isRunning || !plugin.ritualHandle.IsValid() ||
            plugin.ritualHandle.Status != AsyncOperationStatus.Succeeded) return false;

        // Both variants must use the same card even if the trial timer expired.
        // The original state handles the gong's preferred position and consumes it once.
        gong.portalSpawnCard = gong.portalSpawnCardDanger = plugin.ritualHandle.Result;
        gong.destinationSceneServer = SceneCatalog.GetSceneDefFromSceneName(plugin.trial.Offer);
        return true;
    }
}
