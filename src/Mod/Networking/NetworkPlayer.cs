using Lidgren.Network;
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Regions;
using Newtonsoft.Json;
using SRMultiplayer;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public partial class NetworkPlayer : MonoBehaviour
    {
        public NetConnection Connection { get; internal set; }
        public Guid UUID { get; internal set; }

        public byte ID { get; internal set; }
        public string Username { get; internal set; }
        public bool IsLocal { get { return ID == Globals.LocalID; } }
        public List<string> Mods { get; set; }
        public List<DLCPackage.Id> DLCs { get; set; }

        public bool HasLoaded;
        public bool IsKnockedOut; // or in bed
        internal List<VacpackSlot> Vacpack;
        public RegionRegistry.RegionSetId CurrentRegionSet
        {
            get
            {
                return m_RegionSet;
            }
            set
            {
                m_RegionMember.actorModel.currRegionSetId = value;
                m_RegionSet = value;
            }
        }
        public QuicksilverEnergyGenerator CurrentGenerator
        {
            get
            {
                QuicksilverEnergyGenerator generator = null;
                foreach (var region in Globals.LocalPlayer.Regions)
                {
                    generator = region.GetComponent<QuicksilverEnergyGenerator>();
                    if (generator != null)
                    {
                        break;
                    }
                }
                return generator;
            }
        }

        private RegionRegistry.RegionSetId m_RegionSet;
        private RegionMember m_RegionMember;
        private Transform m_Label;
        private TextMesh m_LabelText;
        private float m_MovementUpdateTimer;
        private Vector3 m_ActualPosition; // where we render
        private float m_ActualRotation;
        private vp_FPCamera m_View;
        private float m_ActualWeaponY;
        private readonly PlaybackBuffer m_Playback = new PlaybackBuffer(); // other players' characters are drawn from this
        private float m_NewestWeaponAngle; // how far down the player looks in degrees, as last reported
        private bool m_PoseKnown; // from the player itself or its stored file
        private Animator m_Animator;
        private SECTR_PointSource m_VacAudio;
        private SECTR_PointSource m_JetpackAudio;
        private SECTR_AudioCue m_VacStartCue;
        private SECTR_AudioCue m_VacRunCue;
        private SECTR_AudioCue m_VacEndCue;
        private SECTR_AudioCue m_JetpackStartCue;
        private SECTR_AudioCue m_JetpackRunCue;
        private SECTR_AudioCue m_JetpackEndCue;
        private const float VacDrawLag = 0.5f; // the 0.2 s playback delay plus a 10 Hz sample
        private bool m_VacAudioActive;
        private float m_VacAudioStoppedAt = float.NegativeInfinity;
        private bool m_JetpackAudioActive;
        private Transform m_LeftHandTarget;
        private WeaponVacuum m_WeaponVacuum;
        private List<VacpackSlot> m_SentVacpack;

        public GameObject PlayerObj;
        public GameObject VacFX;
        public GameObject AirBurstFX;
        public GameObject ShootFX;
        public GameObject CaptureFX;
        public GameObject CaptureFailedFX;
        public Transform VacTransform;
        public List<NetworkRegion> Regions = new List<NetworkRegion>();
        public float airBurstRadius;
        public float airBurstPower;

        private void Update()
        {
            if (!HasLoaded || !Globals.ClientLoaded) return;

            if(IsLocal)
            {
                SendKnockedOutIfChanged();
                m_MovementUpdateTimer -= Time.deltaTime;
                if (m_MovementUpdateTimer <= 0 && m_WeaponVacuum != null)
                {
                    if (Vector3.Distance(m_ActualPosition, SRSingleton<SceneContext>.Instance.Player.transform.position) > 0.1f || 
                        !Utils.CloseEnoughForMe(m_ActualRotation, SRSingleton<SceneContext>.Instance.Player.transform.eulerAngles.y, 0.1f) ||
                        !Utils.CloseEnoughForMe(m_ActualWeaponY, m_View.Pitch, 0.1f)) // not the vacpack's own angle: it sways while the player stands still
                    {
                        m_ActualPosition = SRSingleton<SceneContext>.Instance.Player.transform.position;
                        m_ActualRotation = SRSingleton<SceneContext>.Instance.Player.transform.eulerAngles.y;
                        m_ActualWeaponY = m_View.Pitch;

                        m_MovementUpdateTimer = 0.1f;
                        new PacketPlayerPosition()
                        {
                            ID = Globals.LocalID,
                            Position = SRSingleton<SceneContext>.Instance.Player.transform.position,
                            Rotation = SRSingleton<SceneContext>.Instance.Player.transform.eulerAngles.y,
                            RegionSet = (byte)SRSingleton<SceneContext>.Instance.PlayerState.model.currRegionSetId,
                            WeaponY = m_ActualWeaponY,
                            SendTime = PlaybackBuffer.OwnerNow
                        }.Send(NetDeliveryMethod.ReliableSequenced, ID); // the last position always arrives, older ones never hold anything up; every player has a channel
                    }
                    m_Animator.SetFloat("MoveX", SRInput.Actions.horizontal);
                    m_Animator.SetFloat("MoveY", SRInput.Actions.vertical);
                }
                if (Globals.IsClient) SendVacpackIfChanged();
            }
            else
            {
                if (m_Label != null)
                {
                    m_Label.rotation = Quaternion.LookRotation(m_Label.position - Camera.main.transform.position);
                    string text = Ai.AiStatus.NameTag(this);
                    if (m_LabelText.text != text) m_LabelText.text = text;
                }

                m_Playback.Draw(Time.unscaledDeltaTime, out var position, out var rotation, out var weaponAngle);
                transform.position = position;
                transform.rotation = rotation;

                if (m_Animator != null)
                {
                    m_ActualWeaponY = WeaponAnimatorValue(weaponAngle);
                    m_Animator.SetFloat("WeaponY", m_ActualWeaponY);
                }
            }
        }

#if DEBUG
        internal float AimForTests => m_ActualWeaponY;
        internal bool VacHeardForTests => m_VacAudioActive;
        internal double BehindForTests => m_Playback.BehindForTests;
#endif

        private void OnAnimatorIK()
        {
            if(m_Animator != null && m_LeftHandTarget != null)
            {
                m_Animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 1);
                m_Animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 1);
                m_Animator.SetIKPosition(AvatarIKGoal.LeftFoot, m_LeftHandTarget.position);
                m_Animator.SetIKRotation(AvatarIKGoal.LeftFoot, m_LeftHandTarget.rotation);
            }
        }

        private static float WeaponAnimatorValue(float angle)
        {
            if (angle > 180)
                angle -= 360;

            return (1 - (Mathf.InverseLerp(-90, 90, angle) * 2)) + 0.1f;
        }

        /// <summary>Sends this player's position again although it stands still, for someone who just loaded in.</summary>
        internal void AnnouncePosition()
        {
            m_ActualPosition = Vector3.positiveInfinity;
        }

        /// <summary>Adds a pose this player sent, stamped with its own clock.</summary>
        public void AddSample(double sendTime, Vector3 position, float rotation, float weaponAngle)
        {
            m_NewestWeaponAngle = weaponAngle;
            m_PoseKnown = true;
            if (m_Playback.Add(sendTime, position, Quaternion.Euler(0, rotation, 0), weaponAngle, transform.position))
            {
                transform.position = position;
                transform.eulerAngles = new Vector3(0, rotation, 0);
            }
        }

        /// <summary>Puts the character at this pose at once and restarts playback from it.</summary>
        public void PlaceAt(Vector3 position, float rotation, float weaponAngle)
        {
            transform.position = position;
            transform.eulerAngles = new Vector3(0, rotation, 0);
            m_NewestWeaponAngle = weaponAngle;
            m_PoseKnown = true;
            m_ActualWeaponY = WeaponAnimatorValue(weaponAngle);
            m_Playback.Restart(position, transform.rotation, weaponAngle);
        }

        internal void Spawn()
        {
            SRMP.Log("Spawning " + Username);

            PlayerObj = GameObject.Instantiate(Globals.BeatrixModel);
            PlayerObj.transform.SetParent(transform);
            PlayerObj.transform.localPosition = Vector3.zero;

            m_Animator = PlayerObj.GetComponentInChildren<Animator>();
            m_Animator.runtimeAnimatorController = Globals.BeatrixController;
            m_Animator.applyRootMotion = false;

            StartCoroutine(SetupAnimator());

            m_WeaponVacuum = SRSingleton<SceneContext>.Instance.player.GetComponentInChildren<WeaponVacuum>();
            m_View = SRSingleton<SceneContext>.Instance.player.GetComponentInChildren<vp_FPCamera>();

            if (!IsLocal)
            {
                var barrel = PlayerObj.transform.FindDisabled("bone_barrel");
                var handle = PlayerObj.transform.FindDisabled("bone_handle");
                VacTransform = new GameObject("VacTransform").transform;
                VacTransform.SetParent(barrel, false);
                VacTransform.localEulerAngles = new Vector3(90, 0, 0);

                handle.localPosition = new Vector3(0.0092f, -0.00916f, 0.01449f);
                m_LeftHandTarget = new GameObject("LeftHandTarget").transform;
                m_LeftHandTarget.SetParent(handle, false);
                m_LeftHandTarget.localPosition = new Vector3(0.0174f, -0.0024f, -0.0045f);
                m_LeftHandTarget.localEulerAngles = new Vector3(27.636f, 72.67101f, -15.03f);

                var energyJetpack = SRSingleton<SceneContext>.Instance.player.GetComponentInChildren<EnergyJetpack>();
                m_JetpackAudio = energyJetpack.jetpackAudio.CopyComponent(PlayerObj);
                m_JetpackStartCue = energyJetpack.jetpackStartCue;
                m_JetpackRunCue = energyJetpack.jetpackRunCue;
                m_JetpackEndCue = energyJetpack.jetpackEndCue;
                
                m_VacAudio = m_WeaponVacuum.vacAudio.CopyComponent(PlayerObj);
                m_VacStartCue = m_WeaponVacuum.vacStartCue;
                m_VacRunCue = m_WeaponVacuum.vacRunCue;
                m_VacEndCue = m_WeaponVacuum.vacEndCue;

                airBurstPower = m_WeaponVacuum.airBurstPower;
                airBurstRadius = m_WeaponVacuum.airBurstRadius;

                AirBurstFX = m_WeaponVacuum.airBurstFX;
                CaptureFailedFX = m_WeaponVacuum.captureFailedFX;
                CaptureFX = m_WeaponVacuum.captureFX;
                ShootFX = m_WeaponVacuum.shootFX;
                VacFX = GameObject.Instantiate(m_WeaponVacuum.vacFX, VacTransform, false);
                VacFX.transform.localScale = new Vector3(.05f, .05f, .05f);
                VacFX.transform.localPosition = new Vector3(0, 0, 0);

                var realMarker = SRSingleton<SceneContext>.Instance.player.GetComponent<PlayerDisplayOnMap>();
                m_RegionMember = PlayerObj.AddComponent<RegionMember>();
                var mapDisplay = PlayerObj.AddComponent<NetworkPlayerDisplayOnMap>();
                m_RegionMember.canHibernate = false;
                m_RegionMember.actorModel = new PlayerModel();

                mapDisplay.Player = this;
                mapDisplay.Member = m_RegionMember;
                mapDisplay.markerPrefab = realMarker.markerPrefab;
                mapDisplay.HideInFog = realMarker.HideInFog;

                var label = new GameObject("PlayerLabel");
                var textMesh = m_LabelText = label.AddComponent<TextMesh>();
                textMesh.richText = false; // names come from the network
                textMesh.text = Username;
                textMesh.characterSize = 0.2f;
                textMesh.anchor = TextAnchor.MiddleCenter;
                textMesh.alignment = TextAlignment.Center;
                textMesh.fontSize = 24;

                label.transform.SetParent(PlayerObj.transform);
                label.transform.localPosition = new Vector3(0, 3, 0);
                label.transform.localScale *= 0.5f;

                m_Label = label.transform;
                foreach (var collider in PlayerObj.GetComponentsInChildren<Collider>())
                {
                    collider.enabled = false;
                }
                var col = PlayerObj.AddComponent<CapsuleCollider>();
                col.height = 2;
                col.center = new Vector3(0, 1.2f, 0);
                if (Ai.AiGame.Active) PlayerObj.layer = vp_Layer.Player; // the AI player walks through the others, as they would be in its way too often
            }
            else
            {
                PlayerObj.transform.localEulerAngles = new Vector3(0, 0, 0);
                foreach (var renderer in PlayerObj.GetComponentsInChildren<Renderer>())
                {
                    renderer.enabled = false;
                }
                foreach (var collider in PlayerObj.GetComponentsInChildren<Collider>())
                {
                    collider.enabled = false;
                }

            }

            PlayerObj.SetActive(true);
        }

        private void SendKnockedOutIfChanged()
        {
            bool knockedOut = LockOnDeath.Instance.Locked() || LockOnDeath.Instance.GetComponent<PlayerDeathHandler>().deathInProgress;
            if (knockedOut == IsKnockedOut) return;
            IsKnockedOut = knockedOut;
            new PacketPlayerFX()
            {
                ID = ID,
                Type = (byte)PacketPlayerFX.FXType.KnockedOut,
                Enable = knockedOut
            }.Send();
        }

        /// <summary>Whether the character stands in one of these cells of the world.</summary>
        public bool IsInOneOf(List<Region> cells) => m_RegionMember.regions.Any(cells.Contains);

        // Checked every frame, so a guest who quits right after vacuuming has already sent the change.
        private void SendVacpackIfChanged()
        {
            var state = SRSingleton<SceneContext>.Instance.PlayerState;
            if (m_SentVacpack != null && VacpackSlot.Unchanged(state, m_SentVacpack)) return;
            m_SentVacpack = VacpackSlot.Capture(state);
            new PacketPlayerVacpack() { Slots = JsonConvert.SerializeObject(m_SentVacpack) }.Send();
        }

        /// <summary>Where the host keeps each guest's position and vacpack for the game being played.</summary>
        internal static string SaveFolder => Path.Combine(SRMP.ModDataPath, SRSingleton<GameContext>.Instance.AutoSaveDirector.SavedGame.GetName());

        private static string SavePath(Guid guest) => Path.Combine(SaveFolder, guest + ".json");

        /// <summary>
        /// The guests as they were when they left, waiting for the world's next save. Guests are only written together with the
        /// world: after a crash, whatever they moved between their vacpack and the world is then in one of the two, and only once.
        /// </summary>
        internal static readonly Dictionary<Guid, NetworkPlayerSave> Unsaved = new Dictionary<Guid, NetworkPlayerSave>();

        internal void Remember()
        {
            if (!m_PoseKnown) return; // here for the first time and gone again before saying where: they start like any new guest next time

            Unsaved[UUID] = new NetworkPlayerSave()
            {
                LastUsername = Username,
                RegionSet = (byte)CurrentRegionSet,
                WeaponY = m_NewestWeaponAngle,
                PositionX = transform.position.x,
                PositionY = transform.position.y,
                PositionZ = transform.position.z,
                Rotation = transform.eulerAngles.y,
                Vacpack = Vacpack
            };
        }

        /// <summary>Remembers every guest in the game. One who is still loading hasn't had their stored vacpack read yet: remembering them would wipe it.</summary>
        internal static void RememberAll()
        {
            foreach (var player in Globals.Players.Values)
            {
                if (player != null && !player.IsLocal && player.HasLoaded) player.Remember();
            }
        }

        /// <summary>Stores the guests, right after the world was saved. One that can't be written waits for the next save.</summary>
        internal static void SaveAll()
        {
            RememberAll();
            foreach (var guest in Unsaved.ToList())
            {
                try
                {
                    SafeFile.WriteAllText(SavePath(guest.Key), JsonConvert.SerializeObject(guest.Value));
                    Unsaved.Remove(guest.Key);
                }
                catch (Exception e)
                {
                    SRMP.Log($"Couldn't save {guest.Value.LastUsername}: {e}");
                }
            }
        }

        internal void Load()
        {
            var path = SavePath(UUID);
            if (!Unsaved.TryGetValue(UUID, out var playerSave)) playerSave = ReadSave(path) ?? ReadSave(SafeFile.BackupOf(path));
            if (playerSave == null) return;

            PlaceAt(new Vector3(playerSave.PositionX, playerSave.PositionY, playerSave.PositionZ), playerSave.Rotation, playerSave.WeaponY);
            CurrentRegionSet = (RegionRegistry.RegionSetId)playerSave.RegionSet;
            Vacpack = playerSave.Vacpack;
            // Sent before PacketPlayerLoaded on the same ordered channel: the guest applies it before it starts reporting its own vacpack.
            if (Vacpack != null)
            {
                new PacketPlayerVacpack() { Slots = JsonConvert.SerializeObject(Vacpack) }.Send(this);
            }

            new PacketPlayerTeleport()
            {
                ID = ID,
                Position = transform.position,
                Rotation = transform.eulerAngles.y,
                WeaponY = m_NewestWeaponAngle,
                RegionSet = (byte)CurrentRegionSet,
                OnLoad = true
            }.Send(this);
        }

        /// <summary>Reads a stored guest, or null if there is none. A file that can't be read is set aside, never overwritten.</summary>
        private static NetworkPlayerSave ReadSave(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                return JsonConvert.DeserializeObject<NetworkPlayerSave>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                var aside = SafeFile.AsideOf(path);
                SRMP.Log($"Couldn't read {path}, keeping it as {aside}: {e.Message}");
                File.Move(path, aside);
                return null;
            }
        }

        internal void OnLeft()
        {
            foreach (var netRegion in Globals.Regions.Values)
            {
                if (netRegion.Owner == ID)
                {
                    netRegion.OnLetGo();
                }
                netRegion.RemovePlayer(this);
            }
            Globals.Actors.RemoveDestroyed();
            foreach (var netActor in Globals.Actors.Values)
            {
                if (netActor.Owner == ID)
                {
                    netActor.OnLetGo();
                }
                netActor.KnownPlayers.Remove(this);
            }
        }

        public void Airburst()
        {
            Vector3 position = VacTransform.position;
            foreach (Collider collider in Physics.OverlapSphere(position, airBurstRadius))
            {
                if (collider && collider.GetComponent<Rigidbody>() != null && collider.gameObject != gameObject)
                {
                    Identifiable component = collider.gameObject.GetComponent<Identifiable>();
                    if (component != null && (Identifiable.IsSlime(component.id) || component.id == Identifiable.Id.PLAYER) && Vector3.Dot(VacTransform.transform.up, collider.gameObject.transform.position - VacTransform.transform.position) > 0f)
                    {
                        Rigidbody component2 = collider.GetComponent<Rigidbody>();
                        if (component.id == Identifiable.Id.PLAYER)
                        {
                            vp_FPController playerComponent = collider.gameObject.GetComponent<vp_FPController>();
                            Vector3 a = component2.position - position;
                            float magnitude = a.magnitude;
                            a.Normalize();
                            float num = 1f - Mathf.Max(2f, magnitude) / airBurstRadius;
                            var force = a * ((airBurstPower * component2.mass) * num * num);
                            playerComponent.AddForce(force * 0.001f);
                        }
                        else
                        {
                            PhysicsUtil.SoftExplosionForce(airBurstPower * component2.mass, position, airBurstRadius, component2);
                        }
                    }
                }
            }
            GameObject.Instantiate(AirBurstFX, Vector3.zero, Quaternion.identity).transform.SetParent(VacTransform, false);
        }

        /// <summary>Running, or stopped within <see cref="VacDrawLag"/>: the slimes it pulled are still being drawn that far behind.</summary>
        internal bool VacActive { get { return m_VacAudioActive || Time.unscaledTime - m_VacAudioStoppedAt < VacDrawLag; } }

        internal void SetVacAudio(bool active)
        {
            if (active && !m_VacAudioActive)
            {
                m_VacAudio.Cue = m_VacStartCue;
                m_VacAudio.Play();
                m_VacAudio.Cue = m_VacRunCue;
                m_VacAudio.Play();
            }
            else if (!active && m_VacAudioActive)
            {
                m_VacAudio.Cue = m_VacEndCue;
                m_VacAudio.Play();
                m_VacAudioStoppedAt = Time.unscaledTime;
            }
            m_VacAudioActive = active;
        }

        internal void SetJetpackAudio(bool active)
        {
            if (active && !m_JetpackAudioActive)
            {
                m_JetpackAudio.Cue = m_JetpackStartCue;
                m_JetpackAudio.Play();
                m_JetpackAudio.Cue = m_JetpackRunCue;
                m_JetpackAudio.Play();
            }
            else if (!active && m_JetpackAudioActive)
            {
                m_JetpackAudio.Cue = m_JetpackEndCue;
                m_JetpackAudio.Play();
            }
            m_JetpackAudioActive = active;
        }

        public override bool Equals(object other)
        {
            if (other == null || !(other is NetworkPlayer)) return false;

            return ((NetworkPlayer)other).ID == ID;
        }

        public override int GetHashCode()
        {
            return ID.GetHashCode();
        }

        public override string ToString()
        {
            return $"{Username} ({ID})";
        }
    }
}
