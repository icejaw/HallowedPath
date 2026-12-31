using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using EntityStates.Interactables.TrialGong;
using HarmonyLib;
using RoR2;
using RoR2.Audio;
using RoR2.ContentManagement;
using UnityEngine;
using UnityEngine.Networking;

namespace HallowedPath;

public sealed partial class Plugin
{
    private const string GongEvent = "Play_icejaw_HallowedPath_Gong";
    private const string LightEvent = GongEvent + "_Light";
    private const string HeavyEvent = GongEvent + "_Heavy";
    private const double ImpactCooldownSeconds = 0.150;
    private double nextGongImpactTime;
    private uint gongBank;
    private bool gongPlayed;
    private string stockGongEvent = string.Empty;

    private void ConfigureGongAudio(TrialGongInteraction gong)
    {
        // Damage plays its impact before activation. Reserve the first heavy
        // strike for the replicated portal ring, including Interact.
        gongPlayed = false;
        nextGongImpactTime = 0;
        stockGongEvent = gong.heavyStruckSound;
        gong.heavyStruckSound = string.Empty;

        if (gongBank == 0) LoadGongBank();
        if (gongBank != 0) gong.lightStruckSound = LightEvent;
    }

    private void LoadGongBank()
    {
        try
        {
            using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("HallowedPath.BazaarGong.bnk")
                ?? throw new InvalidDataException("Missing Bazaar gong sound bank.");
            using var reader = new BinaryReader(stream);
            var bytes = reader.ReadBytes(checked((int)stream.Length));
            var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                // Wwise owns a copy after this synchronous call.
                var result = AkSoundEngine.LoadBankMemoryCopy(pin.AddrOfPinnedObject(), (uint)bytes.Length, out var id);
                if (result == AKRESULT.AK_Success) gongBank = id;
                else Logger.LogWarning($"Could not load Bazaar gong audio ({result}). Using the stock strike.");
            }
            finally
            {
                pin.Free();
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning($"Could not load Bazaar gong audio. Using the stock strike. {ex}");
        }
    }

    // The game replicates GongRungState to guests. Each peer plays one local
    // event for this gong, independent of the number of attackers or projectiles.
    private static void PlayBazaarGong(GongRungState __instance)
    {
        if (!InBazaar) return;
        var plugin = instance!;
        var gong = plugin.bazaarGong;
        if (!gong || gong!.gongStateMachine != __instance.outer || plugin.gongPlayed ||
            (NetworkServer.active && !plugin.ritualPortal)) return;

        plugin.gongPlayed = true;
        // Activation always rings. Ignore any trailing pellets from the same shot.
        plugin.nextGongImpactTime = Time.realtimeSinceStartupAsDouble + ImpactCooldownSeconds;
        gong.heavyStruckSound = plugin.gongBank != 0 ? HeavyEvent : plugin.stockGongEvent;
        try
        {
            if (plugin.gongBank == 0 || Util.PlaySound(GongEvent, gong.gameObject) == 0)
                Util.PlaySound(plugin.stockGongEvent, gong.gameObject);
        }
        catch (Exception ex)
        {
            plugin.Logger.LogWarning($"Could not play Bazaar gong audio. {ex}");
        }
    }

    // Vanilla classifies both impact sounds on the server. Change only the
    // playback calls in that method, leaving the damage and force logic intact.
    private static IEnumerable<CodeInstruction> ShareGongImpacts(IEnumerable<CodeInstruction> instructions) =>
        Transpilers.MethodReplacer(instructions,
            AccessTools.DeclaredMethod(typeof(Util), nameof(Util.PlaySound), new[] { typeof(string), typeof(GameObject) }),
            AccessTools.DeclaredMethod(typeof(Plugin), nameof(PlayGongImpact)));

    private static uint PlayGongImpact(string sound, GameObject emitter)
    {
        // Gate sound once on the host, before either playback path. Rejected
        // hits do not move the deadline or affect the game's damage checks.
        if (instance is { bazaarGong: { } gong } plugin && gong && gong.gameObject == emitter &&
            !string.IsNullOrEmpty(sound))
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < plugin.nextGongImpactTime) return 0;
            plugin.nextGongImpactTime = now + ImpactCooldownSeconds;
        }

        if ((sound is LightEvent or HeavyEvent) && !RoR2Application.isInSinglePlayer)
        {
            var index = NetworkSoundEventCatalog.FindNetworkSoundEventIndex(sound);
            if (index != NetworkSoundEventIndex.Invalid)
            {
                // Includes the host. The original caller discards the playing ID.
                EntitySoundManager.EmitSoundServer(index, emitter);
                return 0;
            }
        }
        return Util.PlaySound(sound, emitter);
    }

    private static void CollectGongSounds(ContentManager.AddContentPackProviderDelegate add) =>
        add(new GongSoundProvider());

    private sealed class GongSoundProvider : IContentPackProvider
    {
        public string identifier => PluginGuid;
        private NetworkSoundEventDef[] impacts = Array.Empty<NetworkSoundEventDef>();

        public IEnumerator LoadStaticContentAsync(LoadStaticContentAsyncArgs args)
        {
            impacts = new[] { Sound(LightEvent), Sound(HeavyEvent) };
            args.ReportProgress(1f);
            yield break;
        }

        private static NetworkSoundEventDef Sound(string eventName)
        {
            var sound = ScriptableObject.CreateInstance<NetworkSoundEventDef>();
            sound.name = "nse" + eventName;
            sound.eventName = eventName;
            return sound;
        }

        public IEnumerator GenerateContentPackAsync(GetContentPackAsyncArgs args)
        {
            args.output.networkSoundEventDefs.Add(impacts);
            args.ReportProgress(1f);
            yield break;
        }

        public IEnumerator FinalizeAsync(FinalizeAsyncArgs args)
        {
            args.ReportProgress(1f);
            yield break;
        }
    }

    private void ReleaseGongBank()
    {
        if (gongBank != 0 && AkSoundEngine.IsInitialized())
            AkSoundEngine.UnloadBank(gongBank, IntPtr.Zero);
        gongBank = 0;
    }
}
