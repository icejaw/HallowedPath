using System;
using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace HallowedPath;

public sealed partial class Plugin
{
    private const string CompulsionKey = "RoR2/DLC4/ShrineCompulsion/ShrineCompulsion.prefab";
    private const float DescentScale = 1.5f;
    private AsyncOperationHandle<GameObject> compulsionHandle;

    // The game resolves lazy spawn cards in IsAvailable. Exclude both variants
    // before weights are summed so they never consume an interactable roll.
    private static void ExcludeCompulsion(DirectorCard __instance, ref bool __result)
    {
        if (__result && instance is { trialEnabled: true } &&
            __instance.spawnCard is InteractableSpawnCard card && card &&
            card.name is "iscShrineCompulsion" or "iscShrineCompulsionRare")
            __result = false;
    }

    private void InstallDescentVisuals()
    {
        try
        {
            // Also handle shrines re-enabled after a trip to the title screen.
            Patch(typeof(ShrineCatastropheBehavior), "OnEnable", nameof(OnDescentCreated), postfix: true);
        }
        catch (Exception ex)
        {
            Logger.LogWarning($"Keeping the original Shrine of Descent model. {ex}");
        }
    }

    private void ReleaseDescentVisuals()
    {
        if (compulsionHandle.IsValid()) Addressables.Release(compulsionHandle);
        compulsionHandle = default;
    }

    private static void OnDescentCreated(ShrineCatastropheBehavior __instance)
    {
        if (instance is not { trialEnabled: true } plugin) return;
        try
        {
            // Retain the donor while the plugin is loaded. Later runs can
            // apply its meshes immediately, even when the load is already done.
            if (plugin.compulsionHandle.IsValid() && plugin.compulsionHandle.IsDone &&
                (plugin.compulsionHandle.Status != AsyncOperationStatus.Succeeded || !plugin.compulsionHandle.Result))
                plugin.ReleaseDescentVisuals();
            if (!plugin.compulsionHandle.IsValid())
                plugin.compulsionHandle = Addressables.LoadAssetAsync<GameObject>(CompulsionKey);

            var run = Run.instance;
            if (plugin.compulsionHandle.IsDone) Apply(plugin.compulsionHandle);
            else plugin.compulsionHandle.Completed += Apply;

            void Apply(AsyncOperationHandle<GameObject> operation)
            {
                if (!__instance || !plugin.trialEnabled || !ReferenceEquals(run, Run.instance) ||
                    !operation.Equals(plugin.compulsionHandle)) return;
                try
                {
                    if (operation.Status != AsyncOperationStatus.Succeeded || !operation.Result)
                        throw new InvalidOperationException("Compulsion shrine prefab unavailable.");
                    ApplyDescentVisuals(__instance, operation.Result);
                    if (plugin.trace) plugin.Logger.LogInfo("Shrine of Descent using Compulsion model at 150%.");
                }
                catch (Exception ex)
                {
                    plugin.Logger.LogWarning($"Could not apply the Shrine of Descent model. {ex}");
                }
            }
        }
        catch (Exception ex)
        {
            plugin.Logger.LogWarning($"Could not load the Shrine of Descent model. {ex}");
        }
    }

    private static void ApplyDescentVisuals(ShrineCatastropheBehavior shrine, GameObject prefab)
    {
        var original = shrine.transform.Find("Base/mdlShrineBoss")?.GetComponent<MeshRenderer>();
        var highlight = shrine.GetComponent<Highlight>();
        var source = prefab.transform.Find("mdlDeathShrine");
        var symbol = source?.Find("SymbolContainer/Symbol");
        if (!original || !highlight || !shrine.symbolTransform || !source || !symbol)
            throw new InvalidOperationException("Unexpected shrine hierarchy.");

        var existing = shrine.transform.Find("DescentModel");
        if (existing)
        {
            original!.enabled = false;
            existing!.gameObject.SetActive(true);
            return;
        }

        // Reference only the two render meshes and their shared materials. Leave
        // Descent's collider, purchase logic, ping and network identity in place.
        var model = new GameObject("DescentModel");
        model.SetActive(false);
        try
        {
            model.transform.SetParent(shrine.transform, false);
            model.transform.localPosition = source!.localPosition * DescentScale;
            model.transform.localRotation = source.localRotation;
            model.transform.localScale = source.localScale * DescentScale;
            var parts = new List<Renderer>(2)
            {
                AttachMesh(model.transform, source.Find("meshDeathShrineStone")),
                AttachMesh(model.transform, source.Find("meshDeathShrineArms"))
            };
            var symbolPosition = model.transform.TransformPoint(source.InverseTransformPoint(symbol!.position));
            highlight!.SetTargetRendererList(parts);
            shrine.symbolTransform.position = symbolPosition;
            original!.enabled = false;
            model.SetActive(true);
        }
        catch
        {
            Destroy(model);
            throw;
        }
    }

    private static MeshRenderer AttachMesh(Transform parent, Transform source)
    {
        var mesh = source ? source.GetComponent<MeshFilter>()?.sharedMesh : null;
        var renderer = source ? source.GetComponent<MeshRenderer>() : null;
        if (!mesh || !renderer) throw new InvalidOperationException("Compulsion mesh unavailable.");

        var part = new GameObject(source.name) { layer = source.gameObject.layer };
        part.transform.SetParent(parent, false);
        part.transform.localPosition = source.localPosition;
        part.transform.localRotation = source.localRotation;
        part.transform.localScale = source.localScale;
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var result = part.AddComponent<MeshRenderer>();
        result.sharedMaterials = renderer!.sharedMaterials;
        return result;
    }
}
