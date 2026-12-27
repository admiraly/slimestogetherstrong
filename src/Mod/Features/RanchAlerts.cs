using System.Collections.Generic;
using System.Linq;
using Assets.Script.Util.Extensions;
using MonomiPark.SlimeRancher.DataModel;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using UnityEngine;

namespace SRMultiplayer.Features
{
    /// <summary>
    /// Tells every player, wherever they are, when a drone's battery is empty, when a slime got out of its corral without a player taking it,
    /// and when a Tarr is on the ranch. The same alert comes at most once a minute.
    /// </summary>
    public class RanchAlerts : MonoBehaviour
    {
        public enum Kind : byte { DroneEmpty, SlimeEscaped, Tarr }

        private const float LookEverySeconds = 1, RepeatAfterSeconds = 60;
        private const float SettleSeconds = 3; // slimes bounce over a wall and back, or are shot across a corral

        private class Slime
        {
            public Identifiable.Id Id;
            public Vacuumable Body;
            public LandPlot Home; // the corral it lives in
            public LandPlot Place; // the corral it is in
            public float Since; // when it got to Place
            public bool Handled; // Tarrs only: the players know of it
        }

        private struct Corral
        {
            public LandPlot Plot;
            public Matrix4x4 ToLocal;
            public Vector3 Center, Extents;

            public bool Contains(Vector3 position, bool atAnyHeight)
            {
                var from = ToLocal.MultiplyPoint3x4(position) - Center;
                return Mathf.Abs(from.x) <= Extents.x && Mathf.Abs(from.z) <= Extents.z && (atAnyHeight || Mathf.Abs(from.y) <= Extents.y);
            }
        }

        private static readonly Dictionary<GameObject, Slime> s_Slimes = new Dictionary<GameObject, Slime>(); // all that have been on the ranch
        private static readonly Dictionary<(Kind, int, Identifiable.Id), float> s_Shown = new Dictionary<(Kind, int, Identifiable.Id), float>();
        private readonly List<CellDirector> m_Cells = new List<CellDirector>(); // those with land plots
        private Dictionary<DroneModel, bool> m_Drones = new Dictionary<DroneModel, bool>(); // whether its battery is empty
        private float m_NextLook;

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;

        private void Update()
        {
            if (!Globals.GameLoaded)
            {
                s_Slimes.Clear();
                s_Shown.Clear();
                m_Cells.Clear();
                m_Drones.Clear();
                return;
            }
            if (Time.time < m_NextLook || (Globals.IsClient && !Globals.ClientLoaded)) return;
            m_NextLook = Time.time + LookEverySeconds;

            if (!Globals.IsClient) LookAtDrones(); // the host knows all of them, wherever the players are
            LookAtSlimes();
        }

        private void LookAtDrones()
        {
            var drones = new Dictionary<DroneModel, bool>();
            foreach (var site in Scene.GameModel.AllGadgetSites().Values)
            {
                if (!(site.attached is DroneModel drone)) continue;
                bool isEmpty = Scene.TimeDirector.HasReached(drone.batteryDepleteTime);
                drones.Add(drone, isEmpty);
                if (isEmpty && m_Drones.TryGetValue(drone, out bool wasEmpty) && !wasEmpty) Raise(Kind.DroneEmpty, RanchParts.Of(site.transform.gameObject));
            }
            m_Drones = drones;
        }

        // Each game looks at the slimes it moves itself, so only one looks at each
        private void LookAtSlimes()
        {
            if (m_Cells.Count == 0) m_Cells.AddRange(Scene.GameModel.AllLandPlots().Values.Select(p => p.gameObj.GetComponentInParent<CellDirector>(true)).Where(c => c != null).Distinct());
            foreach (var cell in m_Cells)
            {
                foreach (var entry in cell.identifiableIndex.GetSlimes())
                {
                    if (entry.GameObject == null) continue;
                    if (!s_Slimes.TryGetValue(entry.GameObject, out var slime))
                    {
                        slime = new Slime() { Id = entry.Id, Body = entry.GameObject.GetComponent<Vacuumable>(), Since = Time.time };
                        s_Slimes.Add(entry.GameObject, slime);
                    }
                    if (Identifiable.IsTarr(slime.Id) && !slime.Handled && slime.Body != null) LookAtTarr(slime, cell);
                }
            }

            foreach (var gone in s_Slimes.Keys.Where(s => s == null).ToList()) s_Slimes.Remove(gone);
            var corrals = Corrals();
            foreach (var slime in s_Slimes.Values)
            {
                if (slime.Body != null && !Identifiable.IsTarr(slime.Id)) LookAtSlime(slime, corrals);
            }
        }

