using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RoR2;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace HallowedPath;

public sealed partial class Plugin
{
    private bool shortcutsInstalled;
    private Run? shortcutRun;
    private AsyncOperationHandle<InteractableSpawnCard> shortcutHandle;
    private SceneExitController? shortcutPortal;
    private string? shortcutReturn;
    private Coroutine? shortcutRoutine;

    internal static bool ShortcutsActive => instance is { shortcutRun: { } run } && ReferenceEquals(run, Run.instance);

    private void InstallShortcuts()
    {
        try
        {
            InstallGrantGuards();
            Patch(typeof(ShopTerminalBehavior), nameof(ShopTerminalBehavior.Start), nameof(HideReincarnationCauldron));
            Patch(typeof(Util), nameof(Util.HasCollectedBook), nameof(SkipReincarnationRequirement), transpiler: true);
            Patch(typeof(SolusWebMissionController), nameof(SolusWebMissionController.SpawnExitPortal),
                nameof(OnSolusExit), postfix: true);
            Patch(typeof(SceneExitController), nameof(SceneExitController.Begin), nameof(AllowShortcutExit));
            shortcutsInstalled = true;
            Logger.LogInfo("Boss shortcut hooks installed.");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Boss shortcuts unavailable. Keeping Reincarnation. {ex}");
        }
    }

    private static bool IsReincarnation(ItemDef item) => item &&
        (item == DLC4Content.Items.PageDie || item == DLC4Content.Items.PageDieConsumed ||
         item == DLC4Content.Items.PageDieCooldown);

    // The three trial scenes sell the page from an explicit one-item table,
    // bypassing the normal Page pool. Hide the dedicated shop on every peer.
    private static bool HideReincarnationCauldron(ShopTerminalBehavior __instance)
    {
        if (!ShortcutsActive || !__instance.dropTable || __instance.dropTable.name != "dtPageDie") return true;
        __instance.gameObject.SetActive(false);
        return false;
    }

