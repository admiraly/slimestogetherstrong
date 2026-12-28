using System.Collections;
using System.Linq;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using TMPro;
using UnityEngine;

namespace SRMultiplayer.Features
{
    /// <summary>
    /// Takes the player home or to another player, three seconds after they chose it on the map. Not out of Nimble Valley or the Slimulation and
    /// not into them, which have rules of their own for who enters and leaves. Where to arrive is up to the game of the player who is visited:
    /// only there is the world around them loaded.
    /// </summary>
    public class Teleport : MonoBehaviour
    {
        private enum State { None, Counting, Asked }

        public enum Place : byte { Anywhere, NimbleValley, Slimulation }

        private const float CountSeconds = 3, AnswerSeconds = 10, MessageSeconds = 4;
        private const float Beside = 1.5f; // how far from the other player to arrive
        private const int Obstacles = vp_Layer.Mask.ExternalBlockers; // what the game lets the player stand on

        private State m_State;
        private byte? m_Friend; // null: home
        private string m_Name;
        private float m_Until;
        private TMP_Text m_Label;
        private float m_LabelUntil;
        private vp_FPController m_Controller;
        private Vector3 m_Stood; // where the player here last had safe ground under their feet
        private RegionRegistry.RegionSetId m_StoodIn = RegionRegistry.RegionSetId.UNSET;

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        public static Teleport Instance => SRSingleton<Map>.Instance.GetComponent<Teleport>();

        public bool IsBusy => m_State != State.None;

        /// <summary>Whether the last teleport took the player there.</summary>
        public bool HasArrived { get; private set; }

        /// <summary>Starts the countdown, also when another one is running.</summary>
        public void Go(byte? friend)
        {
            HasArrived = false;
            if (Obstacle(friend) != null) return;
            m_State = State.Counting;
            m_Friend = friend;
            m_Name = friend == null ? null : Globals.Players[friend.Value].Username;
            m_Until = Time.time + CountSeconds;
        }

        /// <summary>What the player is told if it isn't possible now, or null if it is.</summary>
        public static string Obstacle(byte? friend)
        {
            if (Here != Place.Anywhere) return $"No teleporting from {NameOf(Here)}";
            if (friend == null) return null;
            var player = Globals.Players[friend.Value];
            var there = Of(player.CurrentRegionSet, player.PlayerObj.GetComponent<NetworkPlayerDisplayOnMap>().GetCurrentZone());
            return there == Place.Anywhere ? null : $"{player.Username} is in {NameOf(there)}";
        }

        private static Place Here => Scene.PlayerState.GetAmmoMode() == PlayerState.AmmoMode.NIMBLE_VALLEY ? Place.NimbleValley :
            Of(Scene.PlayerState.model.currRegionSetId, Scene.Player.GetComponent<PlayerZoneTracker>().GetCurrentZone());

        private static Place Of(RegionRegistry.RegionSetId regionSet, ZoneDirector.Zone zone) =>
            zone == ZoneDirector.Zone.VALLEY ? Place.NimbleValley : regionSet == RegionRegistry.RegionSetId.SLIMULATIONS ? Place.Slimulation : Place.Anywhere; // Mochi's ranch is in the valley's region set too

        private static string NameOf(Place place) => place == Place.NimbleValley ? "Nimble Valley" : "the Slimulation";

        private void Start()
        {
            m_Controller = Scene.Player.GetComponent<vp_FPController>();
        }

        private void Update()
        {
            if (m_Controller.GroundedNonMountain)
            {
                m_Stood = m_Controller.m_GroundHit.point;
                m_StoodIn = Scene.PlayerState.model.currRegionSetId;
            }

            if (m_State != State.None) Proceed();
            if (m_Label != null && Time.time >= m_LabelUntil) m_Label.enabled = false;
        }

        private void Proceed()
        {
            if (m_Friend != null && !(Globals.Players.TryGetValue(m_Friend.Value, out var friend) && friend.HasLoaded))
            {
                Stop($"{m_Name} has left");
                return;
            }
            string obstacle = Obstacle(m_Friend);
            if (obstacle != null || LockOnDeath.Instance.Locked() || Scene.Player.GetComponent<PlayerDeathHandler>().deathInProgress)
            {
                Stop(obstacle ?? "Teleport cancelled");
            }
            else if (m_State == State.Counting && Time.time < m_Until)
            {
                Say($"Teleporting {(m_Friend == null ? "home" : "to " + m_Name)} in {Mathf.CeilToInt(m_Until - Time.time)}", 0.5f);
            }
            else if (m_Friend == null)
            {
                ArriveHome();
            }
            else if (m_State == State.Counting)
            {
                m_State = State.Asked;
                m_Until = Time.time + AnswerSeconds;
                var ask = new PacketTeleportAsk() { Visitor = Globals.LocalID, Friend = m_Friend.Value };
                if (Globals.IsServer) ask.Send(Globals.Players[ask.Friend]);
                else ask.Send();
            }
            else if (Time.time < m_Until)
            {
                Say($"Teleporting to {m_Name}...", 0.5f);
            }
            else
            {
                Stop($"{m_Name} can't be reached right now");
            }
        }

