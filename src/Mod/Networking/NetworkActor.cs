using DG.Tweening;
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
        public List<NetworkPlayer> KnownPlayers = new List<NetworkPlayer>();
        internal int OwedProduces; // how often this slime ate here and still has to produce for it, whoever owns it by then

        private Rigidbody m_Rigidbody;
        private RegionMember m_RegionMember;
        private const int RoundsToRest = 3; // this long within the sending threshold and it has stopped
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
            if (IsLocal)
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

                    if (SlimeEat != null &&
                        (!Utils.CloseEnoughForMe(SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.AGITATION), m_PreviousEmotions[SlimeEmotions.Emotion.AGITATION], 0.1f) ||
                        !Utils.CloseEnoughForMe(SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.FEAR), m_PreviousEmotions[SlimeEmotions.Emotion.FEAR], 0.1f) ||
                        !Utils.CloseEnoughForMe(SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.HUNGER), m_PreviousEmotions[SlimeEmotions.Emotion.HUNGER], 0.1f)))
                    {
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
                }
            }
            else
            {
                DrawFromBuffer();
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

        public void TakeOwnership()
        {
            if (Globals.IsServer)
            {
                SetOwnership(Globals.LocalID);
            }

            new PacketActorOwner()
            {
                ID = ID,
                Owner = Globals.LocalID
            }.Send();
        }

        public void DropOwnership()
        {
            SetOwnership(0);

            new PacketActorOwner()
            {
                ID = ID,
                Owner = 0
            }.Send();
        }

        public void SetOwnership(byte id)
        {
            if (id != Owner)
            {
                NetworkActorFX.ClearMoods(this);
                RestartPlayback(transform.position, transform.rotation);
            }
            Owner = id;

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

            if (Owner == 0 && gameObject.activeInHierarchy)
            {
                TakeOwnership();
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
