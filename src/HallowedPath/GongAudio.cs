using System;
using System.IO;
using System.Runtime.InteropServices;
using EntityStates.Interactables.TrialGong;
using RoR2;
using UnityEngine.Networking;

namespace HallowedPath;

public sealed partial class Plugin
{
    private const string GongEvent = "Play_icejaw_HallowedPath_Gong";
    private uint gongBank;
    private bool gongPlayed;
    private string stockGongEvent = string.Empty;

    private void ConfigureGongAudio(TrialGongInteraction gong)
    {
        // The game plays a hit sound before checking activation. Leave weak hits
        // alone and suppress the heavy clink until the portal opens.
        gongPlayed = false;
        stockGongEvent = gong.heavyStruckSound;
        gong.heavyStruckSound = string.Empty;

        if (gongBank != 0) return;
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
        gong.heavyStruckSound = plugin.stockGongEvent;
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

    private void ReleaseGongBank()
    {
        if (gongBank != 0 && AkSoundEngine.IsInitialized())
            AkSoundEngine.UnloadBank(gongBank, IntPtr.Zero);
        gongBank = 0;
    }
}