        /// <summary>The game of the player to visit says where to arrive.</summary>
        internal void OnAnswer(PacketTeleportAnswer answer)
        {
            if (m_State != State.Asked || m_Friend != answer.Friend) return; // too late
            if (answer.Place != (byte)Place.Anywhere) Stop($"{m_Name} is in {NameOf((Place)answer.Place)}");
            else if (Obstacle(null) == null) Arrive(answer.Position, answer.Rotation, (RegionRegistry.RegionSetId)answer.RegionSet, "to another player");
        }

        /// <summary>Another player comes here: where they arrive.</summary>
        internal PacketTeleportAnswer Answer(byte visitor)
        {
            var player = Scene.Player.transform;
            var answer = new PacketTeleportAnswer() { Visitor = visitor, Friend = Globals.LocalID, Place = (byte)Here, RegionSet = (byte)Scene.PlayerState.model.currRegionSetId };
            var stood = m_StoodIn == Scene.PlayerState.model.currRegionSetId ? m_Stood : player.position; // not in the air, where there may be nothing below
            answer.Position = PlaceBeside(stood, player.eulerAngles.y, visitor);
            var view = stood - answer.Position; // the visitor looks at them
            answer.Rotation = view == Vector3.zero ? player.eulerAngles.y : Quaternion.LookRotation(view).eulerAngles.y;
            return answer;
        }

        internal void ArriveHome()
        {
            m_Friend = null;
            var home = Scene.GetWakeUpDestination();
            Arrive(home.transform.position, home.transform.eulerAngles.y, home.GetRegionSetId(), "home");
            if (Globals.IsClient || Globals.Players.Values.Any(p => !p.IsLocal && Vector3.Distance(p.transform.position, home.transform.position) < 1)) StartCoroutine(StepAside(home.transform));
        }

        // Two characters in the same place push each other away. So guests arrive next to home, and the host as well if someone is there, once the ground is loaded
        private IEnumerator StepAside(Transform home)
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            m_Controller.SetPosition(PlaceBeside(home.position, home.eulerAngles.y, Globals.LocalID));
        }

        // On the ground next to it with nothing in between, or else the same place. Each visitor has another side that is tried first
        private static Vector3 PlaceBeside(Vector3 stood, float facing, byte visitor)
        {
            for (int side = 0; side < 4; side++)
            {
                var way = Quaternion.Euler(0, facing + 90 * (visitor + side), 0) * Vector3.forward;
                if (Physics.CapsuleCast(stood + Vector3.up * 0.8f, stood + Vector3.up * 1.6f, 0.4f, way, Beside, Obstacles, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Raycast(stood + way * Beside + Vector3.up, Vector3.down, out var ground, 1.5f, Obstacles, QueryTriggerInteraction.Ignore) &&
                    ground.normal.y > 0.8f && ground.rigidbody == null && ground.collider.gameObject.layer != vp_Layer.Mountains) return ground.point;
            }
            return stood;
        }

        /// <summary>For the AI player: it has something else to do now.</summary>
        internal void Cancel() => m_State = State.None;

        /// <summary>For the AI player: to this place at once. The ground there may still have to load.</summary>
        internal void ArriveAt(Vector3 place, RegionRegistry.RegionSetId regionSet)
        {
            if (Obstacle(null) == null) Arrive(place, Scene.Player.transform.eulerAngles.y, regionSet, "to " + place);
            else HasArrived = false;
        }

        private void Arrive(Vector3 position, float rotation, RegionRegistry.RegionSetId regionSet, string where)
        {
            m_State = State.None;
            HasArrived = true;
            if (m_Label != null) m_Label.enabled = false;

            // The game counts the waters that the player's eyes enter and leave, and doesn't notice them leave one that is put to sleep right
            // then: they would stay under water. So they leave all of them here, and enter anew where they arrive.
            var eyes = Scene.Player.GetComponentInChildren<ViewUnderwaterTrigger>();
            var senses = eyes.GetComponent<Collider>();
            senses.enabled = false;
            Scene.AmbianceDirector.ExitAllLiquid();
            eyes.playerEvents.Underwater.TryStop();
            Scene.Player.GetComponent<TeleportablePlayer>().TeleportTo(position, regionSet, new Vector3(0, rotation, 0));
            senses.enabled = true;
            SRMP.Log("Teleported " + where);
        }

        private void Stop(string message)
        {
            m_State = State.None;
            Say(message, MessageSeconds);
        }

        private void Say(string text, float seconds)
        {
            if (m_Label == null)
            {
                var original = SRSingleton<HudUI>.Instance.currencyText;
                m_Label = Instantiate(original, SRSingleton<HudUI>.Instance.uiContainer.transform, false);
                m_Label.name = "SlimesTogetherTeleport";
                m_Label.richText = false; // names come from the network
                m_Label.enableWordWrapping = false;
                m_Label.alignment = TextAlignmentOptions.Center;
                var place = m_Label.rectTransform;
                place.anchorMin = place.anchorMax = new Vector2(0.5f, 0.7f);
                place.pivot = new Vector2(0.5f, 0.5f);
                place.anchoredPosition = Vector2.zero;
            }
            m_Label.enabled = true;
            m_Label.text = text;
            m_LabelUntil = Time.time + seconds;
        }

#if DEBUG
        internal string ForTests() => $"{m_State} {(m_Label != null && m_Label.enabled ? m_Label.text : "-")}";
#endif
    }
}
