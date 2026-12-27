using MonomiPark.SlimeRancher.DataModel;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkSpawnResource : MonoBehaviour
    {
        public int ID;
        public SpawnResource SpawnResource;
        public NetworkLandplot LandPlot;
        public NetworkRegion Region;

        public bool IsLocal { get { if (Region == null) return false; return Region.IsLocal; } }

        public string PlotID { get { return LandPlot != null ? LandPlot.Location.id : ""; } }

        /// <summary>The garden of this land plot, or without a plot the wild patch with this ID. Null if there is none (any more).</summary>
        public static NetworkSpawnResource Find(string plotID, int resourceID)
        {
            if (plotID.Length < 1)
            {
                Globals.SpawnResources.TryGetValue(resourceID, out NetworkSpawnResource patch);
                return patch;
            }

            return SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(plotID, out LandPlotModel plot) ? plot.gameObj.GetComponentInChildren<NetworkSpawnResource>(true) : null;
        }

        /// <summary>The patches of an oasis that hasn't grown yet aren't. Once it grows, the owner's game sets when they grow crops.</summary>
        public bool IsReady { get { return SpawnResource != null && SpawnResource.model != null; } }

        public PacketSpawnResources.SpawnResourceData GetState()
        {
            return new PacketSpawnResources.SpawnResourceData()
            {
                PlotID = PlotID,
                ResourceID = ID,
                StoredWater = SpawnResource.model.storedWater,
                NextSpawnTime = SpawnResource.model.nextSpawnTime,
                NextSpawnRipens = SpawnResource.model.nextSpawnRipens
            };
        }

        public void SetState(PacketSpawnResources.SpawnResourceData state)
        {
            if (!IsReady) return;

            SpawnResource.model.Push(state.StoredWater, state.NextSpawnTime);
            SpawnResource.model.nextSpawnRipens = state.NextSpawnRipens;
            ShowWater();
        }

        /// <summary>Only the game that runs it does this by itself.</summary>
        public void ShowWater()
        {
            if (SpawnResource.onWateredFX != null)
            {
                SpawnResource.onWateredFX.SetActive(SpawnResource.IsWatered());
            }
        }

        private void Start()
        {
            if (LandPlot == null)
                LandPlot = GetComponentInParent<NetworkLandplot>();
            if (Region == null)
                Region = GetComponentInParent<NetworkRegion>();
        }

        private void OnDestroy()
        {
            Globals.SpawnResources.Remove(ID);
        }
    }
}