        private static void LookAtTarr(Slime tarr, CellDirector cell)
        {
            var netActor = NetworkActor.Of(tarr.Body);
            if (Globals.IsMultiplayer && (netActor == null || netActor.Owner == 0)) return; // until it's clear whose it is
            tarr.Handled = true;
            if (IsOurs(netActor)) Raise(Kind.Tarr, RanchParts.Of(cell.gameObject)); // otherwise its owner does
        }

        private static void LookAtSlime(Slime slime, List<Corral> corrals)
        {
            var netActor = NetworkActor.Of(slime.Body);
            bool isAsleep = !slime.Body.gameObject.activeInHierarchy && (netActor == null || netActor.Owner == 0); // no player is near, so it stays where it is
            bool isTaken = slime.Body.isHeld() || (slime.Body.isCaptive() && !slime.Body.IsTornadoed());
            if (isTaken || !(isAsleep || IsOurs(netActor))) // another player may be taking it out
            {
                Forget(slime);
                return;
            }

            var place = PlaceOf(slime, corrals);
            if (place != slime.Place)
            {
                slime.Place = place;
                slime.Since = Time.time;
            }
            if (place == slime.Home || (Time.time - slime.Since < SettleSeconds && !isAsleep)) return;
            var home = slime.Home;
            slime.Home = place;
#if DEBUG
            if (home != null) AutoTest.Out($"left its corral: {slime.Id} from {home.transform.position} to {slime.Body.transform.position}, in another {place != null}");
#endif
            if (home != null) Raise(Kind.SlimeEscaped, RanchParts.Of(home.gameObject), slime.Id); // null too when the corral is no more
        }

        // Its own corral still counts while it jumps high above it, but it has to be in another to count as being there
        private static LandPlot PlaceOf(Slime slime, List<Corral> corrals)
        {
            var position = slime.Body.transform.position;
            LandPlot place = null;
            foreach (var corral in corrals)
            {
                bool isHome = corral.Plot == slime.Home;
                if (!corral.Contains(position, isHome)) continue;
                if (isHome) return corral.Plot;
                place = corral.Plot;
            }
            return place;
        }

        private static List<Corral> Corrals()
        {
            var corrals = new List<Corral>();
            foreach (var region in CorralRegion.allCorrals)
            {
                var box = region.GetComponent<BoxCollider>();
                var plot = region.GetComponentInParent<LandPlot>(true);
                if (box != null && plot != null) corrals.Add(new Corral() { Plot = plot, ToLocal = region.transform.worldToLocalMatrix, Center = box.center, Extents = box.size / 2 });
            }
            return corrals;
        }

        private static bool IsOurs(NetworkActor netActor) => !Globals.IsMultiplayer || (netActor != null && netActor.IsLocal);

        /// <summary>A player has caught this in the vacpack: wherever it ends up, it didn't escape.</summary>
        internal static void OnCaught(Vacuumable body)
        {
            if (s_Slimes.TryGetValue(body.gameObject, out var slime)) Forget(slime);
        }

        private static void Forget(Slime slime)
        {
            slime.Home = slime.Place = null;
            slime.Since = Time.time;
        }

        private static void Raise(Kind kind, int part, Identifiable.Id id = Identifiable.Id.NONE)
        {
            if (Show(kind, part, id) && Globals.IsMultiplayer) new PacketRanchAlert() { Kind = (byte)kind, Part = (byte)part, Ident = (ushort)id }.Send();
        }

        /// <summary>Shows the alert, unless the player had the same one less than a minute ago.</summary>
        internal static bool Show(Kind kind, int part, Identifiable.Id id)
        {
            if (!Globals.GameLoaded) return false;
            var alert = (kind, part, id);
            if (s_Shown.TryGetValue(alert, out float last) && Time.unscaledTime - last < RepeatAfterSeconds) return false;
            s_Shown[alert] = Time.unscaledTime;
#if DEBUG
            AutoTest.Out($"alerted {kind} {part} {id}");
#endif
            Scene.PopupDirector.QueueForPopup(new RanchAlertPopup.Creator(kind, part, id));
            return true;
        }

#if DEBUG
        internal static int LivingIn(LandPlot plot) => s_Slimes.Values.Count(s => s.Home == plot);
#endif
    }
}
