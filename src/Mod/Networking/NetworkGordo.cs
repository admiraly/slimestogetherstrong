using SRMultiplayer.Packets;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkGordo : MonoBehaviour
    {
        public string ID { get { return Gordo.id == null ? Gordo.GetComponentInParent<GadgetSite>(true).id : Gordo.id; } }
        public GordoEat Gordo;
        public NetworkRegion Region;

        private void OnDestroy()
        {
            Globals.Gordos.Remove(ID);
        }

        /// <summary>Another player fed this gordo. Returns false if it had already eaten enough, so nobody else has to hear about it.</summary>
        public bool Feed(PacketGordoEat packet)
        {
            if (!Gordo.CanEat()) return false;

            if (Gordo.eatFX != null)
            {
                SRBehaviour.SpawnAndPlayFX(Gordo.eatFX, packet.Position, packet.Rotation);
            }
            if (Gordo.eatCue != null)
            {
                SECTR_AudioSystem.Play(Gordo.eatCue, packet.Position, false);
            }
            if (packet.Favorite)
            {
                SRBehaviour.SpawnAndPlayFX(Gordo.EatFavoriteFX, packet.Position, packet.Rotation);
            }
            Gordo.SetEatenCount(Gordo.GetEatenCount() + packet.Count);
            if (Gordo.GetEatenCount() >= Gordo.GetTargetCount())
            {
                Gordo.ReachedTarget();
            }
            return true;
        }

        /// <summary>Guests only: the puffs the game shows where the rewards appear. The rewards themselves come from the host.</summary>
        public void ShowRewards()
        {
            var colors = SlimeUtil.GetColors(gameObject, Identifiable.GetId(gameObject), true);
            foreach (var spawn in GordoRewardsBase.spawns)
            {
                var puff = SRBehaviour.SpawnAndPlayFX(GetComponent<GordoRewardsBase>().slimeSpawnFXPrefab, transform.position + spawn * GordoRewardsBase.SPAWN_RAD + GordoRewardsBase.SPAWN_OFFSET,
                    spawn == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(spawn, Vector3.up));
                foreach (var material in puff.GetComponentsInChildren<RecolorSlimeMaterial>())
                {
                    material.SetColors(colors[0], colors[1], colors[2]);
                }
            }
        }
    }
}
