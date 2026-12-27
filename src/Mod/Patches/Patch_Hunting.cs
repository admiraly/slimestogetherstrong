using HarmonyLib;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    /// <summary>
    /// Tarrs and feral slimes go for the nearest player, whoever simulates them. The game only knows its own player, so here are the others,
    /// as their drawn characters. Only the slime's owner lets it bite, and a bite on another player is sent to that player's game, which
    /// deals with it as with any other.
    /// </summary>
    static class Hunting
    {
        const float LongestBite = 2f; // from the slime's skin; the game ties its own player to the mouth until the bite is over

        static GameObject OwnPlayer => SRSingleton<SceneContext>.Instance.player;

        static NetworkPlayer OtherPlayer(GameObject obj)
        {
            if (!Globals.IsMultiplayer || obj is null) return null;
            foreach (var player in Globals.Players.Values)
            {
                if (player != null && !player.IsLocal && ReferenceEquals(player.PlayerObj, obj)) return player;
            }
            return null;
        }

        internal static bool IsOtherPlayer(GameObject obj) => OtherPlayer(obj) != null;

        /// <summary>The other players it could go for: those in the same cell, which it also asks of this game's own, unless they are knocked out.</summary>
        static IEnumerable<GameObject> Prey(Component slime)
        {
            var cells = slime.GetComponent<RegionMember>().regions;
            return Globals.Players.Values.Where(p => p != null && !p.IsLocal && p.PlayerObj != null && !p.IsKnockedOut && p.IsInOneOf(cells)).Select(p => p.PlayerObj);
        }

        static float Distance(Component slime, GameObject target) => (SlimeSubbehaviour.GetGotoPos(target) - slime.transform.position).magnitude;

        internal static GameObject Nearest(Component slime)
        {
            var own = Globals.LocalPlayer.IsKnockedOut ? Enumerable.Empty<GameObject>() : new[] { OwnPlayer };
            return own.Concat(Prey(slime)).OrderBy(p => Distance(slime, p)).FirstOrDefault() ?? OwnPlayer;
        }

        /// <summary>Weighs the other players like the game weighs what it has found: how much the slime wants it, over the square of the distance.</summary>
        internal static void Weigh(FindConsumable hunter, ref GameObject best, ref float drive)
        {
            float Pull(GameObject target, float wanted) => wanted / Mathf.Pow(Distance(hunter, target), 2f);
            float Want(Identifiable.Id id) => hunter.searchIds[id].Drive(hunter.emotions, id);

            if (best == OwnPlayer && Globals.LocalPlayer.IsKnockedOut) best = null;
            float want = Want(Identifiable.Id.PLAYER);
            float most = best == null ? 1f / (hunter.maxSearchRad * hunter.maxSearchRad) : Pull(best, Want(Identifiable.GetId(best)));
            foreach (var player in Prey(hunter))
            {
                float pull = Pull(player, want);
                if (pull <= most || Distance(hunter, player) < hunter.minDist) continue;
                best = player;
                most = pull;
                drive = Mathf.Clamp01(want);
            }
        }

        /// <summary>Bites the first of the others its mouth reaches. The game leaves that to the mouth's trigger, which can't touch a drawn character.</summary>
        internal static void BiteInReach(AttackPlayer slime)
        {
            if (!SlimeEffects.SimulatedHere(slime) || !slime.chomper.CanChomp()) return;

            var mouth = slime.GetComponentInChildren<SlimeEatTrigger>()?.GetComponent<Collider>().bounds;
            var bitten = mouth == null ? null : Prey(slime).FirstOrDefault(p => p.GetComponent<Collider>().bounds.Intersects(mouth.Value));
            if (bitten != null) slime.MaybeChomp(bitten);
        }

        internal static void SendBite(AttackPlayer slime, GameObject player)
        {
            if (Distance(slime, player) > PhysicsUtil.RadiusOfObject(slime.gameObject) + LongestBite) return;

            slime.slimeAudio.Play(slime.slimeAudio.slimeSounds.gulpCue);
            new PacketPlayerBitten()
            {
                Player = OtherPlayer(player).ID,
                Slime = slime.GetComponent<NetworkActor>().ID
            }.Send();
        }

        internal static void Receive(PacketPlayerBitten packet)
        {
            if (packet.Player != Globals.LocalID || !Globals.Actors.TryGetValue(packet.Slime, out var slime)) return;

            var attack = slime.GetComponent<AttackPlayer>();
            if (attack != null) Globals.Announce(() => attack.DoDamage(OwnPlayer, false));
        }
    }

    [HarmonyPatch(typeof(FindConsumable), "FindNearestConsumable", new[] { typeof(float) }, new[] { ArgumentType.Out })]
    class FindConsumable_FindNearestConsumable
    {
        static void Postfix(FindConsumable __instance, ref GameObject __result, ref float drive)
        {
            if (Globals.IsMultiplayer && (__instance is GotoPlayer || __instance is StalkConsumable)) Hunting.Weigh(__instance, ref __result, ref drive);
        }
    }

    /// <summary>A player's position is at the feet.</summary>
    [HarmonyPatch(typeof(SlimeSubbehaviour), "GetGotoPos")]
    class SlimeSubbehaviour_GetGotoPos
    {
        static void Postfix(GameObject obj, ref Vector3 __result)
        {
            if (Hunting.IsOtherPlayer(obj)) __result += Vector3.up;
        }
    }

    /// <summary>These don't search, they go for the game's player. For them that is the nearest one.</summary>
    [HarmonyPatch]
    class FeralSlime_NearestPlayer
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(FeralSlimeButtstomp), "Relevancy");
            yield return AccessTools.Method(typeof(FeralSlimeButtstomp), "LaunchAction");
            yield return AccessTools.Method(typeof(GlareAtPlayer), "Relevancy");
            yield return AccessTools.Method(typeof(GlareAtPlayer), "Action");
        }

        static void Prefix(SlimeSubbehaviour __instance, out GameObject __state)
        {
            var scene = SRSingleton<SceneContext>.Instance;
            __state = scene.player;
            if (Globals.IsMultiplayer) scene.player = Hunting.Nearest(__instance);
        }

        static void Finalizer(GameObject __state) => SRSingleton<SceneContext>.Instance.player = __state;
    }

    [HarmonyPatch(typeof(AttackPlayer), "ExtractOtherId")]
    class AttackPlayer_ExtractOtherId
    {
        static void Postfix(GameObject other, ref Identifiable.Id __result)
        {
            if (Hunting.IsOtherPlayer(other)) __result = Identifiable.Id.PLAYER;
        }
    }

    [HarmonyPatch(typeof(AttackPlayer), "RegistryUpdate")]
    class AttackPlayer_RegistryUpdate
    {
        static void Postfix(AttackPlayer __instance)
        {
            if (Globals.IsMultiplayer && __instance.shouldAttackPlayer) Hunting.BiteInReach(__instance);
        }
    }

    [HarmonyPatch(typeof(AttackPlayer), "MaybeSpinAndChomp")]
    class AttackPlayer_MaybeSpinAndChomp
    {
        static bool Prefix(AttackPlayer __instance) => SlimeEffects.SimulatedHere(__instance);
    }

    [HarmonyPatch(typeof(AttackPlayer), "MaybeChomp")]
    class AttackPlayer_MaybeChomp
    {
        static bool Prefix(AttackPlayer __instance) => SlimeEffects.SimulatedHere(__instance);
    }

    /// <summary>A drawn character can't be tied to a mouth: its own game moves it.</summary>
    [HarmonyPatch(typeof(SlimeUtil), "AttachToMouth")]
    class SlimeUtil_AttachToMouth
    {
        static bool Prefix(GameObject target) => !Hunting.IsOtherPlayer(target);
    }

    [HarmonyPatch(typeof(AttackPlayer), "DoDamage")]
    class AttackPlayer_DoDamage
    {
        static bool Prefix(AttackPlayer __instance, GameObject other)
        {
            if (!Hunting.IsOtherPlayer(other)) return true;

            Hunting.SendBite(__instance, other);
            return false;
        }
    }
}
