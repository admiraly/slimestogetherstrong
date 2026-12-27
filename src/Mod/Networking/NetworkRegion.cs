using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkRegion : MonoBehaviour
    {
        public Region Region;
        public RanchCellFastForwarder FastForwarder;
        public GlitchImpostoDirector Disguises; // only parts of the Slimulation have them

        public int ID;
        public byte Owner;
        public bool IsLocal { get { return Owner == Globals.LocalID; } }
        public List<NetworkPlayer> Players = new List<NetworkPlayer>();
        public Action OnBecameOwner;

        public void AddPlayer(NetworkPlayer player)
        {
            if (Players.Contains(player)) return;

            if (Players.Count == 0 && FastForwarder != null)
            {
                SRSingleton<GameContext>.Instance.StartCoroutine(FastForwarder.OnFastForward());
            }
            if (Players.Count == 0 && Disguises != null) Slimulation.OnHibernationChanged(Disguises, false);
            Players.Add(player);
            foreach (var pod in GetComponentsInChildren<NetworkTreasurePod>(true)) pod.HandOut();
            foreach (var column in GetComponentsInChildren<NetworkFireColumn>(true).Where(c => c.IsBurning)) column.ShowTo(player);
            player.Regions.Add(this);
            if (player.Connection != null)
            {
                var netActors = Region.members.Data.Select(m => m?.GetComponent<NetworkActor>()).Where(a => a != null && !a.KnownPlayers.Contains(player)).ToList();
                foreach (var netActor in netActors)
                {
                    netActor.KnownPlayers.Add(player);
                }
                new PacketActors()
                {
                    Actors = netActors.Select(a => new PacketActors.ActorData()
                    {
                        ID = a.ID,
                        Ident = a.Ident,
                        RegionSet = a.RegionSet,
                        Owner = a.Owner,
                        Position = a.transform.position,
                        Rotation = a.transform.rotation,
                        AnimalModel = a.Reproduce != null ? a.Reproduce.model : null,
                        PlortDestroyTime = a.DestroyPlortAfterTime != null ? a.DestroyPlortAfterTime.plortModel?.destroyTime : null,
                        SlimeModel = a.SlimeEat != null ? a.SlimeEat.slimeModel : null,
                        ProduceModel = a.ResourceCycle != null ? a.ResourceCycle.model : null
                    }).ToList()
                }.Send(player);
                SpawnResourceStates().Send(player);
                //SRMP.Log($"{player} loaded into {name} with {netActors.Count} unknown network actors ({Region.members.GetCount()} actors total)");
            }
        }

        public void RemovePlayer(NetworkPlayer player)
        {
            if (Players.Contains(player))
            {
                Players.Remove(player);
                player.Regions.Remove(this);
                //SRMP.Log($"{player} unloaded {name}");

                if (Players.Count == 0 && FastForwarder != null)
                {
                    FastForwarder.model.hibernationTime = new double?(SRSingleton<SceneContext>.Instance.TimeDirector.WorldTime());
                }
                if (Players.Count == 0 && Disguises != null) Slimulation.OnHibernationChanged(Disguises, true);
            }
        }

        /// <summary>
        /// Runs the action with the region's objects active, so what it creates there wakes up too. The region isn't loaded
        /// by this: nobody takes it over, and a sleeping ranch keeps the time it has to catch up on.
        /// </summary>
        public static void WhileAwake(NetworkRegion netRegion, Action action)
        {
            var root = netRegion?.Region.root;
            if (root == null || root.activeSelf)
            {
                action();
                return;
            }
            root.SetActive(true);
            try
            {
                action();
            }
            finally
            {
                root.SetActive(false);
            }
        }

        /// <summary>Asks for the region. A guest owns it once the host says so, the host once the guest that owned it has let go.</summary>
        public void TakeOwnership()
        {
            if (Globals.IsServer && Owner == 0)
            {
                SetOwnership(Globals.LocalID);
            }

            new PacketRegionOwner()
            {
                ID = ID,
                Owner = Globals.LocalID
            }.Send();
        }

        /// <summary>What the next owner needs to carry on with the gardens and patches here.</summary>
        public PacketSpawnResources SpawnResourceStates()
        {
            return new PacketSpawnResources()
            {
                SpawnResources = GetComponentsInChildren<NetworkSpawnResource>(true).Where(s => s.IsReady).Select(s => s.GetState()).ToList()
            };
        }

        /// <summary>Lets go of the region, for this next owner if it is known yet.</summary>
        public void DropOwnership(byte next = 0)
        {
            SpawnResourceStates().Send();
            SetOwnership(next);

            new PacketRegionOwner()
            {
                ID = ID,
                Owner = 0
            }.Send();
        }

        /// <summary>Host only: the guest that owned the region has let go or left. The host takes and announces it if it is loaded here.</summary>
        public void OnLetGo()
        {
            SetOwnership(0);
            if (Owner == 0)
            {
                new PacketRegionOwner()
                {
                    ID = ID,
                    Owner = 0
                }.Send();
            }
        }

        public void SetOwnership(byte id)
        {
            Owner = id;
            //SRMP.Log($"Owner for {name} now {(Owner == 0 ? "None" : Globals.Players[Owner].ToString())}");

            if(IsLocal)
            {
                OnBecameOwner?.Invoke();
            }
            if(Owner == 0 && Region.root.activeInHierarchy)
            {
                TakeOwnership();
            }
        }
    }
}
