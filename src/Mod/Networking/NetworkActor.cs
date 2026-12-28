using DG.Tweening;
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkActor : MonoBehaviour
    {
        public int ID { get; internal set; }
        public byte Owner;
        public ushort Ident;
        public byte RegionSet;
        public bool IsLocal { get { return Owner == Globals.LocalID; } }
        public bool IsAskedFor { get { return m_Asked; } } // by us, without an answer yet
        public bool IsUsedUp; // about to be destroyed: never let go of, or its next owner could use it up again before it hears of the destroy
        public List<NetworkPlayer> KnownPlayers = new List<NetworkPlayer>();
        internal float ThrownAt = float.NegativeInfinity; // when another player shot it from their vacpack
        internal int OwedProduces; // how often this slime ate here and still has to produce for it, whoever owns it by then

        private Rigidbody m_Rigidbody;
        private RegionMember m_RegionMember;
        private const int RoundsToRest = 3; // this long within the sending threshold and it has stopped
        private byte m_NextOwner; // host only: who gets the actor once the guest that owns it has let go, or once its ranch has caught up
        private bool m_Asked; // for ownership, without an answer yet
        private Vector3 m_LastSentPosition;
        private Quaternion m_LastSentRotation;
        private int m_StillRounds;
        private bool m_SentAtRest;
        private readonly PlaybackBuffer m_Playback = new PlaybackBuffer();
        private Vector3 m_DrawnPosition;
        private Quaternion m_DrawnRotation;
        private RemoteSlimeCues m_Cues; // slimes only
        private Dictionary<SlimeEmotions.Emotion, float> m_PreviousEmotions = new Dictionary<SlimeEmotions.Emotion, float>();

        public Reproduce Reproduce;
        public SlimeEat SlimeEat;
        public ResourceCycle ResourceCycle;
        public DestroyPlortAfterTime DestroyPlortAfterTime;
        private TransformAfterTime m_Chick;
        private DestroyOnTouching m_DriesOut;
        private MaybeCullOnReenable m_Wild;

        /// <summary>When a hen breeds next or a chick grows up. Null for anything else.</summary>
        public AnimalModel AnimalModel { get { return Reproduce != null ? Reproduce.model : m_Chick != null ? m_Chick.model : null; } }

        private static readonly Dictionary<int, NetworkActor> s_ByObject = new Dictionary<int, NetworkActor>(); // those that have been awake

        /// <summary>
        /// The network part of the actor this component is on, or null. The same as GetComponent, but several times as fast:
        /// that searches all of a slime's components, and some patches ask for every slime in every physics step.
        /// </summary>
        public static NetworkActor Of(Component part)
        {
            return s_ByObject.TryGetValue(part.gameObject.GetInstanceID(), out var actor) ? actor : part.GetComponent<NetworkActor>();
        }

        private void OnDestroy()
        {
            s_ByObject.Remove(gameObject.GetInstanceID());
        }

        private void Awake()
        {
            s_ByObject[gameObject.GetInstanceID()] = this;
            m_Rigidbody = GetComponentInChildren<Rigidbody>();
            m_RegionMember = GetComponent<RegionMember>();
            Reproduce = GetComponent<Reproduce>();
            SlimeEat = GetComponent<SlimeEat>();
            ResourceCycle = GetComponent<ResourceCycle>();
            DestroyPlortAfterTime = GetComponent<DestroyPlortAfterTime>();
            m_Chick = GetComponent<TransformAfterTime>();
            m_DriesOut = GetComponent<DestroyOnTouching>();
            m_Wild = GetComponent<MaybeCullOnReenable>();
            if (GetComponent<SlimeAudio>() != null)
            {
                m_Cues = new RemoteSlimeCues(gameObject);
            }

            m_PreviousEmotions.Add(SlimeEmotions.Emotion.AGITATION, 0);
            m_PreviousEmotions.Add(SlimeEmotions.Emotion.FEAR, 0);
            m_PreviousEmotions.Add(SlimeEmotions.Emotion.HUNGER, 0);
        }

        private void OnEnable()
        {
            RestartPlayback(transform.position, transform.rotation); // waking from hibernation
            if (Owner == 0 && ID != 0) // whoever adds this part sets ID and Owner only after this has run
            {
                TakeOwnership();
            }
        }

        private void OnDisable()
        {
            if (IsLocal && !IsUsedUp)
            {
                if (m_RegionMember != null && m_RegionMember.hibernating && !(m_SentAtRest && Vector3.Distance(m_LastSentPosition, transform.position) < 0.01f))
                {
                    // It stays like this until someone comes near, so tell where while it still has an owner.
                    ActorPositionSender.Add(ID, transform.position, transform.rotation, true);
                    ActorPositionSender.SendAtRest();
                }
                DropOwnership();
            }
        }

        private void Update()
        {
            if (IsLocal)
            {
                if (ActorPositionSender.Due)
                {
                    if (ActorPositionSender.IsTurnOf(ID, m_RegionMember))
                    {
                        SendPose();
                    }

                    SendEmotions(0.1f);
                }
            }
            else
            {
                DrawFromBuffer();
            }
        }

        // Unless none of them changed by this much since the last time.
        private void SendEmotions(float change)
        {
            if (SlimeEat == null || (Utils.CloseEnoughForMe(SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.AGITATION), m_PreviousEmotions[SlimeEmotions.Emotion.AGITATION], change) &&
                Utils.CloseEnoughForMe(SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.FEAR), m_PreviousEmotions[SlimeEmotions.Emotion.FEAR], change) &&
                Utils.CloseEnoughForMe(SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.HUNGER), m_PreviousEmotions[SlimeEmotions.Emotion.HUNGER], change)))
            {
                return;
            }

            m_PreviousEmotions[SlimeEmotions.Emotion.AGITATION] = SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.AGITATION);
            m_PreviousEmotions[SlimeEmotions.Emotion.FEAR] = SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.FEAR);
            m_PreviousEmotions[SlimeEmotions.Emotion.HUNGER] = SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.HUNGER);

            new PacketActorEmotions()
            {
                ID = ID,
                Fear = m_PreviousEmotions[SlimeEmotions.Emotion.FEAR],
                Agitation = m_PreviousEmotions[SlimeEmotions.Emotion.AGITATION],
                Hunger = m_PreviousEmotions[SlimeEmotions.Emotion.HUNGER]
            }.Send();
        }

        /// <summary>The owner's slime feels like this now. A copy that sleeps here goes on from this moment when it wakes, not from when it fell asleep.</summary>
        public void SetEmotions(PacketActorEmotions packet)
        {
            var emotions = GetComponentInChildren<SlimeEmotions>(true);
            if (emotions != null)
            {
                emotions.model.emotionAgitation.currVal = packet.Agitation;
                emotions.model.emotionFear.currVal = packet.Fear;
                emotions.model.emotionHunger.currVal = packet.Hunger;
                emotions.lastUpdateTime = SRSingleton<SceneContext>.Instance.TimeDirector.WorldTime();
            }
        }

        // Small movements aren't sent, and a moving pose may get lost. So once it stops, its exact pose follows in a message that can't.
        private void SendPose()
        {
            var position = transform.position;
            var rotation = transform.rotation;
            var moved = Vector3.Distance(m_LastSentPosition, position);
            if (moved > 0.1f || Quaternion.Angle(m_LastSentRotation, rotation) > 1f)
            {
                m_StillRounds = 0;
                m_SentAtRest = false;
            }
            else if ((m_SentAtRest && moved < 0.01f) || ++m_StillRounds < RoundsToRest)
            {
                return;
            }
            else
            {
                m_StillRounds = 0;
                m_SentAtRest = true;
            }
            m_LastSentPosition = position;
            m_LastSentRotation = rotation;
            ActorPositionSender.Add(ID, position, rotation, m_SentAtRest);
        }

        private void DrawFromBuffer()
        {
            m_Playback.Draw(Time.unscaledDeltaTime, out var position, out var rotation, out _);
            // Physics still acts on its body, so one that stands still is put back when it was moved. Otherwise it is left alone, or it could never fall asleep.
            var place = transform;
            if (position != m_DrawnPosition || rotation != m_DrawnRotation || (place.position - position).sqrMagnitude > 1e-6f || Quaternion.Angle(place.rotation, rotation) > 0.1f)
            {
                m_DrawnPosition = position;
                m_DrawnRotation = rotation;
                place.SetPositionAndRotation(position, rotation);
                if (m_Rigidbody != null)
                {
                    m_Rigidbody.velocity = Vector3.zero;
                }
            }
            m_Cues?.Step(position, Time.unscaledDeltaTime);
#if DEBUG
            Debugging.ActorProbe.Sample(this);
#endif
        }

        private void RestartPlayback(Vector3 position, Quaternion rotation)
        {
            m_Playback.Restart(position, rotation);
            m_Cues?.Restart();
            m_LastSentPosition = position;
            m_LastSentRotation = rotation;
            m_StillRounds = 0;
            m_SentAtRest = false;
        }

        /// <summary>Puts the actor at this pose at once (spawn, region snapshot) and restarts playback from it.</summary>
        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            transform.position = position;
            transform.rotation = rotation;
            RestartPlayback(position, rotation);
            WakeFromHibernation();
        }

        /// <summary>Adds a position the owner sent, stamped with the owner's clock and the owner ID it believed it had.</summary>
        public void AddSample(double sendTime, byte owner, Vector3 position, Quaternion rotation)
        {
            if (owner != Owner)
            {
                return;
            }
            if (!isActiveAndEnabled)
            {
                transform.position = position; // hibernating: stay on the owner's latest pose so waking restarts playback from it
                transform.rotation = rotation;
            }
            WakeFromHibernation();
            if (!isActiveAndEnabled)
            {
                return;
            }
            if (m_Playback.Add(sendTime, position, rotation, 0, transform.position))
            {
                transform.position = position;
                transform.rotation = rotation;
            }
        }

        private void WakeFromHibernation()
        {
            if (m_RegionMember != null && m_RegionMember.hibernating)
            {
                m_RegionMember.UpdateRegionMembership(true);
            }
        }

        /// <summary>Asks for the actor. A guest owns it once the host says so, the host once the guest that owned it has let go.</summary>
        public void TakeOwnership()
        {
            if (m_Asked)
            {
                return;
            }

            m_Asked = true;
            if (Globals.IsServer)
            {
                GiveTo(Globals.LocalID);
            }
            else
            {
                new PacketActorOwner()
                {
                    ID = ID,
                    Owner = Globals.LocalID
                }.Send();
            }
        }

        /// <summary>
        /// Whether this game may use the object up (eat, store or plant it). If another game owns it, asks for it, so that a later try succeeds.
        /// </summary>
        public static bool Claim(GameObject obj)
        {
            var netActor = obj.GetComponent<NetworkActor>();
            if (netActor == null || netActor.IsLocal || (netActor.Owner == 0 && Globals.IsServer))
            {
                return true;
            }

            netActor.TakeOwnership();
            return false;
        }

        /// <summary>Tells the others how far a crop is, so that it ripens at the same time whoever owns it.</summary>
        public void SendResourceState()
        {
            new PacketActorResourceState()
            {
                ID = ID,
                State = (byte)ResourceCycle.model.state,
                ProgressTime = ResourceCycle.model.progressTime
            }.Send();
        }

        /// <summary>Lets go of the actor, for this next owner if it is known yet.</summary>
        public void DropOwnership(byte next = 0)
        {
            if (ResourceCycle != null && ResourceCycle.joint != null)
            {
                SendResourceState();
            }
            SendEmotions(0.01f);
            SetOwnership(next);

            new PacketActorOwner()
            {
                ID = ID,
                Owner = 0
            }.Send();
        }

        /// <summary>Host only: makes this player the owner. A guest that owns the actor has to let go first, so two games never use up the same actor.</summary>
        public void GiveTo(byte player)
        {
            if (player == Owner)
            {
                return;
            }
            if (player != Globals.LocalID && m_RegionMember != null && m_RegionMember.regions.Any(r => r.GetComponent<NetworkRegion>().IsCatchingUp))
            {
                m_NextOwner = player;
                return;
            }

            var packet = new PacketActorOwner()
            {
                ID = ID,
                Owner = player
            };
            if (Owner != Globals.LocalID && Globals.Players.TryGetValue(Owner, out var owner))
            {
                m_NextOwner = player;
                packet.Send(owner);
            }
            else
            {
                SetOwnership(player);
                packet.Send();
            }
        }

        /// <summary>Host only: the ranch it is on has caught up, so it goes to the guest that asked for it meanwhile.</summary>
        public void OnCaughtUp()
        {
            if (m_NextOwner != 0)
            {
                byte next = m_NextOwner;
                m_NextOwner = 0;
                GiveTo(next);
            }
        }

        /// <summary>Host only: the guest that owned the actor has let go or left.</summary>
        public void OnLetGo()
        {
            byte next = m_NextOwner != Globals.LocalID && Globals.Players.ContainsKey(m_NextOwner) ? m_NextOwner : (byte)0;
            m_NextOwner = 0;
            SetOwnership(next); // nobody: the host takes and announces it if it is near
            if (Owner == next)
            {
                new PacketActorOwner()
                {
                    ID = ID,
                    Owner = next
                }.Send();
            }
        }

        public void SetOwnership(byte id)
        {
            if (id != Owner)
            {
                NetworkActorFX.ClearMoods(this);
                RestartPlayback(transform.position, transform.rotation);
            }
            bool changed = id != Owner;
            Owner = id;
            m_Asked = false;

            if (Owner != Globals.LocalID)
            {
                if (SRSingleton<SceneContext>.Instance != null && SRSingleton<SceneContext>.Instance.Player != null) // the scene context is gone while the world unloads
                {
                    var weapon = SRSingleton<SceneContext>.Instance.Player.GetComponentInChildren<WeaponVacuum>();
                    if (weapon != null && weapon.held != null && weapon.held.GetComponent<NetworkActor>() != null && weapon.held.GetComponent<NetworkActor>().ID == ID)
                    {
                        weapon.DropAllVacced();
                    }
                }
            }
            else
            {
                if (m_Rigidbody != null)
                {
                    m_Rigidbody.velocity = Vector3.zero;
                }
            }

            if (changed && Owner != 0 && m_DriesOut != null && isActiveAndEnabled)
            {
                if (!IsLocal) m_DriesOut.destroyAt = double.PositiveInfinity;
                else m_DriesOut.UpdateDestroyTime(); // one that lies still touches nothing anew
            }

            if (Owner == 0 && isActiveAndEnabled) // hibernating disables the actor before it deactivates it
            {
                TakeOwnership();
            }

            if (m_Wild != null && m_Wild.model != null && SRSingleton<SceneContext>.Instance != null)
            {
                if (!isActiveAndEnabled) m_Wild.model.disabledAtTime = SRSingleton<SceneContext>.Instance.TimeDirector.WorldTime(); // somebody was near it until now
                else if (IsLocal) Globals.Announce(m_Wild.DoCullCheck);
            }
        }

        internal void OnDestroyEffect()
        {
            var slimeKey = GetComponentInChildren<SlimeKey>();
            if (slimeKey != null)
            {
                if (slimeKey.pickupFX != null)
                {
                    SRBehaviour.SpawnAndPlayFX(slimeKey.pickupFX, slimeKey.transform.position, slimeKey.transform.rotation);
                }
            }
            var destroyOnTouching = GetComponentInChildren<DestroyOnTouching>();
            if (destroyOnTouching != null)
            {
                if (destroyOnTouching.destroyFX != null)
                {
                    SRBehaviour.SpawnAndPlayFX(destroyOnTouching.destroyFX, destroyOnTouching.transform.position, destroyOnTouching.transform.rotation);
                }
            }
            var exchangeBreakOnImpact = GetComponentInChildren<ExchangeBreakOnImpact>();
            if (exchangeBreakOnImpact != null)
            {
                SRMP.Log("Exchange Box Broke!", "ACTOR");
                SRBehaviour.SpawnAndPlayFX(exchangeBreakOnImpact.breakFX, exchangeBreakOnImpact.gameObject.transform.position, exchangeBreakOnImpact.gameObject.transform.rotation);
            }
            var breakOnImpact = GetComponentInChildren<BreakOnImpactBase>();
            if (breakOnImpact != null)
            {
                SRBehaviour.SpawnAndPlayFX(breakOnImpact.breakFX, breakOnImpact.gameObject.transform.position, breakOnImpact.gameObject.transform.rotation);
            }
            var quicksilver = GetComponentInChildren<QuicksilverPlortCollector>();
            if (quicksilver != null)
            {
                if (quicksilver.destroyFX != null)
                {
                    SRBehaviour.SpawnAndPlayFX(quicksilver.destroyFX, quicksilver.transform.position, Quaternion.identity);
                }
                SECTR_AudioSystem.Play(quicksilver.onCollectionCue, quicksilver.transform.position, false);
            }
        }
    }
}
