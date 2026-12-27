using System.Collections.Generic;
using System.Linq;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SRMultiplayer.Features
{
    /// <summary>
    /// Marks what a player looks at for all of them: for ten seconds, with its name and how far it is, also through walls and at the edge of the
    /// screen if it is elsewhere. A mark follows what moves. Each player has one at a time.
    /// </summary>
    public class Pings : MonoBehaviour
    {
        private class Ping
        {
            public NetworkActor Actor; // what moves, if it does
            public Vector3 At;
            public RegionRegistry.RegionSetId RegionSet;
            public string Name;
            public float End;
            public RectTransform Mark;
            public TMP_Text Text;
        }

        public const int LongestName = 60;
        private const float Seconds = 10, Reach = 1000;
        private const int Seen = ~(1 << vp_Layer.IgnoreRaycast | 1 << vp_Layer.Player | 1 << vp_Layer.Held | 1 << vp_Layer.RaycastOnly | 1 << vp_Layer.PenWalls); // what the vacpack aims at, but not what is on it
        private static readonly Vector2 s_Edge = new Vector2(0.45f, 0.4f); // how far from the middle of the screen a mark can be, as a part of it

        private readonly Dictionary<byte, Ping> m_Pings = new Dictionary<byte, Ping>(); // by player

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        public static Pings Instance => SRSingleton<Map>.Instance.GetComponent<Pings>();

        private void Update()
        {
            if (Controls.WasPressed(Controls.Ping) && Globals.IsMultiplayer && SRInput.Instance.GetInputMode() == SRInput.InputMode.DEFAULT) Look();
        }

        private void Look()
        {
            var eyes = Camera.main.transform;
            if (!Physics.Raycast(eyes.position, eyes.forward, out var hit, Reach, Seen, QueryTriggerInteraction.Ignore)) return; // the sky
            var actor = hit.collider.GetComponentInParent<NetworkActor>();
            var ping = new PacketPing()
            {
                Player = Globals.LocalID,
                Actor = actor == null ? 0 : actor.ID,
                Position = hit.point,
                RegionSet = (byte)Scene.PlayerState.model.currRegionSetId,
                Name = ChatUI.Shorten(NameOf(hit.transform) ?? Globals.LocalPlayer.Username, LongestName)
            };
            Show(ping);
            if (Globals.IsServer) ping.SendToAll();
            else ping.Send();
        }

        /// <summary>In the player's own language, or null for the ground and other things without a name.</summary>
        private static string NameOf(Transform thing)
        {
            var identifiable = thing.GetComponentInParent<Identifiable>();
            if (identifiable != null) return Identifiable.GetName(Identifiable.IsTarr(identifiable.id) ? Identifiable.Id.TARR_SLIME : identifiable.id, false);
            var gordo = thing.GetComponentInParent<GordoIdentifiable>();
            if (gordo != null) return Identifiable.GetName(gordo.id, false);
            var gadget = thing.GetComponentInParent<Gadget>();
            if (gadget != null) return Gadget.GetName(gadget.id, false);
            var player = thing.GetComponentInParent<NetworkPlayer>();
            if (player != null) return player.Username;
            var plot = thing.GetComponentInParent<LandPlot>();
            if (plot != null && plot.typeId != LandPlot.Id.EMPTY) return SRSingleton<GameContext>.Instance.MessageDirector.GetBundle("pedia").GetResourceString("t." + plot.typeId.ToString().ToLowerInvariant(), false);
            return null;
        }

        /// <summary>Shows this player's mark in place of their last one. Another player's is heard, too.</summary>
        internal void Show(PacketPing packet)
        {
            Remove(packet.Player);
            var mark = new GameObject("SlimesTogetherPing", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            mark.transform.SetParent(SRSingleton<HudUI>.Instance.uiContainer.transform, false);
            mark.sprite = MapPinPictures.Crosshair;
            mark.raycastTarget = false;
            mark.rectTransform.sizeDelta = new Vector2(44, 44);
            var text = Instantiate(SRSingleton<HudUI>.Instance.currencyText, mark.transform, false);
            text.richText = false; // names come from the network
            text.enableWordWrapping = false;
            text.alignment = TextAlignmentOptions.Bottom;
            text.fontSize *= 0.7f;
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 1);
            text.rectTransform.pivot = new Vector2(0.5f, 0);
            text.rectTransform.anchoredPosition = Vector2.zero;

            Globals.Actors.TryGetValue(packet.Actor, out var actor);
            m_Pings[packet.Player] = new Ping()
            {
                Actor = actor,
                At = packet.Position,
                RegionSet = (RegionRegistry.RegionSetId)packet.RegionSet,
                Name = packet.Name,
                End = Time.unscaledTime + Seconds,
                Mark = mark.rectTransform,
                Text = text
            };
            if (packet.Player != Globals.LocalID && IsHere(m_Pings[packet.Player])) PlayNote();
        }

        // One of the echo notes, softly. They have the sound of the instrument the players chose
        private static void PlayNote()
        {
            var note = SECTR_AudioSystem.Play(Scene.InstrumentDirector.currentInstrument.cue, Camera.main.transform, Vector3.zero, false, 7);
            note.Volume *= 0.6f;
#if DEBUG
            SRMP.Log($"Ping heard: {note.Active}");
#endif
        }

        private static bool IsHere(Ping ping) => ping.RegionSet == Scene.PlayerState.model.currRegionSetId; // the others are too far to look at

        private void Remove(byte player)
        {
            if (!m_Pings.TryGetValue(player, out var ping)) return;
            Destroy(ping.Mark.gameObject);
            m_Pings.Remove(player);
        }

        // After the camera has moved
        private void LateUpdate()
        {
            if (m_Pings.Count == 0) return;
            foreach (byte player in m_Pings.Where(p => Time.unscaledTime >= p.Value.End || !Globals.Players.ContainsKey(p.Key)).Select(p => p.Key).ToList()) Remove(player);

            var camera = Camera.main;
            var screen = (RectTransform)SRSingleton<HudUI>.Instance.uiContainer.transform;
            foreach (var ping in m_Pings.Values)
            {
                if (ping.Actor != null) ping.At = ping.Actor.transform.position;
                ping.Mark.gameObject.SetActive(IsHere(ping));
                ping.Text.text = $"{ping.Name}\n{Vector3.Distance(camera.transform.position, ping.At):0} m";
                ping.Mark.localPosition = screen.rect.min + Vector2.Scale(screen.rect.size, OnScreen(camera.WorldToViewportPoint(ping.At)));
            }
        }

        /// <summary>Where on the screen to show what the camera sees there, both from 0 to 1. What it doesn't see is shown at the edge, in its direction.</summary>
        private static Vector2 OnScreen(Vector3 seen)
        {
            var fromMiddle = new Vector2(seen.x - 0.5f, seen.y - 0.5f);
            if (seen.z < 0) fromMiddle = -fromMiddle; // behind the camera everything is upside down
            float beyond = Mathf.Max(Mathf.Abs(fromMiddle.x) / s_Edge.x, Mathf.Abs(fromMiddle.y) / s_Edge.y);
            if (beyond < 0.001f && seen.z < 0) return new Vector2(0.5f, 0.5f - s_Edge.y);
            return new Vector2(0.5f, 0.5f) + (beyond > 1 || seen.z < 0 ? fromMiddle / beyond : fromMiddle);
        }

#if DEBUG
        internal string ForTests() => string.Join(" | ", m_Pings.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value.Text.text.Replace('\n', ' ')}{(p.Value.Mark.gameObject.activeInHierarchy ? "" : " hidden")}"));
#endif
    }
}
