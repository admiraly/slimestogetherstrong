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
                plotid = instance.storageGlitch.id;
            else if (instance.type == SiloCatcher.Type.SILO_OUTPUT_ONLY || instance.type == SiloCatcher.Type.SILO_DEFAULT)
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
        /// <summary>A guest asks the host for an item from a storage slot: another player may be taking the last one at the same moment.</summary>
        static bool Prefix(SiloCatcher __instance, ref bool __result, ref Identifiable.Id id)
        {
            if (!Globals.IsClient || Globals.HandlePacket || __instance.storageSilo == null) return true;

            __result = false;
            id = Identifiable.Id.NONE;
            var ammo = (NetworkAmmo)__instance.storageSilo.GetRelevantAmmo();
            if (ammo.GetSlotName(__instance.slotIdx) != Identifiable.Id.NONE)
            {
                var from = __instance.transform.position;
                new PacketLandPlotSiloTake()
                {
                    ID = ammo.ID,
                    Slot = __instance.slotIdx,
                    Ident = (ushort)ammo.GetSlotName(__instance.slotIdx),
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
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            if (__result)
            {
                string plotid = "";
                if (__instance.type == SiloCatcher.Type.DECORIZER)
                    plotid = __instance.storageDecorizer.id;
                else if (__instance.type == SiloCatcher.Type.VIKTOR_STORAGE)
                    plotid = __instance.storageGlitch.id;
                else if (__instance.type == SiloCatcher.Type.SILO_OUTPUT_ONLY || __instance.type == SiloCatcher.Type.SILO_DEFAULT)
                {
                    return;
                }

                new PacketLandPlotSiloRemove()
                {
                    ID = plotid,
                    SiloType = (byte)(__instance.storageSilo == null ? 0 : __instance.storageSilo.type),
                    CatcherType = (byte)__instance.type,
                    Ident = (ushort)id,
                    Slot = __instance.slotIdx
                }.Send();
            }
        }
    }
}