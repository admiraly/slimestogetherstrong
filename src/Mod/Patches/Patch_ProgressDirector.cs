using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(ProgressDirector))]
    [HarmonyPatch("NoteProgressChanged")]
    class ProgressDirector_NoteProgressChanged
    {
        static void Postfix(ProgressDirector __instance, ProgressDirector.ProgressType type)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;
            if (Globals.IsClient && type.ToString().StartsWith("EXCHANGE_")) return; // how often a rancher's offer was picked: the host counts it when it takes the offer

            int progress = SRSingleton<SceneContext>.Instance.ProgressDirector.GetProgress(type);

            new PacketWorldProgress()
            {
                Type = (ushort)type,
                Amount = progress,
                Paid = type == ProgressDirector.ProgressType.CORPORATE_PARTNER ? Purchase.TakePaid() : 0
            }.Send();
        }
    }
}