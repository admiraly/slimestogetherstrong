using DG.Tweening;
using Lidgren.Network;
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Regions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SRMultiplayer.Features;
using SRMultiplayer.Packets;
using SRMultiplayer.Patches;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public static class NetworkHandlerServer
    {
        public static void HandlePacket(PacketType type, NetIncomingMessage im, NetworkPlayer player)
        {
#if DEBUG
            Debugging.ActorProbe.Received(type, im);
#endif
            if (!player.HasLoaded && !JoinGate.IsAboutPlayers(type)) return;

            switch (type)
            {
                //Player animation
                case PacketType.PlayerAnimation: OnPlayerAnimation(new PacketPlayerAnimation(im), player); break;
                //Player
                case PacketType.PlayerLoaded: OnPlayerLoaded(new PacketPlayerLoaded(im), player); break;
                case PacketType.PlayerPosition: OnPlayerPosition(new PacketPlayerPosition(im), player); break;
                case PacketType.PlayerCurrency: OnPlayerCurrency(new PacketPlayerCurrency(im), player); break;
                case PacketType.PlayerCurrencyDisplay: OnPlayerCurrencyDisplay(new PacketPlayerCurrencyDisplay(im), player); break;
                case PacketType.PlayerUpgrade: OnPlayerUpgrade(new PacketPlayerUpgrade(im), player); break;
                case PacketType.PlayerUpgradeUnlock: OnPlayerUpgradeUnlock(new PacketPlayerUpgradeUnlock(im), player); break;
                case PacketType.PlayerFX: OnPlayerFX(new PacketPlayerFX(im), player); break;
                case PacketType.PlayerChat: OnPlayerChat(new PacketPlayerChat(im), player); break;
                case PacketType.PlayerVacpack: OnPlayerVacpack(new PacketPlayerVacpack(im), player); break;
                case PacketType.PlayerTeleport: OnPlayerTeleport(new PacketPlayerTeleport(im), player); break;
                case PacketType.Ping: OnPing(new PacketPing(im), player); break;
                case PacketType.PlayerBitten: OnPlayerBitten(new PacketPlayerBitten(im), player); break;
                case PacketType.AiOrder: Ai.AiHost.OnOrder(new PacketAiOrder(im), player.ID); break;
                case PacketType.AiState: Ai.AiHost.OnState(new PacketAiState(im), player); break;
                case PacketType.TeleportAsk: OnTeleportAsk(new PacketTeleportAsk(im), player); break;
                case PacketType.TeleportAnswer: OnTeleportAnswer(new PacketTeleportAnswer(im), player); break;
                //Actors
                case PacketType.ActorSpawn: OnActorSpawn(new PacketActorSpawn(im), player); break;
                case PacketType.ActorDestroy: OnActorDestroy(new PacketActorDestroy(im), player); break;
                case PacketType.ActorPosition: OnActorPositions(new PacketActorPositions(im), player); break;
                case PacketType.ActorOwner: OnActorOwner(new PacketActorOwner(im), player); break;
                case PacketType.ActorResourceAttach: OnActorResourceAttach(new PacketActorResourceAttach(im), player); break;
                case PacketType.ActorResourceState: OnActorResourceState(new PacketActorResourceState(im), player); break;
                case PacketType.ActorReproduceTime: OnActorReproduceTime(new PacketActorReproduceTime(im), player); break;
                case PacketType.ActorEmotions: OnActorEmotions(new PacketActorEmotions(im), player); break;
                case PacketType.ActorFeral: OnActorFeral(new PacketActorFeral(im), player); break;
                case PacketType.ActorGlitch: OnActorGlitch(new PacketActorGlitch(im), player); break;
                case PacketType.ActorFX: OnActorFX(new PacketActorFX(im), player); break;
                case PacketType.ActorHit: OnActorHit(new PacketActorHit(im), player); break;
                //Region
                case PacketType.RegionOwner: OnRegionOwner(new PacketRegionOwner(im), player); break;
                case PacketType.SpawnResources: OnSpawnResources(new PacketSpawnResources(im), player); break;
                case PacketType.SpawnResourceWater: OnSpawnResourceWater(new PacketSpawnResourceWater(im), player); break;
                case PacketType.RegionChange: OnRegionChange(new PacketRegionChange(im), player); break;
                //LandPlots
                case PacketType.LandPlotSiloInsert: OnLandPlotSiloInsert(new PacketLandPlotSiloInsert(im), player); break;
                case PacketType.LandPlotAsh: OnLandPlotAsh(new PacketLandPlotAsh(im), player); break;
                case PacketType.LandPlotSiloSlot: OnLandPlotSiloSlot(new PacketLandPlotSiloSlot(im), player); break;
                case PacketType.LandPlotFeederSpeed: OnLandPlotFeederSpeed(new PacketLandPlotFeederSpeed(im), player); break;
                case PacketType.LandPlotCollect: OnLandPlotCollect(new PacketLandPlotCollect(im), player); break;
                case PacketType.LandPlotFeed: OnLandPlotFeed(new PacketLandPlotFeed(im), player); break;
                case PacketType.LandPlotReplace: OnLandPlotReplace(new PacketLandPlotReplace(im), player); break;
                case PacketType.LandPlotUpgrade: OnLandPlotUpgrade(new PacketLandPlotUpgrade(im), player); break;
                case PacketType.LandPlotPlantGarden: OnLandPlotPlantGarden(new PacketLandPlotPlantGarden(im), player); break;
                case PacketType.LandPlotStartCollection: OnLandPlotStartCollection(new PacketLandPlotStartCollection(im), player); break;
                case PacketType.LandPlotSiloAmmoAdd: OnLandPlotSiloAmmoAdd(new PacketLandPlotSiloAmmoAdd(im), player); break;
                case PacketType.LandPlotSiloAmmoRemove: OnLandPlotSiloAmmoRemove(new PacketLandPlotSiloAmmoRemove(im), player); break;
                case PacketType.LandPlotSiloAmmoClear: OnLandPlotSiloAmmoClear(new PacketLandPlotSiloAmmoClear(im), player); break;
                case PacketType.LandPlotSiloTake: OnLandPlotSiloTake(new PacketLandPlotSiloTake(im), player); break;
                //FX
                case PacketType.GlobalFX: OnGlobalFX(new PacketGlobalFX(im), player); break;
                case PacketType.IncinerateFX: OnIncinerateFX(new PacketIncinerateFX(im), player); break;
                case PacketType.PlayAudio: OnPlayAudio(new PacketPlayAudio(im), player); break;
                //AccessDoors
                case PacketType.AccessDoorOpen: OnAccessDoorOpen(new PacketAccessDoorOpen(im), player); break;
                //World
                case PacketType.WorldFastForward: OnWorldFastForward(new PacketWorldFastForward(im), player); break;
                case PacketType.WorldProgress: OnWorldProgress(new PacketWorldProgress(im), player); break;
                case PacketType.WorldKey: OnWorldKey(new PacketWorldKey(im), player); break;
                case PacketType.WorldKeyPickup: OnWorldKeyPickup(new PacketWorldKeyPickup(im)); break;
                case PacketType.WorldSlimeGateOpen: OnWorldSlimeGateOpen(new PacketWorldSlimeGateOpen(im)); break;
                case PacketType.WorldMapUnlock: OnWorldMapUnlock(new PacketWorldMapUnlock(im), player); break;
                case PacketType.WorldSwitchActivate: OnWorldSwitchActivate(new PacketWorldSwitchActivate(im), player); break;
                case PacketType.WorldSelectPalette: OnWorldSelectPalette(new PacketWorldSelectPalette(im), player); break;
                case PacketType.WorldSlimeLook: OnWorldSlimeLook(new PacketWorldSlimeLook(im)); break;
                case PacketType.WorldDecorizerCleanup: OnWorldDecorizerCleanup(new PacketWorldDecorizerCleanup(im)); break;
                case PacketType.WorldDecorizerSetting: OnWorldDecorizerSetting(new PacketWorldDecorizerSetting(im), player); break;
                case PacketType.WorldMarketSold: OnWorldMarketSold(new PacketWorldMarketSold(im), player); break;
                case PacketType.WorldEndTime: OnWorldEndTime(new PacketWorldEndTime(im), player); break;
                case PacketType.AchievementCounts: OnAchievementCounts(new PacketAchievementCounts(im), player); break;
                case PacketType.WorldInstrument: OnWorldInstrument(new PacketWorldInstrument(im)); break;
                case PacketType.RanchAlert: OnRanchAlert(new PacketRanchAlert(im), player); break;
                case PacketType.MapPin: OnMapPin(new PacketMapPin(im), player); break;
                case PacketType.WorldCredits: OnWorldCredits(new PacketWorldCredits(im), player); break;
                case PacketType.WorldMailRead: OnWorldMailRead(new PacketWorldMailRead(im), player); break;
                case PacketType.WorldMailSend: OnWorldMailSend(new PacketWorldMailSend(im), player); break;
                //PuzzleSlots
                case PacketType.PuzzleSlotFilled: OnPuzzleSlotFilled(new PacketPuzzleSlotFilled(im), player); break;
                case PacketType.PuzzleGateActivate: OnPuzzleGateActivate(new PacketPuzzleGateActivate(im), player); break;
                //Pedia
                case PacketType.PediaShowPopup: OnPediaShowPopup(new PacketPediaShowPopup(im), player); break;
                case PacketType.PediaUnlock: OnPediaUnlock(new PacketPediaUnlock(im), player); break;
                //Fashion
                case PacketType.FashionAttach: OnFashionAttach(new PacketFashionAttach(im), player); break;
                case PacketType.FashionDetachAll: OnFashionDetachAll(new PacketFashionDetachAll(im), player); break;
                //gadgets
                case PacketType.GadgetRemove: OnGadgetRemove(new PacketGadgetRemove(im), player); break;
                case PacketType.GadgetRotation: OnGadgetRotation(new PacketGadgetRotation(im), player); break;
                case PacketType.GadgetRefineryAdd: OnGadgetRefineryAdd(new PacketGadgetRefineryAdd(im), player); break;
                case PacketType.GadgetFabricate: OnGadgetFabricate(new PacketGadgetFabricate(im), player); break;
                case PacketType.GadgetAdd: OnGadgetAdd(new PacketGadgetAdd(im), player); break;
                case PacketType.GadgetAddBlueprint: OnGadgetAddBlueprint(new PacketGadgetAddBlueprint(im), player); break;
                case PacketType.GadgetSpend: OnGadgetSpend(new PacketGadgetSpend(im), player); break;
                case PacketType.GadgetSpawn: OnGadgetSpawn(new PacketGadgetSpawn(im), player); break;
                case PacketType.GadgetPickUp: OnGadgetPickUp(new PacketGadgetPickUp(im)); break;
                case PacketType.GadgetExtractorUpdate: OnGadgetExtractorUpdate(new PacketGadgetExtractorUpdate(im), player); break;
                case PacketType.GadgetTurrets: OnGadgetTurrets(new PacketGadgetTurrets(im), player); break;
                case PacketType.GadgetSnareAttach: OnGadgetSnareAttach(new PacketGadgetSnareAttach(im), player); break;
                case PacketType.GadgetSnareGordo: OnGadgetSnareGordo(new PacketGadgetSnareGordo(im), player); break;
                case PacketType.GadgetEchoNetTime: OnGadgetEchoNetTime(new PacketGadgetEchoNetTime(im), player); break;
                //Drones
                case PacketType.DroneAmmoAdd: OnDroneAmmoAdd(new PacketDroneAmmoAdd(im), player); break;
                case PacketType.DroneAmmoClear: OnDroneAmmoClear(new PacketDroneAmmoClear(im), player); break;
                case PacketType.DroneAmmoRemove: OnDroneAmmoRemove(new PacketDroneAmmoRemove(im), player); break;
                case PacketType.DroneAnimation: OnDroneAnimation(new PacketDroneAnimation(im), player); break;
                case PacketType.DronePrograms: OnDronePrograms(new PacketDronePrograms(im), player); break;
                case PacketType.DroneLiquid: OnDroneLiquid(new PacketDroneLiquid(im), player); break;
                case PacketType.DroneStationEnabled: OnDroneStationEnabled(new PacketDroneStationEnabled(im), player); break;
                case PacketType.DronePosition: OnDronePosition(new PacketDronePosition(im), player); break;
                case PacketType.DroneActive: OnDroneActive(new PacketDroneActive(im), player); break;
                //TreasurePods
                case PacketType.TreasurePodOpen: OnTreasurePodOpen(new PacketTreasurePodOpen(im), player); break;
                //Exchanges
                case PacketType.ExchangeOffer: OnExchangeOffer(new PacketExchangeOffer(im), player); break;
                case PacketType.ExchangeClear: OnExchangeClear(new PacketExchangeClear(im), player); break;
                case PacketType.ExchangePrepareDaily: OnExchangePrepareDaily(new PacketExchangePrepareDaily(im), player); break;
                case PacketType.ExchangeTryAccept: OnExchangeTryAccept(new PacketExchangeTryAccept(im), player); break;
                //Gordos
                case PacketType.GordoEat: OnGordoEat(new PacketGordoEat(im), player); break;
                case PacketType.EchoNoteGordo: OnEchoNoteGordo(new PacketEchoNoteGordo(im), player); break;
                //Spawners
                case PacketType.SpawnerTrigger: OnSpawnerTrigger(new PacketSpawnerTrigger(im), player); break;
                //Oasis
                case PacketType.OasisLive: OnOasisLive(new PacketOasisLive(im), player); break;
                //Slimulation
                case PacketType.SlimulationEnter: Slimulation.OnEntered(player, new PacketSlimulationEnter(im).Entrance); break;
                case PacketType.SlimulationDisguise: OnSlimulationDisguise(new PacketSlimulationDisguise(im)); break;
                case PacketType.SlimulationStation: OnSlimulationStation(new PacketSlimulationStation(im)); break;
                //Others
                case PacketType.GingerAction: OnGingerAction(new PacketGingerAction(im), player); break;
                case PacketType.KookadobaAction: OnKookadobaAction(new PacketKookadobaAction(im), player); break;
                // Race
                case PacketType.RaceActivate: OnRaceActivate(new PacketRaceActivate(im), player); break;
                case PacketType.RaceEnd: OnRaceEnd(new PacketRaceEnd(im), player); break;
                case PacketType.RaceTime: OnRaceTime(new PacketRaceTime(im), player); break;
                case PacketType.RaceTrigger: OnRaceTrigger(new PacketRaceTrigger(im), player); break;
                default:
                    SRMP.Log($"Got unhandled packet from {player}:  {type}" + Enum.GetName(typeof(PacketType), type));
                    break;
            }
        }

        #region Race
        private static void OnRaceTrigger(PacketRaceTrigger packet, NetworkPlayer player)
        {
            if (Globals.RaceTriggers.TryGetValue(packet.ID, out NetworkRaceTrigger trigger))
            {
                trigger.Activate();
            }
            packet.SendToAllExcept(player);
        }

        private static void OnRaceTime(PacketRaceTime packet, NetworkPlayer player)
        {
            var generator = QuicksilverEnergyGenerator.allGenerators.FirstOrDefault(g => g.id == packet.ID);
            if (generator)
            {
                generator.ExtendActiveDuration(packet.Time);
            }
            packet.SendToAllExcept(player);
        }

        private static void OnRaceEnd(PacketRaceEnd packet, NetworkPlayer player)
        {
            var generator = QuicksilverEnergyGenerator.allGenerators.FirstOrDefault(g => g.id == packet.ID);
            if (generator)
            {
                generator.SetState(QuicksilverEnergyGenerator.State.COOLDOWN, Globals.LocalPlayer.CurrentGenerator != null && Globals.LocalPlayer.CurrentGenerator.id == generator.id);
            }
            packet.SendToAllExcept(player);
        }

        private static void OnRaceActivate(PacketRaceActivate packet, NetworkPlayer player)
        {
            var generator = QuicksilverEnergyGenerator.allGenerators.FirstOrDefault(g => g.id == packet.ID);
            if (generator)
            {
                if (Globals.LocalPlayer.CurrentGenerator != null && Globals.LocalPlayer.CurrentGenerator.id == generator.id)
                {
                    generator.Activate();
                }
                else
                {
                    generator.model.state = QuicksilverEnergyGenerator.State.COUNTDOWN;
                    generator.model.timer = new double?(generator.timeDirector.HoursFromNow(generator.countdownMinutes * 0.0166666675f));
                }
            }
            packet.SendToAllExcept(player);
        }
        #endregion

        #region Others
        private static void OnKookadobaAction(PacketKookadobaAction packet, NetworkPlayer player)
        {
            if (Globals.Kookadobas.TryGetValue(packet.ID, out NetworkKookadobaPatchNode node))
            {
                if (packet.Grow)
                {
                    node.Node.Grow();
                    SRMP.Log($"Kookadoba Grow {packet.ID}", "SERVER");
                }
                else if (packet.Harvest)
                {
                    node.Node.Harvested();
                    SRMP.Log($"Kokadoba Harvested {packet.ID}", "SERVER");
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnGingerAction(PacketGingerAction packet, NetworkPlayer player)
        {
            var node = GingerPatchNode.allGingerPatches.FirstOrDefault(g => g.id == packet.ID);
            if (node != null)
            {
                if (packet.Grow)
                {
                    node.bed.SetActive(true);
                    node.spawnJoint.gameObject.SetActive(true);
                    SRMP.Log($"Ginger Grow {packet.ID}", "SERVER");
                }
                else if (packet.Harvest)
                {
                    node.Harvested();
                    SRMP.Log($"Ginger Harvested {packet.ID}", "SERVER");
                }
                else
                {
                    node.HidePatchAndReset();
                    SRMP.Log($"Ginger HidePatchAndReset {packet.ID}", "SERVER");
                }
            }
            packet.SendToAllExcept(player);
        }
        #endregion

        #region Slimulation
        // Both also go back to the sender, for whom the place can have changed in the meantime.
        private static void OnSlimulationDisguise(PacketSlimulationDisguise packet)
        {
            var disguise = Slimulation.FindDisguise(packet.ID);
            Require.That(disguise != null, "no disguise " + packet.ID);
            Slimulation.EndDisguise(disguise, packet.Sprayed);
            packet.SendToAll();
        }

        private static void OnSlimulationStation(PacketSlimulationStation packet)
        {
            var station = Slimulation.FindStation(packet.ID);
            Require.That(station != null, "no spray station " + packet.ID);
            Slimulation.Empty(station);
            packet.SendToAll();
        }
        #endregion

        #region Spawners
        private static void OnSpawnerTrigger(PacketSpawnerTrigger packet, NetworkPlayer player)
        {
            if (Globals.SpawnerTriggers.TryGetValue(packet.ID, out NetworkSpawnerTrigger netTrigger) && netTrigger.Region.Players.Contains(player))
            {
                Globals.Announce(netTrigger.SetOff);
            }
        }
        #endregion

        #region Oasis
        private static void OnOasisLive(PacketOasisLive packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllOases().TryGetValue(packet.ID, out OasisModel model))
            {
                if (model.gameObj != null)
                {
                    var oasis = model.gameObj.GetComponent<Oasis>();
                    AchievementCounts.WithoutCounting(() => oasis.SetLive(!model.gameObj.activeInHierarchy)); // it has counted for everyone

                    var oasisTriggers = GameObject.FindObjectsOfType<OasisWaterTrigger>();
                    foreach (var trigger in oasisTriggers)
                    {
                        if (trigger.oasisToScale == oasis && !trigger.hasAlreadyActivated)
                        {
                            if (trigger.scaleCue != null)
                            {
                                SECTR_AudioSystem.Play(trigger.scaleCue, trigger.transform.position, false);
                            }
                            if (trigger.scaleFX != null)
                            {
                                SRBehaviour.InstantiateDynamic(trigger.scaleFX, trigger.transform.position, trigger.transform.rotation, false);
                            }
                            if (trigger.indicatorObj != null)
                            {
                                trigger.indicatorObj.SetActive(true);
                            }
                            if (trigger.indicatorReplacesObj != null)
                            {
                                trigger.indicatorReplacesObj.SetActive(false);
                            }
                            trigger.hasAlreadyActivated = true;
                        }
                    }
                    SRMP.Log($"Oasis {packet.ID} SetLive", "SERVER");
                }
            }
            packet.SendToAllExcept(player);
        }
        #endregion

        #region Gordos
        private static void OnGordoEat(PacketGordoEat packet, NetworkPlayer player)
        {
            if (!Globals.Gordos.TryGetValue(packet.ID, out NetworkGordo netGordo))
            {
                if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite))
                {
                    netGordo = netSite.GetComponentInChildren<NetworkGordo>(true);
                }
            }
            if (netGordo != null && netGordo.Feed(packet))
            {
                packet.SendToAllExcept(player);
            }
        }

        private static void OnEchoNoteGordo(PacketEchoNoteGordo packet, NetworkPlayer player)
        {
            var gordo = EchoNoteGordos.Find(packet.ID);
            Require.That(gordo != null, $"no echo note gordo {packet.ID} today");
            if (packet.Burst)
            {
                EchoNoteGordos.Give(gordo);
                return;
            }
            EchoNoteGordos.Start(gordo);
            packet.SendToAllExcept(player);
        }
        #endregion

        #region Exchanges
        private static void OnExchangeTryAccept(PacketExchangeTryAccept packet, NetworkPlayer player)
        {
            Require.Known((Identifiable.Id)packet.Ident);
            Require.That(SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab((Identifiable.Id)packet.Ident) != null, "no item " + packet.Ident);
            if (Globals.ExchangeAcceptors.TryGetValue(packet.ID, out NetworkExchangeAcceptor netAcceptor))
            {
                SRMP.Log($"Exchange TryAccept for {(Identifiable.Id)packet.Ident}", "SERVER");
                netAcceptor.HandIn((Identifiable.Id)packet.Ident);
            }
        }

        private static void OnExchangePrepareDaily(PacketExchangePrepareDaily packet, NetworkPlayer player)
        {
            SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.pendingOfferRancherIds = packet.pendingOfferRancherIds;
            SRSingleton<SceneContext>.Instance.ExchangeDirector.OfferDidChange();
            SRMP.Log($"ExchangePrepareDaily", "SERVER");
            packet.SendToAllExcept(player);
        }

        private static void OnExchangeClear(PacketExchangeClear packet, NetworkPlayer player)
        {
            var offers = SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.currOffers;
            var type = (ExchangeDirector.OfferType)packet.Type;
            if (!offers.TryGetValue(type, out var offer) || !offer.IsComplete())
            {
                return; // the offer this is about is already gone
            }
            offers.Remove(type);
            SRSingleton<SceneContext>.Instance.ExchangeDirector.OfferDidChange();
            SRMP.Log($"ExchangeClear", "SERVER");
            packet.SendToAllExcept(player);
        }

        private static void OnExchangeOffer(PacketExchangeOffer packet, NetworkPlayer player)
        {
            Require.Known((ExchangeDirector.OfferType)packet.Type);
            foreach (var item in packet.Offer.requests.Concat(packet.Offer.rewards)) Require.Known(item.id);
            bool daily = (ExchangeDirector.OfferType)packet.Type == ExchangeDirector.OfferType.GENERAL;
            var picked = daily ? ProgressDirector.GetRancherProgressType(packet.Offer.rancherId) : default; // throws if there is no such rancher
            var progress = SRSingleton<SceneContext>.Instance.ProgressDirector;
            if (SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.currOffers.TryGetValue((ExchangeDirector.OfferType)packet.Type, out var offer))
            {
                packet.Offer = offer; // another player started one first: that one counts for everyone
                packet.Send(player);
                if (daily) new PacketWorldProgress() { Type = (ushort)picked, Amount = progress.GetProgress(picked) }.Send(player); // their game already counted the pick
                return;
            }

            if (daily)
            {
                SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.pendingOfferRancherIds.Clear();
                Globals.Announce(() => progress.AddProgress(picked));
            }

            SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.currOffers[(ExchangeDirector.OfferType)packet.Type] = packet.Offer;
            SRSingleton<SceneContext>.Instance.ExchangeDirector.OfferDidChange();
            SRMP.Log($"ExchangeOffer for {(ExchangeDirector.OfferType)packet.Type}", "SERVER");
            packet.SendToAllExcept(player);
        }
        #endregion

        #region TreasurePods
        private static void OnTreasurePodOpen(PacketTreasurePodOpen packet, NetworkPlayer player)
        {
            if (Globals.TreasurePods.TryGetValue(packet.ID, out NetworkTreasurePod netTreasurePod) && netTreasurePod.Pod.CurrState != TreasurePod.State.OPEN)
            {
                netTreasurePod.Open();
                SRMP.Log($"TreasurePot {packet.ID} activated", "SERVER");
            }
        }
        #endregion

        #region Drones
        private static void OnDroneActive(PacketDroneActive packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().drone.onActiveCue.enabled = packet.Enabled;
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnDronePosition(PacketDronePosition packet, NetworkPlayer player)
        {
            if (!Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite) || netSite.Region.Owner != player.ID)
            {
                return; // only the region owner moves its drone
            }
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    var netDrone = model.attached.transform.GetComponentInChildren<NetworkDrone>(true);
                    if (netDrone != null)
                    {
                        netDrone.AddSample(packet.SendTime, packet.Owner, packet.Position, packet.Rotation);
                    }
                }
            }
            packet.SendToAllExcept(player, NetDeliveryMethod.Unreliable);
        }

        private static void OnDroneStationEnabled(PacketDroneStationEnabled packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().station.animator.SetEnabled(packet.Enabled);
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnDroneLiquid(PacketDroneLiquid packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    if (model.attached.transform.gameObject.activeInHierarchy)
                    {
                        model.attached.transform.GetComponent<DroneGadget>().station.battery.AddLiquid(Identifiable.Id.NONE, 0);
                    }
                    else
                    {
                        model.attached.transform.GetComponent<DroneGadget>().station.battery.Reset(model.attached.transform.GetComponent<DroneGadget>().droneModel);
                    }
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnDronePrograms(PacketDronePrograms packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    var drone = model.attached.transform.GetComponent<DroneGadget>();
                    Require.That(packet.Programs.Length == drone.programs.Length, "the drone doesn't have " + packet.Programs.Length + " programs");
                    drone.SetPrograms(drone.ProgramsFromData(packet.Programs));
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnDroneAnimation(PacketDroneAnimation packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    var drone = model.attached.transform.GetComponent<DroneGadget>().drone;
                    // calm-coop: the owner plays its own animations; applying a remote one would clear its pending callbacks.
                    if (DroneAuthority.ShouldApplyRemoteAnimation(drone))
                        drone.animator.SetAnimation((DroneAnimator.Id)packet.Anim);
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnDroneAmmoRemove(PacketDroneAmmoRemove packet, NetworkPlayer player)
        {
            Require.Between(packet.Count, 0, Require.MaxItems);
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().drone.ammo.Decrement(0, packet.Count);
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnDroneAmmoClear(PacketDroneAmmoClear packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().drone.ammo.Clear();
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnDroneAmmoAdd(PacketDroneAmmoAdd packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().drone.ammo.MaybeAddToSpecificSlot((Identifiable.Id)packet.Ident, null, 0, 1);
                }
            }
            packet.SendToAllExcept(player);
        }
        #endregion

        #region Gadgets
        private static void OnGadgetEchoNetTime(PacketGadgetEchoNetTime packet, NetworkPlayer player)
        {
            if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite))
            {
                var echoNet = netSite.Site.GetComponentInChildren<EchoNet>(true);
                if (echoNet != null)
                {
                    echoNet.ResetSpawnTime(echoNet.model);
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnGadgetSnareGordo(PacketGadgetSnareGordo packet, NetworkPlayer player)
        {
            if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite))
            {
                var snare = netSite.Site.GetComponentInChildren<GordoSnare>(true);
                if (snare != null)
                {
                    Globals.HandlePacket = false; // the host picks the gordo and announces it
                    snare.SnareGordo();
                }
            }
        }

        private static void OnGadgetSnareAttach(PacketGadgetSnareAttach packet, NetworkPlayer player)
        {
            Require.Known((Identifiable.Id)packet.Ident);
            Require.That(SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab((Identifiable.Id)packet.Ident) != null, "no bait " + packet.Ident);
            if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite))
            {
                var snare = netSite.Site.GetComponentInChildren<GordoSnare>(true);
                if (snare != null)
                {
                    snare.AttachBait((Identifiable.Id)packet.Ident);
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnGadgetTurrets(PacketGadgetTurrets packet, NetworkPlayer player)
        {
            if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite) && netSite.Region.Owner == player.ID) // only the region owner turns its turrets
            {
                netSite.AddSamples(packet.SendTime, packet.Owner, packet.Turrets);
                packet.SendToAllExcept(player, NetDeliveryMethod.Unreliable);
            }
        }

        private static void OnGadgetExtractorUpdate(PacketGadgetExtractorUpdate packet, NetworkPlayer player)
        {
            Require.Between(packet.cycleEndTime, 0, double.PositiveInfinity); // it never ends while the extractor waits to be emptied
            Require.Finite(packet.nextProduceTime);
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model != null && model.attached != null && model.attached is ExtractorModel)
                {
                    var extractor = (ExtractorModel)model.attached;

                    extractor.cycleEndTime = packet.cycleEndTime;
                    extractor.cyclesRemaining = packet.cyclesRemaining;
                    extractor.nextProduceTime = packet.nextProduceTime;
                    extractor.queuedToProduce = packet.queuedToProduce;

                    if (extractor.cyclesRemaining <= 0)
                    {
                        var extractorScript = extractor.transform.GetComponent<Extractor>();
                        if (extractorScript != null && extractorScript.gameObject.activeInHierarchy)
                        {
                            extractorScript.StartCoroutine(extractorScript.AnimAndDestroy());
                        }
                    }
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnGadgetSpawn(PacketGadgetSpawn packet, NetworkPlayer player)
        {
            var id = (Gadget.Id)packet.Ident;
            Require.Known(id);
            Require.Finite(packet.Rotation);
            var director = SRSingleton<SceneContext>.Instance.GadgetDirector;
            if (!SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model) || model.HasAttached() ||
                director.GetGadgetCount(id) < 1 || !director.CanPlaceGadget(model.transform.GetComponent<GadgetSite>(), id))
            {
                return; // another player was faster
            }

            GameObject prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetGadgetDefinition(id).prefab;
            Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite);
            NetworkRegion.WhileAwake(netSite?.Region, () =>
            {
                var gadgetObj = SRSingleton<SceneContext>.Instance.GameModel.InstantiateGadget(prefab, model);
                gadgetObj.transform.eulerAngles = new Vector3(0, packet.Rotation, 0);
            });
            packet.SendToAll();
            Globals.Announce(() => director.SpendGadget(id));
            GameObject.FindObjectOfType<PlaceGadgetUI>()?.RebuildUI();
        }

        private static void OnGadgetPickUp(PacketGadgetPickUp packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model) &&
                model.HasAttached() && model.attached.ident == (Gadget.Id)packet.Ident)
            {
                var site = model.transform.GetComponent<GadgetSite>();
                if (GordoSnare.HasSnaredGordo(site)) return; // came just now, and would be gone
                Globals.Announce(() =>
                {
                    site.DestroyAttached();
                    SRSingleton<SceneContext>.Instance.GadgetDirector.AddGadget((Gadget.Id)packet.Ident);
                });
                GameObject.FindObjectOfType<PlaceGadgetUI>()?.RebuildUI();
            }
        }

        private static void OnGadgetSpend(PacketGadgetSpend packet, NetworkPlayer player)
        {
            Require.Known((Gadget.Id)packet.ID);
            SRSingleton<SceneContext>.Instance.GadgetDirector.SpendGadget((Gadget.Id)packet.ID);
            packet.SendToAllExcept(player);
        }

        private static void OnGadgetAddBlueprint(PacketGadgetAddBlueprint packet, NetworkPlayer player)
        {
            Require.Known((Gadget.Id)packet.ID);
            if (SRSingleton<SceneContext>.Instance.GadgetDirector.HasBlueprint((Gadget.Id)packet.ID))
            {
                Purchase.GiveBack(packet.Paid);
                return;
            }
            SRSingleton<SceneContext>.Instance.GadgetDirector.AddBlueprint((Gadget.Id)packet.ID);
            GameObject.FindObjectOfType<GadgetBlueprintUI>()?.RebuildUI();
            packet.SendToAllExcept(player);
        }

        private static void OnGadgetAdd(PacketGadgetAdd packet, NetworkPlayer player)
        {
            Require.Known((Gadget.Id)packet.ID);
            SRSingleton<SceneContext>.Instance.GadgetDirector.AddGadget((Gadget.Id)packet.ID);
            packet.SendToAllExcept(player);
        }

        private static void OnGadgetRefineryAdd(PacketGadgetRefineryAdd packet, NetworkPlayer player)
        {
            Require.Known((Identifiable.Id)packet.ID);
            Require.Between(packet.Count, 0, Require.MaxItems);
            SRSingleton<SceneContext>.Instance.GadgetDirector.AddToRefinery((Identifiable.Id)packet.ID, packet.Count, true);
            GameObject.FindObjectOfType<RefineryUI>()?.Rebuild();
            packet.SendToAllExcept(player);
        }

        private static void OnGadgetFabricate(PacketGadgetFabricate packet, NetworkPlayer player)
        {
            Require.Known((Gadget.Id)packet.ID);
            var director = SRSingleton<SceneContext>.Instance.GadgetDirector;
            var definition = SRSingleton<GameContext>.Instance.LookupDirector.GetGadgetDefinition((Gadget.Id)packet.ID);
            Globals.Announce(() =>
            {
                packet.Made = director.CanAddGadget(definition) && director.TryToSpendFromRefinery(definition.craftCosts);
                if (packet.Made)
                {
                    director.AddGadget(definition.id);
                    SRSingleton<SceneContext>.Instance.AchievementsDirector.AddToStat(AchievementsDirector.GameIntStat.FABRICATED_GADGETS, 1);
                    if (definition.buyInPairs)
                    {
                        director.AddGadget(definition.id);
                    }
                }
            });
            GameObject.FindObjectOfType<RefineryUI>()?.Rebuild();
            packet.Send(player);
        }

        private static void OnGadgetRotation(PacketGadgetRotation packet, NetworkPlayer player)
        {
            Require.Finite(packet.Rotation);
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<Gadget>().SetRotation(packet.Rotation);
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnGadgetRemove(PacketGadgetRemove packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.transform.GetComponent<GadgetSite>().DestroyAttached();
                    GameObject.FindObjectOfType<PlaceGadgetUI>()?.RebuildUI();
                }
            }
            packet.SendToAll(); // also to this player, who may have got another gadget there in the meantime
        }
        #endregion

        #region Fashions
        private static void OnFashionDetachAll(PacketFashionDetachAll packet, NetworkPlayer player)
        {
            AttachFashions attachFashions = null;
            if (packet.Type == 1)
            {
                if (Globals.Actors.TryGetValue(packet.IDInt, out NetworkActor netActor))
                {
                    attachFashions = netActor.GetComponentInChildren<AttachFashions>(true);
                }
            }
            else if (packet.Type == 3)
            {
                if (Globals.Gordos.TryGetValue(packet.IDString, out NetworkGordo netGordo))
                {
                    attachFashions = netGordo.GetComponentInChildren<AttachFashions>(true);
                }
            }
            else if (packet.Type == 4)
            {
                if (Globals.GadgetSites.TryGetValue(packet.IDString, out NetworkGadgetSite netGadgetSite))
                {
                    attachFashions = netGadgetSite.GetComponentInChildren<AttachFashions>(true);
                }
            }

            if (attachFashions != null)
            {
                var fashionRemover = Resources.FindObjectsOfTypeAll<FashionRemover>()[0];
                fashionRemover.transform.position = packet.Position;
                fashionRemover.transform.rotation = packet.Rotation;
                attachFashions.DetachAll(fashionRemover);
            }
            packet.SendToAllExcept(player);
        }

        private static void OnFashionAttach(PacketFashionAttach packet, NetworkPlayer player)
        {
            AttachFashions attachFashions = null;
            if (packet.Type == 1)
            {
                if (Globals.Actors.TryGetValue(packet.IDInt, out NetworkActor netActor))
                {
                    attachFashions = netActor.GetComponentInChildren<AttachFashions>(true);
                }
            }
            else if (packet.Type == 3)
            {
                if (Globals.Gordos.TryGetValue(packet.IDString, out NetworkGordo netGordo))
                {
                    attachFashions = netGordo.GetComponentInChildren<AttachFashions>(true);
                }
            }
            else if (packet.Type == 4)
            {
                if (Globals.GadgetSites.TryGetValue(packet.IDString, out NetworkGadgetSite netGadgetSite))
                {
                    attachFashions = netGadgetSite.GetComponentInChildren<AttachFashions>(true);
                }
            }

            if (attachFashions != null)
            {
                var component = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab((Identifiable.Id)packet.Fashion)?.GetComponent<Fashion>();
                if (component != null)
                {
                    attachFashions.Attach(component, !attachFashions.gameObject.activeInHierarchy);
                }
            }
            packet.SendToAllExcept(player);
        }
        #endregion

        #region Pedia
        private static void OnPediaUnlock(PacketPediaUnlock packet, NetworkPlayer player)
        {
            foreach (var id in packet.IDs) Require.Known((PediaDirector.Id)id);
            SRSingleton<SceneContext>.Instance.PediaDirector.Unlock(packet.IDs.Select(i => (PediaDirector.Id)i).ToArray());
            packet.SendToAllExcept(player);
        }

        private static void OnPediaShowPopup(PacketPediaShowPopup packet, NetworkPlayer player)
        {
            Require.Known((PediaDirector.Id)packet.ID);
            SRSingleton<SceneContext>.Instance.PediaDirector.MaybeShowPopup((PediaDirector.Id)packet.ID);
            packet.SendToAllExcept(player);
        }
        #endregion

        #region PuzzleSlots
        private static void OnPuzzleGateActivate(PacketPuzzleGateActivate packet, NetworkPlayer player)
        {
            var puzzleGateActivator = GameObject.FindObjectOfType<PuzzleGateActivator>();
            if (puzzleGateActivator != null && puzzleGateActivator.gameObject.activeInHierarchy)
            {
                puzzleGateActivator.StartCoroutine(puzzleGateActivator.DoDeactivateSequence());
            }
            packet.SendToAllExcept(player);
        }

        private static void OnPuzzleSlotFilled(PacketPuzzleSlotFilled packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllSlots().TryGetValue(packet.ID, out PuzzleSlotModel model))
            {
                if (!model.filled)
                {
                    model.filled = true;
                    var slot = model.gameObj.GetComponent<PuzzleSlot>();
                    SRBehaviour.SpawnAndPlayFX(slot.changeFX, slot.transform.position, slot.transform.rotation);
                    slot.ActivateOnFill();
                    if (slot.puzLockable != null)
                    {
                        slot.puzLockable.NotifySlotChanged(!slot.puzLockable.gameObject.activeInHierarchy);
                        SECTR_AudioCue cueForLastSlot = slot.puzLockable.GetCueForLastSlot();
                        SECTR_AudioSystem.Play(slot.localFillCue, slot.transform.position, false);
                        if (slot.gameObject.activeInHierarchy)
                        {
                            slot.StartCoroutine(slot.DelayedPlayLockCue(cueForLastSlot));
                        }
                    }
                }
            }
            packet.SendToAllExcept(player);
        }
        #endregion

        #region World
        private static void OnWorldMailRead(PacketWorldMailRead packet, NetworkPlayer player)
        {
            var mail = SRSingleton<SceneContext>.Instance.MailDirector.model.allMail.FirstOrDefault(m => m.Equals(new MailDirector.Mail((MailDirector.Type)packet.Type, packet.Key)));

            if (mail != null)
            {
                SRSingleton<SceneContext>.Instance.MailDirector.MarkRead(mail);
            }
            packet.SendToAllExcept(player);
        }

        private static void OnWorldMailSend(PacketWorldMailSend packet, NetworkPlayer player)
        {
            Require.Known((MailDirector.Type)packet.Type);
            SRSingleton<SceneContext>.Instance.MailDirector.SendMail((MailDirector.Type)packet.Type, packet.Key);
            packet.SendToAllExcept(player);
        }

        private static void OnWorldCredits(PacketWorldCredits packet, NetworkPlayer player)
        {
            SRSingleton<GameContext>.Instance.UITemplates.CreateCreditsPrefab(false);
            packet.SendToAllExcept(player);
        }

        private static void OnWorldMarketSold(PacketWorldMarketSold packet, NetworkPlayer player)
        {
            Require.Between(packet.Count, 0, Require.MaxItems);
            Require.Known((Identifiable.Id)packet.Ident);
            SRSingleton<SceneContext>.Instance.EconomyDirector.RegisterSold((Identifiable.Id)packet.Ident, packet.Count);
            SRSingleton<SceneContext>.Instance.AchievementsDirector.AddToStat(AchievementsDirector.GameIdDictStat.PLORT_TYPES_SOLD, (Identifiable.Id)packet.Ident, packet.Count);
            packet.SendToAllExcept(player);
        }

        private static void OnAchievementCounts(PacketAchievementCounts packet, NetworkPlayer player)
        {
            AchievementCounts.Check(packet);
            AchievementCounts.Apply(packet);
            packet.SendToAllExcept(player);
        }

        private static void OnWorldEndTime(PacketWorldEndTime packet, NetworkPlayer player)
        {
            var state = SRSingleton<SceneContext>.Instance.PlayerState;
            Require.That(state.GetEndGameTime().HasValue, "this world has no end");
            Require.Between(packet.Added, 0, TimeDirector.SECS_PER_DAY); // the game gives half a day at a time
            state.SetEndGameTime(state.GetEndGameTime().Value + packet.Added);
            packet.SendToAllExcept(player);
        }

        private static void OnWorldInstrument(PacketWorldInstrument packet)
        {
            var director = SRSingleton<SceneContext>.Instance.InstrumentDirector;
            var instrument = (InstrumentModel.Instrument)packet.Instrument;
            Require.That(director.IsUnlocked(instrument), $"the party doesn't have the instrument {instrument}");
            director.SelectInstrument(instrument);
            packet.New = false;
            packet.SendToAll(); // also to the one who chose, so that the last choice here counts for everyone
        }

        private static void OnRanchAlert(PacketRanchAlert packet, NetworkPlayer player)
        {
            var kind = (RanchAlerts.Kind)packet.Kind;
            Require.Known(kind);
            Require.That(kind != RanchAlerts.Kind.DroneEmpty, "only the host watches the drones");
            Require.Between(packet.Part, 0, RanchParts.Count);
            Require.That(kind == RanchAlerts.Kind.SlimeEscaped ? Identifiable.IsSlime((Identifiable.Id)packet.Ident) : packet.Ident == 0, $"no alert is about {packet.Ident}");
            RanchAlerts.Show(kind, packet.Part, (Identifiable.Id)packet.Ident);
            packet.SendToAllExcept(player);
        }

        private static void OnMapPin(PacketMapPin packet, NetworkPlayer player)
        {
            if (packet.Removed)
            {
                MapPins.Remove(packet.ID); // nothing happens if another player was faster
                return;
            }
            Require.Between(packet.X, 0, MapPins.MapSize.x);
            Require.Between(packet.Y, -MapPins.MapSize.y, 0);
            MapPins.Place(new Vector2(packet.X, packet.Y), player.UUID);
        }

        private static void OnWorldDecorizerSetting(PacketWorldDecorizerSetting packet, NetworkPlayer player)
        {
            Require.Known((Identifiable.Id)packet.Selected);
            var storage = SRSingleton<SceneContext>.Instance.GameModel.decorizer.participants.FirstOrDefault(c => ((DecorizerStorage)c).id == packet.ID);
            if (storage != null)
            {
                ((DecorizerStorage)storage).selected = (Identifiable.Id)packet.Selected;
            }
            packet.SendToAllExcept(player);
        }

        private static void OnWorldDecorizerCleanup(PacketWorldDecorizerCleanup packet)
        {
            foreach (var ident in packet.Idents) Require.Known((Identifiable.Id)ident);
            var storage = SRSingleton<SceneContext>.Instance.GameModel.decorizer.participants.FirstOrDefault(c => ((DecorizerStorage)c).id == packet.ID);
            if (storage != null)
            {
                Globals.HandlePacket = false; // the host does it and announces it
                ((DecorizerStorage)storage).Cleanup(packet.Idents.Select(i => (Identifiable.Id)i));
            }
        }

        private static void OnWorldSelectPalette(PacketWorldSelectPalette packet, NetworkPlayer player)
        {
            Require.Known((RanchDirector.PaletteType)packet.Type);
            Require.That(SRSingleton<SceneContext>.Instance.RanchDirector.paletteDict.ContainsKey((RanchDirector.Palette)packet.Pal), "no palette " + packet.Pal);
            SRSingleton<SceneContext>.Instance.GameModel.GetRanchModel().SelectPalette((RanchDirector.PaletteType)packet.Type, (RanchDirector.Palette)packet.Pal);
            packet.SendToAll(); // also to who sent it: when two choose at once, the last one here counts for everyone
        }

        private static void OnWorldSlimeLook(PacketWorldSlimeLook packet)
        {
            var director = SRSingleton<SceneContext>.Instance.SlimeAppearanceDirector;
            var slime = director.SlimeDefinitions.GetSlimeByIdentifiableId((Identifiable.Id)packet.Slime);
            var look = slime?.GetAppearanceForSet((SlimeAppearance.AppearanceSaveSet)packet.Look);
            Require.That(look != null && director.IsAppearanceUnlocked(slime, look), $"no look {packet.Look} for {packet.Slime}");
            director.UpdateChosenSlimeAppearance(slime, look);
            packet.Chosen = true;
            packet.SendToAll(); // as above
        }

        private static void OnWorldSwitchActivate(PacketWorldSwitchActivate packet, NetworkPlayer player)
        {
            Require.Known((SwitchHandler.State)packet.State);
            if (SRSingleton<SceneContext>.Instance.GameModel.AllSwitches().TryGetValue(packet.ID, out MasterSwitchModel model))
            {
                var master = model.gameObj.GetComponent<WorldStateMasterSwitch>();
                master.SetStateForAll((SwitchHandler.State)packet.State, !model.gameObj.activeInHierarchy);
                master.blockSwitchActivationUntil = Time.time + 2f;
            }
            packet.SendToAllExcept(player);
        }

        private static void OnWorldMapUnlock(PacketWorldMapUnlock packet, NetworkPlayer player)
        {
            Require.Known((ZoneDirector.Zone)packet.Zone);
            SRSingleton<SceneContext>.Instance.PlayerState.UnlockMap((ZoneDirector.Zone)packet.Zone);
            if (SRSingleton<Map>.Instance.mapUI.gameObject.activeInHierarchy)
            {
                SRSingleton<Map>.Instance.mapUI.AddZoneToReveal((ZoneDirector.Zone)packet.Zone);
                SRSingleton<Map>.Instance.mapUI.UpdateZoneFog();
            }
            foreach (var map in Resources.FindObjectsOfTypeAll<MapDataEntry>())
            {
                if (map.zone == (ZoneDirector.Zone)packet.Zone)
                {
                    map.UpdateHologramState();
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnWorldKey(PacketWorldKey packet, NetworkPlayer player)
        {
            if (packet.Added)
            {
                SRSingleton<SceneContext>.Instance.PlayerState.AddKey();
            }
            else
            {
                SRSingleton<SceneContext>.Instance.PlayerState.SpendKey();
            }
            packet.SendToAllExcept(player);
        }

        private static void OnWorldKeyPickup(PacketWorldKeyPickup packet)
        {
            Globals.HandlePacket = false; // the host takes it and announces it
            SlimeKey_OnTriggerEnter.Take(packet.ID);
        }

        private static void OnWorldSlimeGateOpen(PacketWorldSlimeGateOpen packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllDoors().TryGetValue(packet.ID, out AccessDoorModel model) && model.state == AccessDoor.State.LOCKED)
            {
                var door = model.gameObj.GetComponent<AccessDoor>();
                Globals.HandlePacket = false; // the host opens it and announces it
                Resources.FindObjectsOfTypeAll<SlimeGateActivator>().First(g => g.gateDoor == door).Activate();
            }
        }

        private static void OnWorldProgress(PacketWorldProgress packet, NetworkPlayer player)
        {
            var type = (ProgressDirector.ProgressType)packet.Type;
            Require.Known(type);
            if (packet.Amount <= SRSingleton<SceneContext>.Instance.ProgressDirector.GetProgress(type)) // progress never goes back
            {
                Purchase.GiveBack(packet.Paid);
                return;
            }

            SRSingleton<SceneContext>.Instance.ProgressDirector.SetProgress(type, packet.Amount);
            GameObject.FindObjectOfType<CorporatePartnerUI>()?.RebuildUI();
            packet.SendToAllExcept(player);
        }

        private static void OnWorldFastForward(PacketWorldFastForward packet, NetworkPlayer player)
        {
            Require.Between(packet.FastForwardTill, 0, SRSingleton<SceneContext>.Instance.TimeDirector.WorldTime() + 3 * TimeDirector.SECS_PER_DAY); // sleeping and dying skip two nights at most
            SRSingleton<SceneContext>.Instance.TimeDirector.FastForwardTo(packet.FastForwardTill);
            packet.SendToAllExcept(player);
        }
        #endregion

        #region AccessDoors
        /// <summary>This door's screen may be open here, still offering to sell it.</summary>
        internal static void CloseDoorUI(AccessDoor door)
        {
            var ui = GameObject.FindObjectOfType<AccessDoorUI>();
            if (ui != null && ui.door == door) ui.Close();
        }

        private static void OnAccessDoorOpen(PacketAccessDoorOpen packet, NetworkPlayer player)
        {
            Require.Known((AccessDoor.State)packet.State);
            if (SRSingleton<SceneContext>.Instance.GameModel.AllDoors().TryGetValue(packet.ID, out AccessDoorModel model))
            {
                GameObject doorObj = model.gameObj;
                if (doorObj != null && doorObj.GetComponent<AccessDoor>() != null)
                {
                    AccessDoor door = doorObj.GetComponent<AccessDoor>();
                    if (packet.Paid > 0 && door.CurrState != AccessDoor.State.LOCKED)
                    {
                        Purchase.GiveBack(packet.Paid);
                        return;
                    }
                    door.CurrState = (AccessDoor.State)packet.State;
                    CloseDoorUI(door);
                    if (door.linkedDoors != null)
                    {
                        foreach (AccessDoor accessDoor in door.linkedDoors)
                        {
                            if (accessDoor.CurrState == AccessDoor.State.LOCKED)
                            {
                                accessDoor.CurrState = AccessDoor.State.CLOSED;
                            }
                        }
                    }
                    SRSingleton<GameContext>.Instance.AutoSaveDirector.SaveAllNow();
                }
            }
            packet.SendToAllExcept(player);
        }
        #endregion

        #region FX
        private static void OnPlayAudio(PacketPlayAudio packet, NetworkPlayer player)
        {
            if (Globals.Audios.TryGetValue(packet.CueName, out SECTR_AudioCue cue))
            {
                var before = cue.Spatialization;
                cue.Spatialization = SECTR_AudioCue.Spatializations.Local3D;
                SECTR_AudioSystem.Play(cue, packet.Position, packet.Loop);
                cue.Spatialization = before;
            }

            foreach (var p in Globals.Players.Values.ToList())
            {
                if (p.Connection != null && p.ID != player.ID && Vector3.Distance(p.transform.position, packet.Position) < 100)
                {
                    packet.Send(p, NetDeliveryMethod.Unreliable);
                }
            }
        }

        private static void OnIncinerateFX(PacketIncinerateFX packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                var incinerate = model.gameObj.GetComponentInChildren<Incinerate>();
                if (incinerate != null)
                {
                    SRBehaviour.SpawnAndPlayFX(incinerate.ExplosionFX, packet.Position, packet.Rotation);
                    if (packet.Small)
                    {
                        incinerate.incinerateAudio.Cue = incinerate.smallCue;
                        incinerate.incinerateAudio.Play();
                    }
                    else
                    {
                        incinerate.incinerateAudio.Cue = incinerate.largeCue;
                        incinerate.incinerateAudio.Play();
                    }
                    if (packet.Ash)
                    {
                        SRBehaviour.SpawnAndPlayFX(incinerate.ashFX, packet.Position, packet.Rotation);
                    }
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnGlobalFX(PacketGlobalFX packet, NetworkPlayer player)
        {
            if (Globals.FXPrefabs.TryGetValue(packet.Name, out GameObject prefabFX))
            {
                SRBehaviour.SpawnAndPlayFX(prefabFX, packet.Position, Quaternion.identity);
            }
            packet.SendToAllExcept(player);
        }
        #endregion

        #region LandPlots
        private static void OnLandPlotSiloAmmoClear(PacketLandPlotSiloAmmoClear packet, NetworkPlayer player)
        {
            //if (packet.ID.Contains("site"))
            //{
            //    if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel site) && site.HasAttached())
            //    {
            //        var silocatcher = site.transform.GetComponentInChildren<SiloCatcher>();
            //        if (silocatcher != null)
            //        {
            //            silocatcher.storageSilo.ammo.Clear(packet.Slot);
            //        }
            //    }
            //}
            //else
            //{
            //    var storage = SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots()[packet.ID].gameObj.GetComponentsInChildren<SiloCatcher>().First(c => c.type == (SiloCatcher.Type)packet.Type).storageSilo;
            //    storage.ammo.Clear(packet.Slot);
            //}
            if (NetworkAmmo.All.TryGetValue(packet.ID, out NetworkAmmo ammo))
            {
                ammo.Clear(packet.Slot);
                ammo.SendSlot(packet.Slot, player);
            }
            else
            {
                SRMP.Log("NetworkAmmo not found for clear: " + packet.ID, "SERVER");
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotSiloAmmoRemove(PacketLandPlotSiloAmmoRemove packet, NetworkPlayer player)
        {
            Require.Between(packet.Count, 0, Require.MaxItems);
            //if (packet.ID.Contains("site"))
            //{
            //    if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel site) && site.HasAttached())
            //    {
            //        var silocatcher = site.transform.GetComponentInChildren<SiloCatcher>();
            //        if (silocatcher != null)
            //        {
            //            silocatcher.storageSilo.ammo.Decrement(packet.Slot, packet.Count);
            //        }
            //    }
            //}
            //else
            //{
            //    var storage = SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots()[packet.ID].gameObj.GetComponentsInChildren<SiloCatcher>().First(c => c.type == (SiloCatcher.Type)packet.Type).storageSilo;
            //    storage.ammo.Decrement(packet.Slot, packet.Count);
            //}
            if (NetworkAmmo.All.TryGetValue(packet.ID, out NetworkAmmo ammo))
            {
                bool taken = ammo.Slots[packet.Slot] != null;
                if (taken)
                {
                    ammo.Decrement(packet.Slot, packet.Count);
                }
                ammo.SendSlot(packet.Slot, player);
                if (!taken)
                {
                    return;
                }
            }
            else
            {
                SRMP.Log("NetworkAmmo not found for remove: " + packet.ID, "SERVER");
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotSiloAmmoAdd(PacketLandPlotSiloAmmoAdd packet, NetworkPlayer player)
        {
            Require.Between(packet.Count, 0, Require.MaxItems);
            //if (packet.ID.Contains("site"))
            //{
            //    if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel site) && site.HasAttached())
            //    {
            //        var silocatcher = site.transform.GetComponentInChildren<SiloCatcher>();
            //        if (silocatcher != null)
            //        {
            //            silocatcher.storageSilo.ammo.MaybeAddToSpecificSlot((Identifiable.Id)packet.Ident, null, packet.Slot, packet.Count, packet.Overflow);
            //        }
            //    }
            //}
            //else
            //{
            //    var storage = SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots()[packet.ID].gameObj.GetComponentsInChildren<SiloCatcher>().First(c => c.type == (SiloCatcher.Type)packet.Type).storageSilo;
            //    storage.ammo.MaybeAddToSpecificSlot((Identifiable.Id)packet.Ident, null, packet.Slot, packet.Count, packet.Overflow);
            //}
            if (NetworkAmmo.All.TryGetValue(packet.ID, out NetworkAmmo ammo))
            {
                bool added = ammo.MaybeAddToSpecificSlot((Identifiable.Id)packet.Ident, null, packet.Slot, packet.Count, packet.Overflow);
                ammo.SendSlot(packet.Slot, player);
                if (!added) // someone else filled it first
                {
                    ammo.GiveBack((Identifiable.Id)packet.Ident, packet.Slot, packet.Count);
                    return;
                }
            }
            else
            {
                SRMP.Log("NetworkAmmo not found for add: " + packet.ID);
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotSiloTake(PacketLandPlotSiloTake packet, NetworkPlayer player)
        {
            Require.Known((RegionRegistry.RegionSetId)packet.RegionSet);
            if (TakeOut(packet))
            {
                // The item is in the world from here on, so when the guest's connection dies now it lies in front of the storage.
                Globals.Announce(() =>
                {
                    var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab((Identifiable.Id)packet.Ident);
                    var item = SRBehaviour.InstantiateActor(prefab, (RegionRegistry.RegionSetId)packet.RegionSet, packet.Position, packet.Rotation).GetComponent<NetworkActor>();
                    item.GiveTo(player.ID);
                    packet.Actor = item.ID;
                });
                packet.Send(player);
            }
        }

        /// <summary>Takes the item out and tells the others, or returns false when it is no longer there.</summary>
        private static bool TakeOut(PacketLandPlotSiloTake packet)
        {
            var id = (Identifiable.Id)packet.Ident;
            switch ((SiloCatcher.Type)packet.CatcherType)
            {
                case SiloCatcher.Type.DECORIZER:
                    if (!SRSingleton<SceneContext>.Instance.GameModel.decorizer.Remove(id)) return false;
                    new PacketLandPlotSiloRemove() { Ident = packet.Ident }.Send();
                    return true;
                case SiloCatcher.Type.VIKTOR_STORAGE:
                    var storage = (GlitchStorage)SRSingleton<SceneContext>.Instance.GameModel.Glitch.storage[packet.ID].participant;
                    if (storage.selected != id || !storage.Remove(out _)) return false;
                    PacketWorldViktorStorage.Describe(packet.ID).Send();
                    return true;
                default:
                    if (!NetworkAmmo.All.TryGetValue(packet.ID, out NetworkAmmo ammo) || ammo.GetSlotName(packet.Slot) != id) return false;
                    Globals.Announce(() => ammo.Decrement(packet.Slot));
                    return true;
            }
        }

        private static void OnLandPlotStartCollection(PacketLandPlotStartCollection packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                var collector = model.gameObj.GetComponentInChildren<PlortCollector>();
                if (collector != null)
                {
                    collector.StartCollection();
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotPlantGarden(PacketLandPlotPlantGarden packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                var ident = (Identifiable.Id)packet.Type;
                GardenCatcher garden = model.gameObj.GetComponentInChildren<GardenCatcher>(true);
                if (garden != null)
                {
                    if (ident != Identifiable.Id.NONE && garden.CanAccept(ident))
                    {
                        if (model.gameObj.activeInHierarchy)
                        {
                            garden.Plant(ident, false);
                        }
                        else
                        {
                            GameObject gameObject = GameObject.Instantiate<GameObject>(garden.activator.HasUpgrade(LandPlot.Upgrade.DELUXE_GARDEN) ? garden.deluxeDict[ident] : garden.plantableDict[ident], garden.activator.transform.position, garden.activator.transform.rotation);
                            garden.activator.Attach(gameObject, true, false, null);
                        }
                    }
                    else if (ident == Identifiable.Id.NONE)
                    {
                        Destroyer.Destroy(garden.activator.attached, "LandPlot.DestroyAttached");
                        garden.activator.attached = null;
                        garden.activator.model.attachedId = SpawnResource.Id.NONE;
                    }
                    else // someone else planted first: the guest gets that crop in place of its own, and its item back
                    {
                        packet.Type = (ushort)Identifiable.Id.NONE;
                        packet.Send(player);
                        packet.Type = (ushort)garden.activator.GetAttachedCropId();
                        packet.Send(player);
                        Globals.Announce(() => SRBehaviour.InstantiateActor(SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(ident), model.gameObj.GetInParent<Region>().setId, garden.transform.position + Vector3.up, Quaternion.identity));
                        return;
                    }
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotUpgrade(PacketLandPlotUpgrade packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel landPlot))
            {
                var upgrade = (LandPlot.Upgrade)packet.Upgrade;
                Require.Known(upgrade);
                if (landPlot.HasUpgrade(upgrade)) Purchase.GiveBack(packet.Paid);
                GameObject plotObj = landPlot.gameObj;
                //SRMP.Log($"Upgrade {plotObj.name} with {upgrade}", "SERVER");
                if (plotObj != null && !landPlot.HasUpgrade(upgrade))
                {
                    NetworkRegion.WhileAwake(Globals.LandPlots[packet.ID].Region, () => plotObj.GetComponentInChildren<LandPlot>(true).AddUpgrade(upgrade));
                    GameObject.FindObjectOfType<LandPlotUI>()?.RebuildUI();
                }
            }
            packet.SendToAllExcept(player);
        }

        /// <summary>Puts there what another player has put there, or nothing if they have torn it down.</summary>
        internal static void ReplaceLandPlot(LandPlotModel plot, LandPlot.Id type)
        {
            // A plot's screen that is open here is about the plot that was there before.
            var ui = GameObject.FindObjectOfType<LandPlotUI>();
            if (ui != null && ui.activator.transform.parent == plot.gameObj.transform) ui.Close();

            plot.siloStorageIndices = new int[plot.siloStorageIndices.Length]; // the game forgets everything else about the old one by itself
            plot.InstantiatePlot(SRSingleton<GameContext>.Instance.LookupDirector.GetPlotPrefab(type), false);
            plot.Init();

            plot.gameObj.GetComponentInChildren<LandPlot>(true)?.Awake();
            plot.gameObj.GetComponentInChildren<GardenCatcher>(true)?.Awake();
            plot.gameObj.GetComponentInChildren<SiloStorage>(true)?.Awake();

            plot.NotifyParticipants();
        }

        private static void OnLandPlotReplace(PacketLandPlotReplace packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                if ((byte)model.typeId != packet.Old) // another player replaced it first, and this guest hears of that next
                {
                    Purchase.GiveBack(packet.Paid);
                    return;
                }
                if (model.gameObj != null)
                {
                    ReplaceLandPlot(model, (LandPlot.Id)packet.Type);
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotCollect(PacketLandPlotCollect packet, NetworkPlayer player)
        {
            Require.Finite(packet.collectorNextTime);
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                var collector = model.gameObj.GetComponentInChildren<PlortCollector>();
                model.collectorNextTime = packet.collectorNextTime;
                if (collector != null)
                {
                    collector.endCollectAt = packet.endCollectAt;
                    collector.forceCollectUntil = packet.forceCollectUntil;
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotFeed(PacketLandPlotFeed packet, NetworkPlayer player)
        {
            var now = SRSingleton<SceneContext>.Instance.TimeDirector.WorldTime();
            Require.Between(packet.NextTime, now - 3 * TimeDirector.SECS_PER_DAY, now + TimeDirector.SECS_PER_DAY); // the feeder steps from there to now
            Require.Between(packet.Remaining, 0, Require.MaxItems);
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                model.nextFeedingTime = packet.NextTime;
                model.remainingFeedOperations = packet.Remaining;
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotFeederSpeed(PacketLandPlotFeederSpeed packet, NetworkPlayer player)
        {
            Require.Known((SlimeFeeder.FeedSpeed)packet.Speed);
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                model.gameObj.GetComponentInChildren<SlimeFeeder>(true).SetFeederSpeed((SlimeFeeder.FeedSpeed)packet.Speed);
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotSiloSlot(PacketLandPlotSiloSlot packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                var activator = model.gameObj.GetComponentsInChildren<SiloStorageActivator>(true).FirstOrDefault(a => a.activatorIdx == packet.ActivatorID);
                if (activator != null)
                {
                    Require.Between(packet.Slot, 0, activator.siloSlotUIs.Count - 1);
                    model.siloStorageIndices[packet.ActivatorID] = packet.Slot;
                    activator.OnActiveSlotChanged();
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotAsh(PacketLandPlotAsh packet, NetworkPlayer player)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                var ash = model.gameObj.GetComponentInChildren<FillableAshSource>(true);
                Require.Between(packet.Amount, 0, ash.maxUnits);
                model.ashUnits = packet.Amount;
                ash.UpdateAshPosition();
            }
            packet.SendToAllExcept(player);
        }

        private static void OnLandPlotSiloInsert(PacketLandPlotSiloInsert packet, NetworkPlayer player)
        {
            var id = (Identifiable.Id)packet.Ident;
            if ((SiloCatcher.Type)packet.CatcherType == SiloCatcher.Type.VIKTOR_STORAGE)
            {
                var storage = (GlitchStorage)SRSingleton<SceneContext>.Instance.GameModel.Glitch.storage[packet.ID].participant;
                if (!storage.Add(id)) // someone else put something in first
                {
                    NetworkAmmo.GiveBack(id, storage.GetComponentInChildren<SiloCatcher>(true).transform, 1);
                }
                PacketWorldViktorStorage.Describe(packet.ID).Send();
                return;
            }
            Require.That(SRSingleton<SceneContext>.Instance.GameModel.decorizer.Add(id), $"the decorizer takes no {id}");
            packet.SendToAllExcept(player);
        }
        #endregion

        #region Regions
        private static void OnRegionChange(PacketRegionChange packet, NetworkPlayer player)
        {
            if (Globals.Regions.TryGetValue(packet.ID, out NetworkRegion netRegion))
            {
                if (packet.Load)
                {
                    netRegion.AddPlayer(player);
                }
                else
                {
                    netRegion.RemovePlayer(player);
                }
            }
        }

        private static void OnRegionOwner(PacketRegionOwner packet, NetworkPlayer player)
        {
            if (Globals.Regions.TryGetValue(packet.ID, out NetworkRegion netRegion))
            {
                if (packet.Owner == 0 && netRegion.Owner == player.ID)
                {
                    netRegion.OnLetGo();
                }
                else if (packet.Owner != 0 && netRegion.Owner == 0)
                {
                    packet.Owner = player.ID;
                    netRegion.SetOwnership(packet.Owner);
                    packet.SendToAll();
                }
                else if (netRegion.Owner != player.ID) // else it knows, or will have to let go
                {
                    packet.Owner = netRegion.Owner;
                    packet.Send(player);
                }
            }
        }

        private static void OnSpawnResources(PacketSpawnResources packet, NetworkPlayer player)
        {
            foreach (var data in packet.SpawnResources)
            {
                Require.Finite(data.StoredWater);
                Require.Between(data.NextSpawnTime, float.MinValue, double.PositiveInfinity); // infinite for one that grows nothing
            }
            foreach (var data in packet.SpawnResources)
            {
                NetworkSpawnResource.Find(data.PlotID, data.ResourceID)?.SetState(data);
            }
            packet.SendToAllExcept(player);
        }

        private static void OnSpawnResourceWater(PacketSpawnResourceWater packet, NetworkPlayer player)
        {
            Require.Between(packet.Amount, 0, Require.MaxItems);
            var netSpawnResource = NetworkSpawnResource.Find(packet.PlotID, packet.ResourceID);
            if (netSpawnResource != null && netSpawnResource.IsReady)
            {
                netSpawnResource.SpawnResource.AddLiquid(Identifiable.Id.WATER_LIQUID, packet.Amount);
                netSpawnResource.ShowWater();
            }
            packet.SendToAllExcept(player);
        }
        #endregion

        #region Actors
        private static void OnActorFX(PacketActorFX packet, NetworkPlayer player)
        {
            bool known = Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor);
            if (NetworkActorFX.OwnerOnly((PacketActorFX.FXType)packet.Type) && !(known && netActor.Owner == player.ID)) return;
            if (known && !NetworkActorFX.InReach(netActor, packet)) return;
            if (known) NetworkActorFX.Apply(netActor, packet);
            packet.SendToAllExcept(player);
        }

        private static void OnActorHit(PacketActorHit packet, NetworkPlayer player)
        {
            packet.Player = player.ID;
            SlimeHits.Receive(packet);
            packet.SendToAllExcept(player);
        }

        private static void OnActorGlitch(PacketActorGlitch packet, NetworkPlayer player)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                var disguise = netActor.GetComponent<GlitchSlime>();
                Require.That(disguise != null, $"{(Identifiable.Id)netActor.Ident} can't be a disguise");
                disguise.enabled = true;
            }
            packet.SendToAllExcept(player);
        }

        private static void OnActorFeral(PacketActorFeral packet, NetworkPlayer player)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                var slimeFeral = netActor.GetComponentInChildren<SlimeFeral>(true);
                if (slimeFeral != null)
                {
                    if (packet.Feral)
                    {
                        slimeFeral.SetFeral();
                    }
                    else
                    {
                        slimeFeral.ClearFeral(packet.Deagitate);
                    }
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnActorEmotions(PacketActorEmotions packet, NetworkPlayer player)
        {
            Require.Finite(packet.Agitation);
            Require.Finite(packet.Fear);
            Require.Finite(packet.Hunger);
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                netActor.SetEmotions(packet);
            }
            packet.SendToAllExcept(player);
        }

        private static void OnActorReproduceTime(PacketActorReproduceTime packet, NetworkPlayer player)
        {
            Require.Finite(packet.Time);
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                var reproduce = netActor.GetComponentInChildren<Reproduce>(true);
                if (reproduce != null)
                {
                    reproduce.model.nextReproduceTime = packet.Time;
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnActorResourceState(PacketActorResourceState packet, NetworkPlayer player)
        {
            Require.Between(packet.ProgressTime, float.MinValue, double.MaxValue); // the latter once it is done
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                var cycle = netActor.GetComponentInChildren<ResourceCycle>(true);
                if (cycle != null)
                {
                    var state = (ResourceCycle.State)packet.State;
                    //SRMP.Log($"Resource state for {netActor.name} ({netActor.ID}): {state}", "SERVER");
                    if (state == ResourceCycle.State.RIPE)
                    {
                        cycle.Ripen();
                        if (cycle.vacuumableWhenRipe)
                        {
                            cycle.vacuumable.enabled = true;
                        }
                        if (cycle.gameObject.transform.localScale.x < cycle.defaultScale.x * 0.33f)
                        {
                            cycle.gameObject.transform.localScale = cycle.defaultScale * 0.33f;
                        }
                        TweenUtil.ScaleTo(cycle.gameObject, cycle.defaultScale, 4f, Ease.InOutQuad);
                    }
                    else if (state == ResourceCycle.State.EDIBLE)
                    {
                        cycle.MakeEdible();
                        cycle.additionalRipenessDelegate = null;
                        var rigid = cycle.GetComponent<Rigidbody>();
                        rigid.isKinematic = false;
                        if (packet.PreparingToRelease)
                        {
                            cycle.preparingToRelease = false;
                            cycle.releaseAt = 0f;
                            cycle.toShake.localPosition = cycle.toShakeDefaultPos;
                            if (cycle.releaseCue != null)
                            {
                                SECTR_PointSource component = cycle.GetComponent<SECTR_PointSource>();
                                component.Cue = cycle.releaseCue;
                                component.Play();
                            }
                        }
                        rigid.WakeUp();
                        cycle.Eject(rigid);
                        cycle.DetachFromJoint();
                        if (cycle.hasVacuumable)
                        {
                            cycle.vacuumable.Pending = false;
                        }
                    }
                    else if (state == ResourceCycle.State.ROTTEN)
                    {
                        cycle.Rot();
                        cycle.SetRotten(!cycle.gameObject.activeInHierarchy);
                    }
                    cycle.model.progressTime = packet.ProgressTime;
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnActorResourceAttach(PacketActorResourceAttach packet, NetworkPlayer player)
        {
            if (packet.PlotID.Length < 1)
            {
                if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor) && Globals.SpawnResources.TryGetValue(packet.ResourceID, out NetworkSpawnResource netSpawnResource))
                {
                    var cycle = netActor.GetComponentInChildren<ResourceCycle>(true);
                    var joint = netSpawnResource.SpawnResource.SpawnJoints[packet.JointIndex];
                    //SRMP.Log($"Adding {cycle.name} to {joint.gameObject.GetGameObjectPath()}", "SERVER");
                    cycle?.Attach(joint, new ResourceCycle.AdditionalRipeness(netSpawnResource.SpawnResource.AdditionalRipenessPerSecond), null);
                }
            }
            else
            {
                if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor) && SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.PlotID, out LandPlotModel model))
                {
                    var cycle = netActor.GetComponentInChildren<ResourceCycle>(true);
                    var spawner = model.gameObj.GetComponentInChildren<SpawnResource>(true);
                    var joint = spawner.SpawnJoints[packet.JointIndex];
                    //SRMP.Log($"Adding {cycle.name} to {joint.gameObject.GetGameObjectPath()}", "SERVER");
                    cycle?.Attach(joint, new ResourceCycle.AdditionalRipeness(spawner.AdditionalRipenessPerSecond), null);
                }
            }
            packet.SendToAllExcept(player);
        }

        private static void OnActorOwner(PacketActorOwner packet, NetworkPlayer player)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                if (packet.Owner != 0)
                {
                    netActor.GiveTo(player.ID);
                }
                else if (netActor.Owner == player.ID)
                {
                    netActor.OnLetGo();
                }
            }
        }

        private static void OnActorPositions(PacketActorPositions packet, NetworkPlayer player)
        {
            for (int i = packet.Poses.Count - 1; i >= 0; i--)
            {
                var pose = packet.Poses[i];
                if (Globals.Actors.TryGetValue(pose.ID, out NetworkActor netActor) && netActor.Owner == player.ID)
                {
                    netActor.AddSample(packet.SendTime, packet.Owner, pose.Position, pose.Rotation);
                }
                else
                {
                    packet.Poses.RemoveAt(i);
                }
            }
            if (packet.Poses.Count > 0)
            {
                packet.SendToAllExcept(player, packet.Delivery);
            }
        }

        private static void OnActorDestroy(PacketActorDestroy packet, NetworkPlayer player)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                Globals.Actors.Remove(netActor.ID);
                packet.SendToAllExcept(player);
                Destroyer.DestroyActor(netActor.gameObject, "NetworkHandlerServer.OnActorDestroy");
                netActor.OnDestroyEffect(); // last, so that an actor without its effect is destroyed all the same
            }
        }

        private static void OnActorSpawn(PacketActorSpawn packet, NetworkPlayer player)
        {
            if (!Globals.Actors.ContainsKey(packet.ID))
            {
                Require.Known((RegionRegistry.RegionSetId)packet.RegionSet);
                var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab((Identifiable.Id)packet.Ident);
                Require.That(prefab != null, "no actor " + packet.Ident);
                var actorObj = SRBehaviour.InstantiateActor(prefab, (RegionRegistry.RegionSetId)packet.RegionSet, packet.Position, packet.Rotation, false);
                var netActor = actorObj.AddComponent<NetworkActor>();
                netActor.ID = packet.ID;
                netActor.Owner = player.ID;
                netActor.Ident = packet.Ident;
                netActor.RegionSet = packet.RegionSet;
                netActor.PlaceAt(packet.Position, packet.Rotation);
                netActor.KnownPlayers.AddRange(Globals.Players.Values.Where(p => p.HasLoaded));

                packet.Owner = player.ID;
                packet.SendToAllExcept(player);

                Globals.Actors.Add(netActor.ID, netActor);
            }
            else
            {
                SRMP.Log($"Dublicate Actor ID: {packet.ID}");
            }
        }
        #endregion

        #region Players
        private static void OnPlayerChat(PacketPlayerChat packet, NetworkPlayer player)
        {
            packet.message = player.Username + ": " + ChatUI.Shorten(packet.message, ChatUI.MaxInputLength);
            packet.SendToAll();

            ChatUI.Instance.AddChatMessage(packet.message);
        }

        private static void OnPlayerUpgradeUnlock(PacketPlayerUpgradeUnlock packet, NetworkPlayer player)
        {
            Require.Known((PlayerState.Upgrade)packet.Upgrade);
            if (!SRSingleton<SceneContext>.Instance.PlayerState.HasUpgrade((PlayerState.Upgrade)packet.Upgrade) &&
                !SRSingleton<SceneContext>.Instance.PlayerState.model.availUpgrades.Contains((PlayerState.Upgrade)packet.Upgrade))
            {
                SRSingleton<SceneContext>.Instance.PlayerState.model.availUpgrades.Add((PlayerState.Upgrade)packet.Upgrade);
                SRSingleton<SceneContext>.Instance.PlayerState.popupDir.QueueForPopup(new PlayerState.AvailUpgradePopupCreator((PlayerState.Upgrade)packet.Upgrade));
                SRSingleton<SceneContext>.Instance.PlayerState.popupDir.MaybePopupNext();
            }
            SRSingleton<SceneContext>.Instance.PlayerState.model.upgradeLocks.Remove((PlayerState.Upgrade)packet.Upgrade);

            packet.SendToAllExcept(player);
        }

        private static void OnPlayerUpgrade(PacketPlayerUpgrade packet, NetworkPlayer player)
        {
            Require.Known((PlayerState.Upgrade)packet.Upgrade);
            if (SRSingleton<SceneContext>.Instance.PlayerState.HasUpgrade((PlayerState.Upgrade)packet.Upgrade))
            {
                Purchase.GiveBack(packet.Paid);
                return;
            }
            SRSingleton<SceneContext>.Instance.PlayerState.AddUpgrade((PlayerState.Upgrade)packet.Upgrade);
            GameObject.FindObjectOfType<PersonalUpgradeUI>()?.RebuildUI();
            packet.SendToAllExcept(player);
        }

        private static void OnPlayerCurrencyDisplay(PacketPlayerCurrencyDisplay packet, NetworkPlayer player)
        {
            SRSingleton<SceneContext>.Instance.PlayerState.SetCurrencyDisplay(packet.IsNull ? null : new int?(packet.Currency));
            if (packet.IsNull)
            {
                SRSingleton<PopupElementsUI>.Instance.CreateCoinsPopup(packet.Currency, PlayerState.CoinsType.DRONE);
            }
            packet.SendToAllExcept(player);
        }

        private static void OnPlayerCurrency(PacketPlayerCurrency packet, NetworkPlayer player)
        {
            Require.Known((PlayerState.CoinsType)packet.Type);
            SRSingleton<SceneContext>.Instance.PlayerState.model.currency += packet.Adjust;
            SRSingleton<PopupElementsUI>.Instance.CreateCoinsPopup(packet.Adjust, (PlayerState.CoinsType)packet.Type);
            if (SRSingleton<SceneContext>.Instance.PlayerState.model.currency < 0)
            {
                SRSingleton<SceneContext>.Instance.PlayerState.model.currency = 0;
            }

            packet.Total = SRSingleton<SceneContext>.Instance.PlayerState.model.currency;
            packet.Player = player.ID;
            packet.SendToAll();
        }

        private static void OnPlayerFX(PacketPlayerFX packet, NetworkPlayer player)
        {
            var type = (PacketPlayerFX.FXType)packet.Type;

            switch (type)
            {
                case PacketPlayerFX.FXType.Capture:
                    SRBehaviour.SpawnAndPlayFX(player.CaptureFX, player.VacTransform.gameObject, Vector3.zero, Quaternion.identity);
                    break;
                case PacketPlayerFX.FXType.CaptureFailed:
                    SRBehaviour.SpawnAndPlayFX(player.CaptureFailedFX, player.VacTransform.gameObject, Vector3.zero, Quaternion.identity);
                    break;
                case PacketPlayerFX.FXType.Shoot:
                    SRBehaviour.SpawnAndPlayFX(player.ShootFX, player.VacTransform.gameObject, Vector3.zero, Quaternion.identity);
                    break;
                case PacketPlayerFX.FXType.VacAudio:
                    player.SetVacAudio(packet.Enable);
                    break;
                case PacketPlayerFX.FXType.Vac:
                    player.VacFX.SetActive(packet.Enable);
                    break;
                case PacketPlayerFX.FXType.Airburst:
                    player.Airburst();
                    break;
                case PacketPlayerFX.FXType.JetpackAudio:
                    player.SetJetpackAudio(packet.Enable);
                    break;
                case PacketPlayerFX.FXType.KnockedOut:
                    player.IsKnockedOut = packet.Enable;
                    break;
            }

            packet.ID = player.ID;
            packet.SendToAllExcept(player);
        }

        private static void OnPlayerAnimation(PacketPlayerAnimation packet, NetworkPlayer player)
        {
            if (player.HasLoaded)
            {
                packet.ID = player.ID;
                packet.SendToAllExcept(player, NetDeliveryMethod.Unreliable); // before reading the data, which empties it

                switch (packet.Type)
                {
                    case (byte)PacketPlayerAnimation.AnimationType.Speed:
                        player.ReadAnimatorSpeed(packet.internalData);
                        break;
                    case (byte)PacketPlayerAnimation.AnimationType.Layer:
                        player.ReadAnimatorLayer(packet.internalData);
                        break;
                    case (byte)PacketPlayerAnimation.AnimationType.Parameters:
                        player.ReadParameters(packet.internalData);
                        break;
                }
            }
        }

        private static void OnPlayerVacpack(PacketPlayerVacpack packet, NetworkPlayer player)
        {
            try
            {
                player.Vacpack = JsonConvert.DeserializeObject<List<VacpackSlot>>(packet.Slots);
            }
            catch (JsonException e)
            {
                SRMP.Log($"Ignoring an unreadable vacpack from {player}: {e.Message}");
            }
        }

        private static void OnPlayerPosition(PacketPlayerPosition packet, NetworkPlayer netPlayer)
        {
            if (netPlayer.HasLoaded)
            {
                Require.Known((RegionRegistry.RegionSetId)packet.RegionSet);
                Require.Finite(packet.Rotation);
                Require.Finite(packet.WeaponY);
                netPlayer.AddSample(packet.SendTime, packet.Position, packet.Rotation, packet.WeaponY);
                netPlayer.CurrentRegionSet = (RegionRegistry.RegionSetId)packet.RegionSet;
                packet.ID = netPlayer.ID;
                packet.SendToAllExcept(netPlayer, NetDeliveryMethod.ReliableSequenced, netPlayer.ID);
            }
        }

        // a guest asking for another player to be moved: the host moves itself, or passes the command on
        private static void OnPlayerTeleport(PacketPlayerTeleport packet, NetworkPlayer netPlayer)
        {
            Require.Known((RegionRegistry.RegionSetId)packet.RegionSet);
            Require.Finite(packet.Rotation);
            if (!Globals.Players.TryGetValue(packet.ID, out NetworkPlayer target) || !target.HasLoaded)
            {
                return;
            }
            if (target.IsLocal)
            {
                SRSingleton<SceneContext>.Instance.player.transform.position = packet.Position;
                SRSingleton<SceneContext>.Instance.player.transform.eulerAngles = new Vector3(0, packet.Rotation, 0);
                SRSingleton<SceneContext>.Instance.PlayerState.model.SetCurrRegionSet((RegionRegistry.RegionSetId)packet.RegionSet);

                SRSingleton<Overlay>.Instance.PlayTeleport();
            }
            else
            {
                packet.Send(target);
            }
        }

        private static void OnPlayerBitten(PacketPlayerBitten packet, NetworkPlayer player)
        {
            if (!Globals.Actors.TryGetValue(packet.Slime, out NetworkActor slime) || slime.Owner != player.ID) return;
            Hunting.Receive(packet);
            packet.SendToAllExcept(player);
        }

        private static void OnPing(PacketPing packet, NetworkPlayer player)
        {
            Require.Known((RegionRegistry.RegionSetId)packet.RegionSet);
            packet.Player = player.ID;
            packet.Name = ChatUI.Shorten(packet.Name, Pings.LongestName);
            Pings.Instance.Show(packet);
            packet.SendToAllExcept(player);
        }

        private static void OnTeleportAsk(PacketTeleportAsk packet, NetworkPlayer player)
        {
            if (!Globals.Players.TryGetValue(packet.Friend, out var friend) || !friend.HasLoaded) return; // the visitor sees that they left
            packet.Visitor = player.ID;
            if (friend.IsLocal) Teleport.Instance.Answer(player.ID).Send(player);
            else packet.Send(friend);
        }

        private static void OnTeleportAnswer(PacketTeleportAnswer packet, NetworkPlayer player)
        {
            Require.Known((Teleport.Place)packet.Place);
            Require.Known((RegionRegistry.RegionSetId)packet.RegionSet);
            Require.Finite(packet.Rotation);
            if (!Globals.Players.TryGetValue(packet.Visitor, out var visitor)) return;
            packet.Friend = player.ID;
            if (visitor.IsLocal) Teleport.Instance.OnAnswer(packet);
            else packet.Send(visitor);
        }

        private static void OnPlayerLoaded(PacketPlayerLoaded packet, NetworkPlayer player)
        {
            if (player.HasLoaded) return;

            Try("send the world data", player, () => new PacketWorldData()
            {
                Seed = SRSingleton<SceneContext>.Instance.EconomyDirector.worldModel.econSeed,
                Prices = SRSingleton<SceneContext>.Instance.EconomyDirector.currValueMap.ToDictionary(k => (ushort)k.Key, v => v.Value),
                Saturation = SRSingleton<SceneContext>.Instance.EconomyDirector.worldModel.marketSaturation.ToDictionary(k => (ushort)k.Key, v => v.Value),
                Keys = SRSingleton<SceneContext>.Instance.GameModel.player.keys,
                Currency = SRSingleton<SceneContext>.Instance.GameModel.player.currency,
                WorldTime = SRSingleton<SceneContext>.Instance.GameModel.world.worldTime,
                AvailUpgrades = SRSingleton<SceneContext>.Instance.GameModel.player.availUpgrades.Select(u => (byte)u).ToList(),
                Upgrades = SRSingleton<SceneContext>.Instance.GameModel.player.upgrades.Select(u => (byte)u).ToList(),
                MapUnlocks = SRSingleton<SceneContext>.Instance.GameModel.player.unlockedZoneMaps.Select(m => (byte)m).ToList(),
                Palette = SRSingleton<SceneContext>.Instance.GameModel.ranch.selectedPalettes.ToDictionary(p => (byte)p.Key, x => (ushort)x.Value),
                Progress = SRSingleton<SceneContext>.Instance.ProgressDirector.model.progressDict.ToDictionary(p => (ushort)p.Key, x => x.Value),
                GadgetsModel = SRSingleton<SceneContext>.Instance.GadgetDirector.model,
                PediaUnlocks = SRSingleton<SceneContext>.Instance.PediaDirector.pediaModel.unlocked.Select(u => (ushort)u).ToList(),
                Mails = SRSingleton<SceneContext>.Instance.MailDirector.model.allMail,
                LemonTrees = Globals.LemonTrees,
                EndTime = SRSingleton<SceneContext>.Instance.PlayerState.GetEndGameTime() ?? 0,
                PlortsSold = SRSingleton<SceneContext>.Instance.AchievementsDirector.GetGameIdDictStat(AchievementsDirector.GameIdDictStat.PLORT_TYPES_SOLD).ToDictionary(p => (ushort)p.Key, p => p.Value),
                Reached = AchievementCounts.Reached()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the holidays", player, () => // before the gordos, which it brings in
            {
                var world = SRSingleton<SceneContext>.Instance.GameModel;
                new PacketWorldHolidays()
                {
                    PartyGordos = world.GetHolidayModel().eventGordos.Select(e => e.id).ToList(),
                    EchoNoteGordos = world.GetHolidayModel().eventEchoNoteGordos.Select(e => e.id).ToList(),
                    BurstEchoNoteGordos = world.AllEchoNoteGordos().Where(g => g.Value.state == EchoNoteGordoModel.State.POPPED).Select(g => g.Key).ToList(),
                    Instruments = world.GetInstrumentModel().GetUnlockedInstruments().Select(i => i.ToString()).ToList(),
                    Instrument = (short)world.GetInstrumentModel().GetCurrentlySelectedInstrument()
                }.Send(player);
            });

            Try("send the slimes' looks", player, () =>
            {
                var looks = SRSingleton<SceneContext>.Instance.GameModel.GetAppearancesModel();
                foreach (var slime in looks.unlocks)
                {
                    foreach (var look in slime.Value.Where(l => l != SlimeAppearance.AppearanceSaveSet.CLASSIC)) // what the guest's own world has
                    {
                        new PacketWorldSlimeLook() { Slime = (ushort)slime.Key, Look = (byte)look, Chosen = looks.selections[slime.Key] == look }.Send(player);
                    }
                }
            });

            Try("send the map pins", player, () =>
            {
                foreach (int pin in MapPins.All.Keys) MapPins.Describe(pin).Send(player);
            });

            Try("send the decorizer", player, () => new PacketWorldDecorizer()
            {
                Contents = SRSingleton<SceneContext>.Instance.GameModel.decorizer.contents.ToDictionary(c => c.Key, v => v.Value),
                Settings = SRSingleton<SceneContext>.Instance.GameModel.decorizer.settings.ToDictionary(s => s.Key, v => (ushort)v.Value.selected)
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the number of gadgets", player, () => new PacketGadgetsFabricated()
            {
                Count = SRSingleton<SceneContext>.Instance.AchievementsDirector.GetGameIntStat(AchievementsDirector.GameIntStat.FABRICATED_GADGETS)
            }.Send(player));

            Try("send the firestorm", player, () => new PacketFireStormMode() { Mode = (byte)SRSingleton<SceneContext>.Instance.GameModel.world.currFirestormMode }.Send(player));

            Try("send Viktor's storages", player, () =>
            {
                foreach (var storage in SRSingleton<SceneContext>.Instance.GameModel.Glitch.storage.StaticInstances)
                {
                    PacketWorldViktorStorage.Describe(storage.Key).Send(player);
                }
            });

            Try("send the land plots", player, () => new PacketLandplots()
            {
                LandPlots = Globals.LandPlots.Values.Where(l => l.Plot.model != null).Select(l => new PacketLandplots.LandPlotData() { ID = l.Location.id, Model = l.Plot.model }).ToList()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the gordos", player, () => new PacketGordos()
            {
                Gordos = Globals.Gordos.Values.Where(g => g.Gordo.gordoModel != null).Select(g => new PacketGordos.GordoData() { ID = g.Gordo.id, Model = g.Gordo.gordoModel }).ToList()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the access doors", player, () => new PacketAccessDoors()
            {
                Doors = Globals.AccessDoors.Values.Select(d => new PacketAccessDoors.AccessDoorData() { ID = d.Door.id, Model = d.Door.model }).ToList()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the puzzle slots", player, () => new PacketPuzzleSlots()
            {
                PuzzleSlots = Globals.PuzzleSlots.Values.Select(p => new PacketPuzzleSlots.PuzzleSlotData() { ID = p.Slot.id, Model = p.Slot.model }).ToList()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the switches", player, () => new PacketWorldSwitches()
            {
                Switches = Globals.Switches.Values.Select(s => new PacketWorldSwitches.WorldSwitchData() { ID = s.Switch.id, Model = s.Switch.model }).ToList()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the treasure pods", player, () => new PacketTreasurePods()
            {
                TreasurePods = Globals.TreasurePods.Values.Select(p => new PacketTreasurePods.TreasurePodData() { ID = p.Pod.id, Model = p.Pod.model }).ToList()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the oases", player, () => new PacketOasis()
            {
                Oasis = SRSingleton<SceneContext>.Instance.GameModel.AllOases().Values.Select(o => new PacketOasis.OasisData() { ID = o.gameObj.GetComponent<Oasis>().id, Model = o }).ToList()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the exchange offers", player, () => new PacketExchangeOffers()
            {
                pendingOfferRancherIds = SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.pendingOfferRancherIds,
                Offers = SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.currOffers.Select(o => new PacketExchangeOffers.OfferData() { Type = (byte)o.Key, Offer = o.Value }).ToList()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            Try("send the gadgets", player, () => new PacketGadgets()
            {
                Gadgets = Globals.GadgetSites.Values.Where(g => g.Site.model.attached != null).Select(g => new PacketGadgets.GadgetSiteData()
                {
                    ID = g.Site.id,
                    gadgetId = g.Site.model.attached.ident,
                    waitForChargeupTime = g.Site.model.attached.waitForChargeupTime,
                    yRotation = g.Site.model.attached.transform.localEulerAngles.y,
                    Model = g.Site.model.attached
                }).ToList()
            }.Send(player, NetDeliveryMethod.ReliableOrdered));

            foreach (var netRegion in Globals.Regions.Values.Where(r => r.Owner != 0))
            {
                new PacketRegionOwner() { ID = netRegion.ID, Owner = netRegion.Owner }.Send(player);
            }

            Try("show the character", player, player.Spawn);
            if (!Try("restore the position and vacpack", player, player.Load))
            {
                // Playing on with an empty vacpack would overwrite the stored one at the world's next save.
                player.Connection.Disconnect("The host couldn't restore your position and vacpack. They are still stored: the host's log says what went wrong.");
                return;
            }
            player.HasLoaded = true; // from here on the guest is saved
            AchievementCounts.OnPlayerCame();

            packet.ID = player.ID;
            packet.SendToAll();
            Globals.LocalPlayer.AnnouncePosition();

            Ai.AiStatus.ForJoining().Send(player);
            Ai.AiHost.Instance.OnLoaded(player);
        }

        /// <summary>Does one step of letting a guest in, and tells whether it worked. If not, the guest still gets the rest of the world.</summary>
        private static bool Try(string step, NetworkPlayer player, Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception ex)
            {
                SRMP.Log($"Could not {step} for {player}: {ex}", "SERVER");
                return false;
            }
        }
        #endregion
    }
}
