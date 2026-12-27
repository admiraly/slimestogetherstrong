using HarmonyLib;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System.Collections.Generic;
using System.Linq;

namespace SRMultiplayer.Patches
{
    /// <summary>The player here enters or leaves the Slimulation.</summary>
    [HarmonyPatch(typeof(GlitchRegionHelper))]
    [HarmonyPatch("RegionSetChanged")]
    class GlitchRegionHelper_RegionSetChanged
    {
        static bool Prefix(GlitchRegionHelper __instance, RegionRegistry.RegionSetId previous, RegionRegistry.RegionSetId current, out Dictionary<GlitchTeleportDestination, double?> __state)
        {
            __state = null;
            if (!Globals.IsMultiplayer || Slimulation.IsChanging) return true;

            if (current == RegionRegistry.RegionSetId.SLIMULATIONS)
            {
                Slimulation.Enter();
                return false;
            }
            if (previous == RegionRegistry.RegionSetId.SLIMULATIONS && Globals.IsServer && Slimulation.IsAnyoneElseInside(Globals.LocalPlayer))
            {
                __state = __instance.destinations.ToDictionary(d => d, d => d.model.activationTime);
            }
            return true;
        }

        /// <summary>The game opens all exits when the player leaves. For those still inside, they stay as they were.</summary>
        static void Postfix(Dictionary<GlitchTeleportDestination, double?> __state)
        {
            if (__state == null) return;

            foreach (var exit in __state) exit.Key.Reset(exit.Value);
        }
    }

    /// <summary>Tells the player that the way out is open, but not one who isn't inside.</summary>
    [HarmonyPatch(typeof(GlitchTeleportDestination))]
    [HarmonyPatch("OnExitTeleporterBecameActive")]
    class GlitchTeleportDestination_OnExitTeleporterBecameActive
    {
        static bool Prefix() => !Globals.IsMultiplayer || Slimulation.IsHere;
    }

    /// <summary>Each game wakes and sleeps on its own. In multiplayer the host chooses new disguises, through <see cref="NetworkRegion"/>.</summary>
    [HarmonyPatch(typeof(GlitchImpostoDirector))]
    [HarmonyPatch("OnHibernationStateChanged")]
    class GlitchImpostoDirector_OnHibernationStateChanged
    {
        static bool Prefix() => !Globals.IsMultiplayer || Slimulation.IsChanging;
    }

    /// <summary>A disguise is over: the player here sprayed it, or looked at it again too late.</summary>
    [HarmonyPatch(typeof(GlitchImposto))]
    [HarmonyPatch("Deactivate")]
    class GlitchImposto_Deactivate
    {
        static void Postfix(GlitchImposto __instance)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket || Slimulation.IsChanging) return;

            new PacketSlimulationDisguise() { ID = __instance.id, Sprayed = !__instance.IsReady() }.Send(); // spraying starts its cooldown first
        }
    }

    [HarmonyPatch(typeof(GlitchLiquidSource))]
    [HarmonyPatch("ConsumeLiquid")]
    class GlitchLiquidSource_ConsumeLiquid
    {
        static void Postfix(GlitchLiquidSource __instance)
        {
            if (!Globals.IsMultiplayer) return;

            new PacketSlimulationStation() { ID = __instance.id }.Send();
        }
    }

    /// <summary>Some of the slimes that appear there are glitch slimes in disguise, which only the game that made them knows.</summary>
    [HarmonyPatch(typeof(GlitchSlime))]
    [HarmonyPatch("Start")]
    class GlitchSlime_Start
    {
        static void Postfix(GlitchSlime __instance)
        {
            if (!Globals.IsMultiplayer) return;

            var netActor = __instance.GetComponent<NetworkActor>();
            if (netActor != null && netActor.IsLocal) new PacketActorGlitch() { ID = netActor.ID }.Send();
        }
    }
}
