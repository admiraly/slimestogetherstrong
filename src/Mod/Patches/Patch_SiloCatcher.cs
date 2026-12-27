using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(SiloCatcher))]
    [HarmonyPatch("OnTriggerEnter")]
    class SiloCatcher_OnTriggerEnter
    {
        static bool Prefix(SiloCatcher __instance, Collider collider)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return true;

            var entity = collider.GetComponent<NetworkActor>();
            return (entity != null && entity.IsLocal);
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);

            codes.InsertRange(codes.Count - 1, new CodeInstruction[] 
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldloc_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SiloCatcher_OnTriggerEnter), "Transpiler_Execute"))
            });

            return codes.AsEnumerable();
        }
        
        static void Transpiler_Execute(SiloCatcher instance, Identifiable.Id id)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;
            
            string plotid = "";
            if (instance.type == SiloCatcher.Type.DECORIZER)
                plotid = instance.storageDecorizer.id;
            else if (instance.type == SiloCatcher.Type.VIKTOR_STORAGE)
            {
                plotid = instance.storageGlitch.id;
                if (Globals.IsServer)
                {
                    PacketWorldViktorStorage.Describe(plotid).Send();
                    return;
                }
            }
            else // the storage and the refinery announce it themselves
            {
                return;
            }

            new PacketLandPlotSiloInsert()
            {
                ID = plotid,
                CatcherType = (byte)instance.type,
                Slot = instance.slotIdx,
                Ident = (ushort)id
            }.Send();
        }
    }

    [HarmonyPatch(typeof(SiloCatcher))]
    [HarmonyPatch("Remove")]
    class SiloCatcher_Remove
    {
        /// <summary>A guest asks the host for an item from a storage: another player may be taking the last one at the same moment.</summary>
        static bool Prefix(SiloCatcher __instance, ref bool __result, ref Identifiable.Id id)
        {
            if (!Globals.IsClient || Globals.HandlePacket) return true;

            __result = false;
            id = Identifiable.Id.NONE;
            string storage;
            Identifiable.Id wanted;
            switch (__instance.type)
            {
                case SiloCatcher.Type.DECORIZER:
                    storage = __instance.storageDecorizer.id;
                    wanted = __instance.storageDecorizer.GetCount() > 0 ? __instance.storageDecorizer.selected : Identifiable.Id.NONE;
                    break;
                case SiloCatcher.Type.VIKTOR_STORAGE:
                    storage = __instance.storageGlitch.id;
                    wanted = __instance.storageGlitch.selected;
                    break;
                default:
                    var ammo = (NetworkAmmo)__instance.storageSilo.GetRelevantAmmo();
                    storage = ammo.ID;
                    wanted = ammo.GetSlotName(__instance.slotIdx);
                    break;
            }
            if (wanted != Identifiable.Id.NONE)
            {
                var from = __instance.transform.position;
                new PacketLandPlotSiloTake()
                {
                    ID = storage,
                    CatcherType = (byte)__instance.type,
                    Slot = __instance.slotIdx,
                    Ident = (ushort)wanted,
                    RegionSet = (byte)__instance.region.setId,
                    Position = from + (__instance.vac.siloActivator.transform.position - from).normalized * SiloCatcher.EJECT_DIST,
                    Rotation = __instance.transform.rotation
                }.Send();
                __instance.nextEject = Time.time + SiloCatcher.EJECT_RATE / __instance.accelerationOutput.Factor;
                __instance.accelerationOutput.OnTriggered();
            }
            return false;
        }

        static void Postfix(SiloCatcher __instance, ref bool __result, ref Identifiable.Id id)
        {
            if (!Globals.IsServer || Globals.HandlePacket || !__result) return;

            if (__instance.type == SiloCatcher.Type.DECORIZER) new PacketLandPlotSiloRemove() { Ident = (ushort)id }.Send();
            else if (__instance.type == SiloCatcher.Type.VIKTOR_STORAGE) PacketWorldViktorStorage.Describe(__instance.storageGlitch.id).Send();
            // the silo's slots announce it themselves
        }
    }
}