    // HasCollectedBook caches lists shared across runs. Only waive this page
    // during its inventory checks, without changing the catalog or cache.
    private static IEnumerable<CodeInstruction> SkipReincarnationRequirement(IEnumerable<CodeInstruction> instructions)
    {
        var count = AccessTools.DeclaredMethod(typeof(Inventory), nameof(Inventory.GetItemCountPermanent),
            new[] { typeof(ItemDef) });
        var replacement = AccessTools.DeclaredMethod(typeof(Plugin), nameof(BookPageCount));
        int matches = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Callvirt && instruction.operand is MethodInfo method && method == count)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
                matches++;
            }
            yield return instruction;
        }
        if (matches != 2) throw new MissingMethodException("Unrecognized N'Tormat completion check.");
    }

    private static int BookPageCount(Inventory inventory, ItemDef page) =>
        ShortcutsActive && IsReincarnation(page) ? 1 : inventory.GetItemCountPermanent(page);

    private void ResetShortcutStage()
    {
        if (shortcutRoutine != null) StopCoroutine(shortcutRoutine);
        shortcutRoutine = null;
        shortcutPortal = null;
        shortcutReturn = null;
        if (shortcutHandle.IsValid()) Addressables.Release(shortcutHandle);
        shortcutHandle = default;
    }

    private static bool AllowShortcutExit() =>
        !ShortcutsActive || !instance!.shortcutPortal || !SceneExitController.isRunning;

    private void OnBossGroupDefeated(BossGroup group)
    {
        if (!ShortcutsActive || !active || !NetworkServer.active || !group) return;
        var tp = TeleporterInteraction.instance;
        if (tp && tp.bossGroup == group) QueueShortcut(BossRoute.Hatchery, 0f);
    }

    // This is the victory timeline's own portal signal. Keep both existing exits.
    private static void OnSolusExit(SolusWebMissionController __instance)
    {
        if (ShortcutsActive && NetworkServer.active && instance is { active: true } plugin)
            plugin.QueueShortcut(BossRoute.SolusWeb, __instance.VoidPortalSpawnDelay);
    }

    private bool CanSpawnShortcut(Stage stage, string source, string target)
    {
        if (!ShortcutsActive || !active || !NetworkServer.active || !stage || Stage.instance != stage ||
            stage.completed || !stage.sceneDef || stage.sceneDef.cachedName != source ||
            SceneExitController.isRunning || Run.instance.isGameOverServer) return false;

        // Preserve the native flags even if a later loop clears them.
        route.ProvidenceDefeated |= Run.instance.GetEventFlag("ULTIMA_COMPLETED");
        route.HarvesterDefeated |= Run.instance.GetEventFlag("ReaperBossDefeated");
        return route.ShortcutTarget(source) == target;
    }

    private void QueueShortcut(string source, float delay)
    {
        var stage = Stage.instance;
        var target = route.ShortcutTarget(source);
        if (target == null || shortcutHandle.IsValid() || !CanSpawnShortcut(stage, source, target)) return;
        try
        {
            shortcutHandle = Addressables.LoadAssetAsync<InteractableSpawnCard>(RitualCardKey);
            shortcutRoutine = StartCoroutine(SpawnShortcut(stage, source, target, delay));
        }
        catch (Exception ex)
        {
            Logger.LogWarning($"Could not queue the optional portal in {source}. {ex}");
        }
    }

    private IEnumerator SpawnShortcut(Stage stage, string source, string target, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (shortcutHandle.IsValid() && !shortcutHandle.IsDone) yield return shortcutHandle;
        if (!CanSpawnShortcut(stage, source, target)) yield break;
        try
        {
            CreateShortcut(source, target);
        }
        catch (Exception ex)
        {
            Logger.LogWarning($"Optional portal to {target} unavailable. The regular exit is unchanged. {ex}");
        }
    }

    private void CreateShortcut(string source, string target)
    {
        var run = Run.instance;
        var destination = SceneCatalog.GetSceneDefFromSceneName(target);
        if (!destination || !run.CanPickStage(destination) || !shortcutHandle.IsValid() ||
            shortcutHandle.Status != AsyncOperationStatus.Succeeded || !shortcutHandle.Result)
        {
            Logger.LogWarning($"Missing portal card or destination for {source} to {target}.");
            return;
        }

        bool workshop = source == BossRoute.Hatchery;
        if (!workshop)
        {
            var next = run.nextStageScene;
            if (!next || !run.CanPickStage(next) || next.cachedName is BossRoute.SolusWeb or BossRoute.Threshold or BossRoute.Lucidity)
            {
                Logger.LogWarning("Solus Heart has no valid return destination for the Harvester detour.");
                return;
            }
            shortcutReturn = next.cachedName;
        }

        // These zone origins sit on the workbench and on the Logbook pickup.
        // Use world-space offsets because the Logbook's parent has a 13x scale.
        var zone = CursedBookSacrificeZone.instanceList.Find(z => z && (workshop
            ? z.name == "CursedBookSacrificeZone_Prov_Variant"
            : z.transform.parent && z.transform.parent.name == "HOLDER: Logbook"));
        if (!zone)
        {
            Logger.LogWarning($"Missing Reincarnation marker in {source}.");
            return;
        }
        var position = zone.transform.position + (workshop
            ? new Vector3(0f, -4.25f, -9f) : new Vector3(3.25f, 0f, 3.25f));
        var card = shortcutHandle.Result;
        var request = new DirectorSpawnRequest(card, new DirectorPlacementRule
        {
            placementMode = DirectorPlacementRule.PlacementMode.Direct,
            position = position
        }, PortalRng());
        var spawned = card.DoSpawn(position, Quaternion.Euler(0f, workshop ? 180f : 45f, 0f), request).spawnedInstance;
        var exit = spawned ? spawned.GetComponentInChildren<SceneExitController>(true) : null;
        if (!exit)
        {
            if (spawned) NetworkServer.Destroy(spawned);
            Logger.LogWarning($"Failed to spawn the optional portal in {source}.");
            return;
        }

        shortcutPortal = exit;
        exit!.useRunNextStageScene = false;
        exit.isAlternatePath = false;
        exit.destinationScene = destination;
        exit.doNotIncrementStageNumber = !workshop;
        if (trace) Logger.LogInfo($"Boss shortcut ready. source={source} target={target} position={position} return={shortcutReturn}");
        Chat.SendBroadcastChat(new Chat.SimpleChatMessage
        {
            baseToken = workshop
                ? "A Ritual Portal to Terminal Lucidity has opened in Providence's workshop."
                : "A Ritual Portal to Soulbound Threshold has opened beside the Logbook."
        });
    }
}
