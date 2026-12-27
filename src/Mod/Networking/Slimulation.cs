using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// Viktor's Slimulation. The game makes up a new one each time a player enters: which exit opens and when, when each Tarr node starts,
    /// what is a slime in disguise, and full spray stations. Here the host makes it up, only for the first player inside, and everyone
    /// who comes in later gets the same one. The host's world holds it, also while the host is elsewhere.
    /// </summary>
    internal static class Slimulation
    {
        private static GlitchRegionHelper Area => SRSingleton<GlitchRegionHelper>.Instance;
        private static MonomiPark.SlimeRancher.DataModel.GlitchSlimulationModel Model => SRSingleton<SceneContext>.Instance.GameModel.Glitch;

        /// <summary>The host is running the game's own code for this, so nothing it does is announced one by one.</summary>
        public static bool IsChanging { get; private set; }

        public static bool IsHere => SRSingleton<SceneContext>.Instance.RegionRegistry.IsCurrRegionSet(RegionRegistry.RegionSetId.SLIMULATIONS);

        /// <summary>Host only.</summary>
        public static bool IsAnyoneElseInside(NetworkPlayer player) => Globals.Players.Values.Any(p => p != player && p.HasLoaded &&
            (p.IsLocal ? IsHere : p.CurrentRegionSet == RegionRegistry.RegionSetId.SLIMULATIONS));

        /// <summary>The player here comes in.</summary>
        public static void Enter()
        {
            // The game marks the exit this player arrives at, as they shouldn't be able to leave right there.
            var entrance = Area.destinations.FirstOrDefault(d => !d.isPotentialExitDestination)?.id ?? "";
            if (Globals.IsServer)
            {
                OnEntered(Globals.LocalPlayer, entrance);
                return;
            }

            foreach (var exit in Area.destinations)
            {
                exit.isPotentialExitDestination = true;
                exit.Reset(null); // until the host says which one opens
            }
            Arrive();
            new PacketSlimulationEnter() { Entrance = entrance }.Send();
        }

        /// <summary>Host only: this player came in through this exit, or through none if that is where they joined.</summary>
        public static void OnEntered(NetworkPlayer player, string entrance)
        {
            if (!IsAnyoneElseInside(player))
            {
                MakeUp(entrance);
            }
            else
            {
                if (Area.destinationsDict.TryGetValue(entrance, out var here) && here.model.activationTime.HasValue) MoveExit(here);
                if (player.IsLocal)
                {
                    foreach (var exit in Area.destinations) exit.Reset(exit.model.activationTime);
                    Arrive();
                }
            }

            new PacketSlimulation()
            {
                Exits = Area.destinations.Where(d => d.model.activationTime.HasValue).ToDictionary(d => d.id, d => d.model.activationTime.Value),
                Nodes = Area.nodes.ToDictionary(n => n.id, n => n.model.activationTime),
                UsedStations = Area.stations.Where(s => s.model.unitsFilled <= 0f).Select(s => s.id).ToList()
            }.Send();
            foreach (var cell in Area.impostoDirectors) Announce(cell);
        }

        /// <summary>What the game does for the player who comes in, apart from making up the place.</summary>
        private static void Arrive()
        {
            foreach (var cell in Area.cellDirectors) cell.ForceCheckSpawn();
            SRSingleton<SceneContext>.Instance.PlayerState.Ammo.Replace(Identifiable.Id.GLITCH_BUG_REPORT, Identifiable.Id.GLITCH_SLIME);
        }

        private static void MakeUp(string entrance)
        {
            foreach (var exit in Area.destinations) exit.isPotentialExitDestination = exit.id != entrance;
            Change(() => Area.RegionSetChanged(RegionRegistry.RegionSetId.UNSET, RegionRegistry.RegionSetId.SLIMULATIONS));
            foreach (var exit in Area.destinations) exit.isPotentialExitDestination = true;
            // That was also for the host's own vacpack. Outside it holds no glitch slimes, so this puts back all it changed there.
            if (!IsHere) SRSingleton<SceneContext>.Instance.PlayerState.Ammo.Replace(Identifiable.Id.GLITCH_SLIME, Identifiable.Id.GLITCH_BUG_REPORT);
        }

        /// <summary>The entrance changes every day, so the next player can arrive at the exit chosen for those already inside.</summary>
        private static void MoveExit(GlitchTeleportDestination from)
        {
            var time = from.model.activationTime;
            from.Reset(null);
            Randoms.SHARED.Pick(Area.destinations.Where(d => d != from), null).Reset(time);
        }

        /// <summary>Host only: a part of it wakes up for the first player there or falls asleep after the last. The game then chooses new disguises if it slept long enough.</summary>
        public static void OnHibernationChanged(GlitchImpostoDirector cell, bool hibernating)
        {
            var before = Disguises(cell);
            Change(() => cell.OnHibernationStateChanged(hibernating));
            if (!before.SequenceEqual(Disguises(cell))) Announce(cell);
        }

        private static List<string> Disguises(GlitchImpostoDirector cell) => cell.registered.Where(i => i.gameObject.activeSelf).Select(i => i.id).ToList();

        private static void Announce(GlitchImpostoDirector cell) => new PacketSlimulationCell() { ID = cell.id, Disguises = Disguises(cell) }.Send();

        private static void Change(Action action)
        {
            IsChanging = true;
            try
            {
                action();
            }
            finally
            {
                IsChanging = false;
            }
        }

        /// <summary>Guests only: this is how the host made it up.</summary>
        public static void Show(PacketSlimulation made)
        {
            foreach (var exit in Area.destinations)
            {
                var time = made.Exits.TryGetValue(exit.id, out double at) ? at : (double?)null;
                if (exit.model.activationTime != time) exit.Reset(time);
            }
            foreach (var node in Area.nodes)
            {
                if (made.Nodes.TryGetValue(node.id, out double at) && node.model.activationTime != at) node.ResetNode(at);
            }
            foreach (var station in Area.stations)
            {
                station.model.unitsFilled = made.UsedStations.Contains(station.id) ? 0f : 1f;
                station.OnAvailabilityChanged();
            }
        }

        /// <summary>Guests only: what is a slime in disguise in this part of it.</summary>
        public static void Show(PacketSlimulationCell packet)
        {
            foreach (var disguise in ((GlitchImpostoDirector)Model.impostoDirectors[packet.ID].participant).registered)
            {
                disguise.Deactivate();
                if (packet.Disguises.Contains(disguise.id)) disguise.Activate();
            }
        }

        public static GlitchImposto FindDisguise(string id) => Model.impostos.ContainsKey(id) ? (GlitchImposto)Model.impostos[id].participant : null;

        /// <summary>Another player sprayed it, or it gave itself away and is gone.</summary>
        public static void EndDisguise(GlitchImposto disguise, bool sprayed)
        {
            var glitch = SRSingleton<SceneContext>.Instance.MetadataDirector.Glitch;
            if (sprayed) disguise.model.cooldownTime = SRSingleton<SceneContext>.Instance.TimeDirector.HoursFromNow(glitch.impostoCooldownTime);
            if (!disguise.gameObject.activeSelf) return;

            if (disguise.gameObject.activeInHierarchy) glitch.impostoExposure.OnFailedExposed(disguise.gameObject); // only plays the effect
            disguise.Deactivate();
        }

        public static GlitchLiquidSource FindStation(string id) => Area.stations.FirstOrDefault(s => s.id == id);

        /// <summary>Another player took what this spray station had.</summary>
        public static void Empty(GlitchLiquidSource station)
        {
            station.model.unitsFilled = 0f;
            station.OnAvailabilityChanged();
            if (!station.gameObject.activeInHierarchy) return;

            SRBehaviour.SpawnAndPlayFX(station.onConsumeFX, station.transform.position, Quaternion.identity);
            SECTR_AudioSystem.Play(station.onConsumeCue, station.transform.position, false);
        }
    }
}
