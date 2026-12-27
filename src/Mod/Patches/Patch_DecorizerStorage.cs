using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SRMultiplayer.Packets;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>The host stores the loose decorations for everyone, so two players can't both store the same ones.</summary>
    [HarmonyPatch(typeof(DecorizerStorage))]
    [HarmonyPatch("Cleanup")]
    class DecorizerStorage_Cleanup
    {
        static bool Prefix(DecorizerStorage __instance, IEnumerable<Identifiable.Id> ids, out Dictionary<Identifiable.Id, int> __state)
        {
            __state = null;
            if (Globals.IsClient)
            {
                new PacketWorldDecorizerCleanup()
                {
                    ID = __instance.id,
                    Idents = ids.Select(id => (ushort)id).ToList()
                }.Send();
                return false;
            }
            __state = __instance.model.contents.ToDictionary(c => c.Key, c => c.Value);
            return true;
        }

        static void Postfix(DecorizerStorage __instance, Dictionary<Identifiable.Id, int> __state)
        {
            if (!Globals.IsServer) return;

            // Only what was added: a guest may have put something in or taken it out that isn't counted here yet.
            var added = __instance.model.contents.ToDictionary(c => c.Key, c => c.Value - (__state.TryGetValue(c.Key, out int before) ? before : 0));
            new PacketWorldDecorizer()
            {
                Contents = added.Where(c => c.Value > 0).ToDictionary(c => c.Key, c => c.Value),
                Settings = __instance.model.settings.ToDictionary(s => s.Key, v => (ushort)v.Value.selected)
            }.Send();
        }
    }

    /// <summary>
    /// Only decorizers look for actors this way. A destroyed actor stays listed until the frame ends,
    /// so when two players store in the same frame, everything would be stored twice.
    /// </summary>
    [HarmonyPatch(typeof(CellDirector))]
    [HarmonyPatch("Get", new[] { typeof(IEnumerable<Identifiable.Id>), typeof(List<GameObject>) })]
    class CellDirector_Get
    {
        static void Postfix(List<GameObject> results)
        {
            if (!Globals.IsServer) return;

            var actors = SRSingleton<SceneContext>.Instance.GameModel.actors;
            results.RemoveAll(actor => !actors.ContainsKey(Identifiable.GetActorId(actor)));
        }
    }

    [HarmonyPatch(typeof(DecorizerStorage))]
    [HarmonyPatch("selected", MethodType.Setter)]
    class DecorizerStorage_set_selected
    {
        static void Prefix(DecorizerStorage __instance, ref Identifiable.Id value)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            new PacketWorldDecorizerSetting()
            {
                ID = __instance.id,
                Selected = (ushort)value
            }.Send();
        }
    }
}