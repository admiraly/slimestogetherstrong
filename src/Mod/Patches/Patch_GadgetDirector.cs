using HarmonyLib;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(GadgetDirector))]
    [HarmonyPatch("AddBlueprint")]
    class GadgetDirector_AddBlueprint
    {
        static void Postfix(GadgetDirector __instance, ref bool __result, Gadget.Id blueprint)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            if (__result)
            {
                new PacketGadgetAddBlueprint()
                {
                    ID = (ushort)blueprint,
                    Paid = Purchase.TakePaid()
                }.Send();
            }
        }
    }

    [HarmonyPatch(typeof(GadgetDirector))]
    [HarmonyPatch("AddGadget")]
    class GadgetDirector_AddGadget
    {
        static void Postfix(GadgetDirector __instance, Gadget.Id gadget)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            new PacketGadgetAdd()
            {
                ID = (ushort)gadget
            }.Send();
        }
    }

    [HarmonyPatch(typeof(GadgetDirector))]
    [HarmonyPatch("SpendGadget")]
    class GadgetDirector_SpendGadget
    {
        static void Postfix(GadgetDirector __instance, Gadget.Id gadget)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            new PacketGadgetSpend()
            {
                ID = (ushort)gadget
            }.Send();
        }
    }

    [HarmonyPatch(typeof(GadgetDirector))]
    [HarmonyPatch("AddToRefinery", new Type[] { typeof(Identifiable.Id), typeof(int), typeof(bool) })]
    class GadgetDirector_AddToRefinery
    {
        static void Postfix(Identifiable.Id id, int __result)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket || __result <= 0) return;

            new PacketGadgetRefineryAdd()
            {
                ID = (ushort)id,
                Count = __result
            }.Send();
        }
    }

    /// <summary>A guest asks the host to fabricate: another player may be spending the same materials at the same moment.</summary>
    [HarmonyPatch(typeof(FabricateGadgetUI))]
    [HarmonyPatch("Fabricate")]
    class FabricateGadgetUI_Fabricate
    {
        static bool Prefix(Gadget.Id id)
        {
            if (!Globals.IsClient || Globals.HandlePacket) return true;

            var director = SRSingleton<SceneContext>.Instance.GadgetDirector;
            var definition = SRSingleton<GameContext>.Instance.LookupDirector.GetGadgetDefinition(id);
            if (!director.CanAddGadget(definition) || !director.HasInRefinery(definition.craftCosts)) return true; // the game says why not

            new PacketGadgetFabricate()
            {
                ID = (ushort)id
            }.Send();
            return false;
        }
    }

    [HarmonyPatch(typeof(GadgetDirector))]
    [HarmonyPatch("TryToSpendFromRefinery")]
    class GadgetDirector_TryToSpendFromRefinery
    {
        static void Postfix(GadgetDirector __instance, ref bool __result, GadgetDefinition.CraftCost[] costs)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            if (__result)
            {
                Dictionary<ushort, int> amounts = new Dictionary<ushort, int>();
                foreach (GadgetDefinition.CraftCost craftCost in costs)
                {
                    if (craftCost.amount > 0)
                    {
                        amounts.Add((ushort)craftCost.id, craftCost.amount);
                    }
                }
                new PacketGadgetRefinerySpend()
                {
                    Amounts = amounts
                }.Send();
            }
        }
    }
}