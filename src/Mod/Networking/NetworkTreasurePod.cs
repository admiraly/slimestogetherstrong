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
    public class NetworkTreasurePod : MonoBehaviour
    {
        public TreasurePod Pod;
        public NetworkRegion Region;

        private bool m_HandingOut;

        private static bool IsRushMode => SRSingleton<SceneContext>.Instance.GameModel.currGameMode == PlayerState.GameMode.TIME_LIMIT_V2;

        /// <summary>Host only: opens the pod for everyone.</summary>
        public void Open()
        {
            new PacketTreasurePodOpen() { ID = Pod.id }.Send();
            Activate();
            if (IsRushMode)
            {
                SRSingleton<GameContext>.Instance.StartCoroutine(PayCoins());
                return;
            }
            if (Pod.blueprint != Gadget.Id.NONE)
            {
                Globals.Announce(() => SRSingleton<SceneContext>.Instance.GadgetDirector.AddBlueprint(Pod.blueprint));
            }
            foreach (var prize in Pod.spawnObjs ?? new GameObject[0])
            {
                Pod.model.spawnQueue.Enqueue(Identifiable.GetId(prize));
            }
            HandOut();
        }

        /// <summary>
        /// Host only: throws out what is still in the pod, one by one, as long as any player is there. The world's save keeps the rest,
        /// which follows when someone comes back.
        /// </summary>
        public void HandOut()
        {
            if (m_HandingOut || Pod.model.spawnQueue.Count == 0) return;

            m_HandingOut = true;
            SRSingleton<GameContext>.Instance.StartCoroutine(ThrowPrizes()); // not here, where it would stop while the host is elsewhere
        }

        private IEnumerator ThrowPrizes()
        {
            yield return new WaitForSeconds(TreasurePod.OPEN_DELAY + TreasurePod.ITEM_GAP_DELAY);
            while (Pod != null && Globals.IsServer && Region.Players.Count > 0 && Pod.model.spawnQueue.Count > 0)
            {
                var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Pod.model.spawnQueue.Dequeue());
                var item = SRBehaviour.InstantiateActor(prefab, Region.Region.setId, Pod.transform.TransformPoint(TreasurePod.EJECT_OFF), Pod.transform.rotation).GetComponent<NetworkActor>();
                if (!gameObject.activeInHierarchy && Region.Owner != 0) item.GiveTo(Region.Owner); // nothing moves here now
                new PacketTreasurePodPrize() { ID = Pod.id, Actor = item.ID }.Send();
                Throw(item);
                yield return new WaitForSeconds(TreasurePod.ITEM_GAP_DELAY);
            }
            m_HandingOut = false;
        }

        /// <summary>The item comes out. The game that owns it moves it.</summary>
        public void Throw(NetworkActor item)
        {
            var body = item.GetComponent<Rigidbody>();
            if (item.IsLocal && body != null)
            {
                body.AddForce(Pod.transform.TransformDirection(TreasurePod.EJECT_VEL) + Randoms.SHARED.GetInRange(-0.1f, 0.1f) * Pod.transform.right, ForceMode.VelocityChange);
            }
            if (Pod.spawnObjCue != null)
            {
                SECTR_AudioSystem.Play(Pod.spawnObjCue, item.transform.position, false);
            }
        }

        private IEnumerator PayCoins()
        {
            yield return new WaitForSeconds(TreasurePod.OPEN_DELAY);
            if (Pod != null) SRBehaviour.InstantiateDynamic(Pod.coins, Pod.transform.position, Quaternion.identity); // they pay when they appear
        }

        /// <summary>Shows that the pod opens. What is inside comes from the host.</summary>
        public void Activate()
        {
            Pod.CurrState = TreasurePod.State.OPEN;
            if (gameObject.activeInHierarchy)
            {
                if (Pod.openCue != null)
                {
                    SECTR_AudioSystem.Play(Pod.openCue, Pod.transform.position, false);
                }
                if (Pod.openFX != null)
                {
                    SRBehaviour.InstantiateDynamic(Pod.openFX, Pod.transform.position, Pod.transform.rotation, false);
                }
                StartCoroutine(IsRushMode ? ShowCoins() : AwardPrizesDefault());
            }
            else if (!IsRushMode)
            {
                if (Pod.unlockedSlimeAppearance != null)
                {
                    Pod.slimeAppearanceDirector.UnlockAppearance(Pod.unlockedSlimeAppearanceDefinition, Pod.unlockedSlimeAppearance);
                }
                if (Pod.blueprint != Gadget.Id.NONE)
                {
                    SRSingleton<SceneContext>.Instance.PopupDirector.QueueForPopup(new TreasurePod.BlueprintPopupCreator(Pod.blueprint));
                    SRSingleton<SceneContext>.Instance.PopupDirector.MaybePopupNext();
                }
                if (Pod.unlockedSlimeAppearance != null)
                {
                    Pod.slimeAppearanceDirector.UpdateChosenSlimeAppearance(Pod.unlockedSlimeAppearanceDefinition, Pod.unlockedSlimeAppearance);
                    Pod.unlockedSlimeAppearance.MaybeShowPopupUI();
                }
            }
        }

        private IEnumerator ShowCoins()
        {
            yield return new WaitForSeconds(TreasurePod.OPEN_DELAY);
            if (Pod.onCoinsFX != null)
            {
                SRBehaviour.InstantiateDynamic(Pod.onCoinsFX).transform.position = Pod.transform.TransformPoint(TreasurePod.EJECT_OFF);
            }
            SECTR_AudioSystem.Play(Pod.onCoinsCue, Pod.transform.position, false);
            if (Globals.IsServer) yield break; // has the real ones

            Pod.coins.SetActive(false); // so that the copy doesn't pay
            var coins = SRBehaviour.InstantiateDynamic(Pod.coins, Pod.transform.position, Quaternion.identity);
            Pod.coins.SetActive(true);
            var payer = coins.GetComponent<ConvertToCurrency>();
            Destroyer.Destroy(coins, payer.delay + ConvertToCurrency.ANIMATION_DURATION, "NetworkTreasurePod.ShowCoins");
            DestroyImmediate(payer);
            coins.SetActive(true);
        }

        private IEnumerator AwardPrizesDefault()
        {
            if (Pod.unlockedSlimeAppearance != null)
            {
                Pod.slimeAppearanceDirector.UnlockAppearance(Pod.unlockedSlimeAppearanceDefinition, Pod.unlockedSlimeAppearance);
            }
            yield return new WaitForSeconds(TreasurePod.OPEN_DELAY);
            if (Pod.afterOpenFX != null)
            {
                SRBehaviour.InstantiateDynamic(Pod.afterOpenFX, base.transform.position, base.transform.rotation, false);
            }
            if (Pod.blueprint != Gadget.Id.NONE)
            {
                SRSingleton<SceneContext>.Instance.PopupDirector.QueueForPopup(new TreasurePod.BlueprintPopupCreator(Pod.blueprint));
                SRSingleton<SceneContext>.Instance.PopupDirector.MaybePopupNext();
                yield return new WaitForSeconds(TreasurePod.ITEM_GAP_DELAY);
            }
            if (Pod.unlockedSlimeAppearance != null)
            {
                Pod.slimeAppearanceDirector.UpdateChosenSlimeAppearance(Pod.unlockedSlimeAppearanceDefinition, Pod.unlockedSlimeAppearance);
                Pod.unlockedSlimeAppearance.MaybeShowPopupUI();
            }
        }
    }
}
