using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkExchangeAcceptor : MonoBehaviour
    {
        public int ID;
        public ExchangeAcceptor Acceptor;
        public NetworkRegion Region;

        /// <summary>Host only: a guest shot this item into the machine.</summary>
        public void HandIn(Identifiable.Id id)
        {
            Globals.HandlePacket = false; // what this gives comes from the host, so everyone has to hear about it
            if (!Acceptor.TryAcceptAllOfferTypes(id))
            {
                // Someone else was faster: give the item back.
                SRBehaviour.InstantiateActor(SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(id), Region.Region.setId, transform.position, transform.rotation);
            }
        }

        /// <summary>Guests only: shows that the host gave the reward for this offer.</summary>
        public void ShowReward(ExchangeDirector.OfferType type)
        {
            foreach (var awarder in Acceptor.awarders)
            {
                if (awarder is ExchangeEjector crate && crate.offerType == type)
                {
                    SRBehaviour.InstantiateDynamic(crate.awardFX, crate.awardAt.position, crate.awardAt.rotation);
                }
                else if (awarder is RancherProgressAwarder progress && progress.offerType == type)
                {
                    SRBehaviour.InstantiateDynamic(progress.awardFX, progress.awardAt.position, progress.awardAt.rotation);
                }
                else if (awarder is DirectRewardEjector item && item.offerType == type)
                {
                    if (item.rewardIsActor)
                    {
                        SECTR_AudioSystem.Play(item.onEjectCue, item.transform.position, false);
                    }
                    else // coins, which pay out when they appear: the host's already did
                    {
                        var player = SRSingleton<SceneContext>.Instance.PlayerState.model;
                        int currency = player.currency;
                        AchievementCounts.WithoutCounting(item.Eject);
                        player.currency = currency;
                    }
                }
            }
        }
    }
}
