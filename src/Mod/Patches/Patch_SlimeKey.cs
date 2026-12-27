using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>The host takes every key, for the whole party, so two players who touch the same one don't get two.</summary>
    [HarmonyPatch(typeof(SlimeKey))]
    [HarmonyPatch("OnTriggerEnter")]
    class SlimeKey_OnTriggerEnter
    {
        static bool Prefix(SlimeKey __instance, Collider col)
        {
            if (!Globals.IsMultiplayer) return true;

            if (col.gameObject == SRSingleton<SceneContext>.Instance.Player)
            {
                int id = __instance.GetComponent<NetworkActor>().ID;
                if (Globals.IsServer)
                {
                    Take(id);
                }
                else
                {
                    new PacketWorldKeyPickup() { ID = id }.Send();
                }
            }
            return false;
        }

        /// <summary>Host only. Does nothing if another player already took the key.</summary>
        internal static void Take(int id)
        {
            if (!Globals.Actors.TryGetValue(id, out NetworkActor netActor)) return;

            netActor.OnDestroyEffect();
            Destroyer.DestroyActor(netActor.gameObject, "SlimeKey_OnTriggerEnter.Take");
            Globals.Actors.Remove(id);
            new PacketActorDestroy() { ID = id }.Send();
            SRSingleton<SceneContext>.Instance.PlayerState.AddKey();
        }
    }

    /// <summary>The host opens every slime gate, so two players at the same one don't spend two keys.</summary>
    [HarmonyPatch(typeof(SlimeGateActivator))]
    [HarmonyPatch("Activate")]
    class SlimeGateActivator_Activate
    {
        static bool Prefix(SlimeGateActivator __instance)
        {
            if (!Globals.IsClient) return true;

            new PacketWorldSlimeGateOpen() { ID = __instance.gateDoor.id }.Send();
            return false;
        }
    }
}
