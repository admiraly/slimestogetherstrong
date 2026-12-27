using DG.Tweening;
using HarmonyLib;
using Lidgren.Network;
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Regions;
using Newtonsoft.Json;
using SRMultiplayer.Features;
using SRMultiplayer.Packets;
using SRMultiplayer.Patches;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public static class NetworkHandlerClient
    {
        /// <summary>What this guest has earned and paid without having heard the host's total for it yet.</summary>
        internal static int UnconfirmedCurrency;

        public static void HandlePacket(PacketType type, NetIncomingMessage im)
        {
#if DEBUG
            Debugging.ActorProbe.Received(type, im);
#endif
            switch (type)
            {
                //Player amimations
                case PacketType.PlayerAnimation: OnPlayerAnimation(new PacketPlayerAnimation(im)); break;

                //Players
                case PacketType.PlayerJoined: OnPlayerJoined(new PacketPlayerJoined(im)); break;
                case PacketType.PlayerLeft: OnPlayerLeft(new PacketPlayerLeft(im)); break;
                case PacketType.PlayerLoaded: OnPlayerLoaded(new PacketPlayerLoaded(im)); break;
                case PacketType.PlayerPosition: OnPlayerPosition(new PacketPlayerPosition(im)); break;
                case PacketType.PlayerFX: OnPlayerFX(new PacketPlayerFX(im)); break;
                case PacketType.PlayerCurrency: OnPlayerCurrency(new PacketPlayerCurrency(im)); break;
                case PacketType.PlayerCurrencyDisplay: OnPlayerCurrencyDisplay(new PacketPlayerCurrencyDisplay(im)); break;
                case PacketType.PlayerUpgrade: OnPlayerUpgrade(new PacketPlayerUpgrade(im)); break;
                case PacketType.PlayerUpgradeUnlock: OnPlayerUpgradeUnlock(new PacketPlayerUpgradeUnlock(im)); break;
                case PacketType.PlayerChat: OnPlayerChat(new PacketPlayerChat(im)); break;
                case PacketType.PlayerVacpack: OnPlayerVacpack(new PacketPlayerVacpack(im)); break;
                case PacketType.PlayerTeleport: OnPlayerTeleport(new PacketPlayerTeleport(im)); break;
                case PacketType.Ping: Pings.Instance.Show(new PacketPing(im)); break;
                case PacketType.TeleportAsk: Teleport.Instance.Answer(new PacketTeleportAsk(im).Visitor).Send(); break;
                case PacketType.TeleportAnswer: Teleport.Instance.OnAnswer(new PacketTeleportAnswer(im)); break;

                // Region
                case PacketType.RegionOwner: OnRegionOwner(new PacketRegionOwner(im)); break;
                case PacketType.SpawnResources: OnSpawnResources(new PacketSpawnResources(im)); break;
                case PacketType.SpawnResourceWater: OnSpawnResourceWater(new PacketSpawnResourceWater(im)); break;

                //Actors
                case PacketType.Actors: OnActors(new PacketActors(im)); break;
                case PacketType.ActorSpawn: OnActorSpawn(new PacketActorSpawn(im)); break;
                case PacketType.ActorDestroy: OnActorDestroy(new PacketActorDestroy(im)); break;
                case PacketType.ActorOwner: OnActorOwner(new PacketActorOwner(im)); break;
                case PacketType.ActorPosition: OnActorPositions(new PacketActorPositions(im)); break;
                case PacketType.ActorResourceAttach: OnActorResourceAttach(new PacketActorResourceAttach(im)); break;
                case PacketType.ActorResourceState: OnActorResourceState(new PacketActorResourceState(im)); break;
                case PacketType.ActorReproduceTime: OnActorReproduceTime(new PacketActorReproduceTime(im)); break;
                case PacketType.ActorEmotions: OnActorEmotions(new PacketActorEmotions(im)); break;
                case PacketType.ActorFeral: OnActorFeral(new PacketActorFeral(im)); break;
                case PacketType.ActorGlitch: OnActorGlitch(new PacketActorGlitch(im)); break;
                case PacketType.ActorFX: OnActorFX(new PacketActorFX(im)); break;
                //LandPlots
                case PacketType.LandPlots: OnLandPlots(new PacketLandplots(im)); break;
                case PacketType.LandPlotSiloInsert: OnLandPlotSiloInsert(new PacketLandPlotSiloInsert(im)); break;
                case PacketType.LandPlotSiloRemove: OnLandPlotSiloRemove(new PacketLandPlotSiloRemove(im)); break;
                case PacketType.LandPlotAsh: OnLandPlotAsh(new PacketLandPlotAsh(im)); break;
                case PacketType.LandPlotSiloSlot: OnLandPlotSiloSlot(new PacketLandPlotSiloSlot(im)); break;
                case PacketType.LandPlotFeederSpeed: OnLandPlotFeederSpeed(new PacketLandPlotFeederSpeed(im)); break;
                case PacketType.LandPlotCollect: OnLandPlotCollect(new PacketLandPlotCollect(im)); break;
                case PacketType.LandPlotFeed: OnLandPlotFeed(new PacketLandPlotFeed(im)); break;
                case PacketType.LandPlotReplace: OnLandPlotReplace(new PacketLandPlotReplace(im)); break;
                case PacketType.LandPlotUpgrade: OnLandPlotUpgrade(new PacketLandPlotUpgrade(im)); break;
                case PacketType.LandPlotPlantGarden: OnLandPlotPlantGarden(new PacketLandPlotPlantGarden(im)); break;
                case PacketType.LandPlotStartCollection: OnLandPlotStartCollection(new PacketLandPlotStartCollection(im)); break;
                case PacketType.LandPlotSiloAmmoAdd: OnLandPlotSiloAmmoAdd(new PacketLandPlotSiloAmmoAdd(im)); break;
                case PacketType.LandPlotSiloAmmoRemove: OnLandPlotSiloAmmoRemove(new PacketLandPlotSiloAmmoRemove(im)); break;
                case PacketType.LandPlotSiloAmmoClear: OnLandPlotSiloAmmoClear(new PacketLandPlotSiloAmmoClear(im)); break;
                case PacketType.LandPlotSiloContent: OnLandPlotSiloContent(new PacketLandPlotSiloContent(im)); break;
                case PacketType.LandPlotSiloTake: OnLandPlotSiloTake(new PacketLandPlotSiloTake(im)); break;
                //World
                case PacketType.WorldData: OnWorldData(new PacketWorldData(im)); break;
                case PacketType.WorldTime: OnWorldTime(new PacketWorldTime(im)); break;
                case PacketType.WorldFastForward: OnWorldFastForward(new PacketWorldFastForward(im)); break;
                case PacketType.WorldProgress: OnWorldProgress(new PacketWorldProgress(im)); break;
                case PacketType.WorldKey: OnWorldKey(new PacketWorldKey(im)); break;
                case PacketType.WorldMapUnlock: OnWorldMapUnlock(new PacketWorldMapUnlock(im)); break;
                case PacketType.WorldSwitchActivate: OnWorldSwitchActivate(new PacketWorldSwitchActivate(im)); break;
                case PacketType.WorldSelectPalette: OnWorldSelectPalette(new PacketWorldSelectPalette(im)); break;
                case PacketType.WorldSlimeLook: OnWorldSlimeLook(new PacketWorldSlimeLook(im)); break;
                case PacketType.WorldSwitches: OnWorldSwitches(new PacketWorldSwitches(im)); break;
                case PacketType.WorldDecorizer: OnWorldDecorizer(new PacketWorldDecorizer(im)); break;
                case PacketType.WorldDecorizerSetting: OnWorldDecorizerSetting(new PacketWorldDecorizerSetting(im)); break;
                case PacketType.WorldMarketPrices: OnWorldMarketPrices(new PacketWorldMarketPrices(im)); break;
                case PacketType.WorldMarketSold: OnWorldMarketSold(new PacketWorldMarketSold(im)); break;
                case PacketType.WorldEndTime: OnWorldEndTime(new PacketWorldEndTime(im)); break;
                case PacketType.WorldHolidays: OnWorldHolidays(new PacketWorldHolidays(im)); break;
                case PacketType.WorldInstrument: OnWorldInstrument(new PacketWorldInstrument(im)); break;
                case PacketType.RanchAlert: OnRanchAlert(new PacketRanchAlert(im)); break;
                case PacketType.MapPin: OnMapPin(new PacketMapPin(im)); break;
                case PacketType.WorldViktorStorage: OnWorldViktorStorage(new PacketWorldViktorStorage(im)); break;
                case PacketType.EchoNoteGordo: OnEchoNoteGordo(new PacketEchoNoteGordo(im)); break;
                //Slimulation
                case PacketType.Slimulation: Slimulation.Show(new PacketSlimulation(im)); break;
                case PacketType.SlimulationCell: Slimulation.Show(new PacketSlimulationCell(im)); break;
                case PacketType.SlimulationDisguise:
                    var disguise = new PacketSlimulationDisguise(im);
                    Slimulation.EndDisguise(Slimulation.FindDisguise(disguise.ID), disguise.Sprayed);
                    break;
                case PacketType.SlimulationStation: Slimulation.Empty(Slimulation.FindStation(new PacketSlimulationStation(im).ID)); break;
                case PacketType.WorldCredits: OnWorldCredits(new PacketWorldCredits(im)); break;
                case PacketType.WorldMailSend: OnWorldMailSend(new PacketWorldMailSend(im)); break;
                case PacketType.WorldMailRead: OnWorldMailRead(new PacketWorldMailRead(im)); break;
                //FX
                case PacketType.GlobalFX: OnGlobalFX(new PacketGlobalFX(im)); break;
                case PacketType.IncinerateFX: OnIncinerateFX(new PacketIncinerateFX(im)); break;
                case PacketType.PlayAudio: OnPlayAudio(new PacketPlayAudio(im)); break;
                //AccessDoors
                case PacketType.AccessDoors: OnAccessDoors(new PacketAccessDoors(im)); break;
                case PacketType.AccessDoorOpen: OnAccessDoorOpen(new PacketAccessDoorOpen(im)); break;
                //Gordos
                case PacketType.Gordos: OnGordos(new PacketGordos(im)); break;
                case PacketType.GordoEat: OnGordoEat(new PacketGordoEat(im)); break;
                //PuzzleSlots
                case PacketType.PuzzleSlots: OnPuzzleSlots(new PacketPuzzleSlots(im)); break;
                case PacketType.PuzzleSlotFilled: OnPuzzleSlotFilled(new PacketPuzzleSlotFilled(im)); break;
                case PacketType.PuzzleGateActivate: OnPuzzleGateActivate(new PacketPuzzleGateActivate(im)); break;
                //Pedia
                case PacketType.PediaShowPopup: OnPediaShowPopup(new PacketPediaShowPopup(im)); break;
                case PacketType.PediaUnlock: OnPediaUnlock(new PacketPediaUnlock(im)); break;
                //gadgets
                case PacketType.Gadgets: OnGadgets(new PacketGadgets(im)); break;
                case PacketType.GadgetRemove: OnGadgetRemove(new PacketGadgetRemove(im)); break;
                case PacketType.GadgetRotation: OnGadgetRotation(new PacketGadgetRotation(im)); break;
                case PacketType.GadgetRefinerySpend: OnGadgetRefinerySpend(new PacketGadgetRefinerySpend(im)); break;
                case PacketType.GadgetRefineryAdd: OnGadgetRefineryAdd(new PacketGadgetRefineryAdd(im)); break;
                case PacketType.GadgetFabricate: OnGadgetFabricate(new PacketGadgetFabricate(im)); break;
                case PacketType.GadgetAdd: OnGadgetAdd(new PacketGadgetAdd(im)); break;
                case PacketType.GadgetAddBlueprint: OnGadgetAddBlueprint(new PacketGadgetAddBlueprint(im)); break;
                case PacketType.GadgetSpend: OnGadgetSpend(new PacketGadgetSpend(im)); break;
                case PacketType.GadgetSpawn: OnGadgetSpawn(new PacketGadgetSpawn(im)); break;
                case PacketType.GadgetsFabricated: OnGadgetsFabricated(new PacketGadgetsFabricated(im)); break;
                case PacketType.GadgetExtractorUpdate: OnGadgetExtractorUpdate(new PacketGadgetExtractorUpdate(im)); break;
                case PacketType.GadgetTurrets: OnGadgetTurrets(new PacketGadgetTurrets(im)); break;
                case PacketType.GadgetSnareAttach: OnGadgetSnareAttach(new PacketGadgetSnareAttach(im)); break;
                case PacketType.GadgetSnareGordo: OnGadgetSnareGordo(new PacketGadgetSnareGordo(im)); break;
                case PacketType.GadgetEchoNetTime: OnGadgetEchoNetTime(new PacketGadgetEchoNetTime(im)); break;
                //Fashion
                case PacketType.FashionAttach: OnFashionAttach(new PacketFashionAttach(im)); break;
                case PacketType.FashionDetachAll: OnFashionDetachAll(new PacketFashionDetachAll(im)); break;
                //Drone
                case PacketType.DroneAmmoAdd: OnDroneAmmoAdd(new PacketDroneAmmoAdd(im)); break;
                case PacketType.DroneAmmoClear: OnDroneAmmoClear(new PacketDroneAmmoClear(im)); break;
                case PacketType.DroneAmmoRemove: OnDroneAmmoRemove(new PacketDroneAmmoRemove(im)); break;
                case PacketType.DroneAnimation: OnDroneAnimation(new PacketDroneAnimation(im)); break;
                case PacketType.DronePrograms: OnDronePrograms(new PacketDronePrograms(im)); break;
                case PacketType.DroneLiquid: OnDroneLiquid(new PacketDroneLiquid(im)); break;
                case PacketType.DroneStationEnabled: OnDroneStationEnabled(new PacketDroneStationEnabled(im)); break;
                case PacketType.DronePosition: OnDronePosition(new PacketDronePosition(im)); break;
                case PacketType.DroneActive: OnDroneActive(new PacketDroneActive(im)); break;
                //TreasurePod
                case PacketType.TreasurePods: OnTreasurePods(new PacketTreasurePods(im)); break;
                case PacketType.TreasurePodOpen: OnTreasurePodOpen(new PacketTreasurePodOpen(im)); break;
                case PacketType.TreasurePodPrize: OnTreasurePodPrize(new PacketTreasurePodPrize(im)); break;
                //Exchanges
                case PacketType.ExchangeOffers: OnExchangeOffers(new PacketExchangeOffers(im)); break;
                case PacketType.ExchangeOffer: OnExchangeOffer(new PacketExchangeOffer(im)); break;
                case PacketType.ExchangeClear: OnExchangeClear(new PacketExchangeClear(im)); break;
                case PacketType.ExchangePrepareDaily: OnExchangePrepareDaily(new PacketExchangePrepareDaily(im)); break;
                case PacketType.ExchangeProgress: OnExchangeProgress(new PacketExchangeProgress(im)); break;
                //Oasis
                case PacketType.Oasis: OnOasis(new PacketOasis(im)); break;
                case PacketType.OasisLive: OnOasisLive(new PacketOasisLive(im)); break;
                //FireColumns
                case PacketType.FireColumnActivate: OnFireColumnActivate(new PacketFireColumnActivate(im)); break;
                case PacketType.FireStormMode: OnFireStormMode(new PacketFireStormMode(im)); break;
                //Spawners
                case PacketType.SpawnerTrigger: OnSpawnerTrigger(new PacketSpawnerTrigger(im)); break;
                //Others
                case PacketType.GingerAction: OnGingerAction(new PacketGingerAction(im)); break;
                case PacketType.KookadobaAction: OnKookadobaAction(new PacketKookadobaAction(im)); break;
                case PacketType.GingerAttach: OnGingerAttach(new PacketGingerAttach(im)); break;
                case PacketType.KookadobaAttach: OnKookadobaAttach(new PacketKookadobaAttach(im)); break;
                // Race
                case PacketType.RaceActivate: OnRaceActivate(new PacketRaceActivate(im)); break;
                case PacketType.RaceEnd: OnRaceEnd(new PacketRaceEnd(im)); break;
                case PacketType.RaceTime: OnRaceTime(new PacketRaceTime(im)); break;
                case PacketType.RaceTrigger: OnRaceTrigger(new PacketRaceTrigger(im)); break;
                default:
                    SRMP.Log($"Got unhandled packet: {type} " + Enum.GetName(typeof(PacketType), type));
                    break;
            }
        }

        /// <summary>
        /// Applies each entry of the host's world on its own: one that can't be applied must not cost the guest the others.
        /// </summary>
        private static void ApplyEach<T>(IEnumerable<T> entries, Func<T, string> name, Action<T> apply)
        {
            foreach (var entry in entries)
            {
                Apply(name(entry), () => apply(entry));
            }
        }

        private static void Apply(string what, Action apply)
        {
            try
            {
                apply();
            }
            catch (Exception ex)
            {
                SRMP.Log($"Could not apply the host's {what}: {ex}", "CLIENT");
            }
        }

        #region Race
        private static void OnRaceTrigger(PacketRaceTrigger packet)
        {
            if (Globals.RaceTriggers.TryGetValue(packet.ID, out NetworkRaceTrigger trigger))
            {
                trigger.Activate();
            }
        }

        private static void OnRaceTime(PacketRaceTime packet)
        {
            var generator = QuicksilverEnergyGenerator.allGenerators.FirstOrDefault(g => g.id == packet.ID);
            if (generator)
            {
                generator.ExtendActiveDuration(packet.Time);
            }
        }

        private static void OnRaceEnd(PacketRaceEnd packet)
        {
            var generator = QuicksilverEnergyGenerator.allGenerators.FirstOrDefault(g => g.id == packet.ID);
            if (generator)
            {
                generator.SetState(QuicksilverEnergyGenerator.State.COOLDOWN, Globals.LocalPlayer.CurrentGenerator != null && Globals.LocalPlayer.CurrentGenerator.id == generator.id);
            }
        }

        private static void OnRaceActivate(PacketRaceActivate packet)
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
        }
        #endregion

        #region Others
        private static void OnKookadobaAction(PacketKookadobaAction packet)
        {
            if (Globals.Kookadobas.TryGetValue(packet.ID, out NetworkKookadobaPatchNode node))
            {
                if (packet.Grow)
                {
                    node.Node.bed.SetActive(true);
                    node.Node.spawnJoint.gameObject.SetActive(true);
                    SRMP.Log($"Kookadoba Grow {packet.ID}", "CLIENT");
                }
                else if (packet.Harvest)
                {
                    node.Node.Harvested();
                    SRMP.Log($"Kokadoba Harvested {packet.ID}", "CLIENT");
                }
            }
        }

        private static void OnGingerAction(PacketGingerAction packet)
        {
            var node = GingerPatchNode.allGingerPatches.FirstOrDefault(g => g.id == packet.ID);
            if (node != null)
            {
                if (packet.Grow)
                {
                    node.bed.SetActive(true);
                    node.spawnJoint.gameObject.SetActive(true);
                    SRMP.Log($"Ginger Grow {packet.ID}", "CLIENT");
                }
                else if (packet.Harvest)
                {
                    node.Harvested();
                    SRMP.Log($"Ginger Harvested {packet.ID}", "CLIENT");
                }
                else
                {
                    node.HidePatchAndReset();
                    SRMP.Log($"Ginger HidePatchAndReset {packet.ID}", "CLIENT");
                }
            }
        }

        private static void OnGingerAttach(PacketGingerAttach packet)
        {
            var node = GingerPatchNode.allGingerPatches.FirstOrDefault(g => g.id == packet.ID);
            if (node != null && Globals.Actors.TryGetValue(packet.ActorID, out NetworkActor actor))
            {
                actor.GetComponent<ResourceCycle>().Attach(node.spawnJoint, null, new ResourceCycle.DetachmentEvent(node.Harvested));
                SRMP.Log($"Ginger {packet.ActorID} attached to {packet.ID}", "CLIENT");
            }
        }

        private static void OnKookadobaAttach(PacketKookadobaAttach packet)
        {
            if (Globals.Kookadobas.TryGetValue(packet.ID, out NetworkKookadobaPatchNode node) && Globals.Actors.TryGetValue(packet.ActorID, out NetworkActor actor))
            {
                actor.GetComponent<ResourceCycle>().Attach(node.Node.spawnJoint, null, new ResourceCycle.DetachmentEvent(node.Node.Harvested));
                SRMP.Log($"Kookadoba {packet.ActorID} attached to {packet.ID}", "CLIENT");
            }
        }
        #endregion

        #region FireColumns
        private static void OnFireStormMode(PacketFireStormMode packet)
        {
            SRSingleton<SceneContext>.Instance.GameModel.world.currFirestormMode = (FirestormActivator.Mode)packet.Mode;
        }

        private static void OnFireColumnActivate(PacketFireColumnActivate packet)
        {
            if (Globals.FireColumns.TryGetValue(packet.ID, out NetworkFireColumn netColumn))
            {
                netColumn.Burn(packet.EndTime);
            }
        }
        #endregion

        #region Spawners
        private static void OnSpawnerTrigger(PacketSpawnerTrigger packet)
        {
            if (Globals.SpawnerTriggers.TryGetValue(packet.ID, out NetworkSpawnerTrigger netTrigger))
            {
                Globals.Announce(() => netTrigger.Spawn(packet.Count));
            }
        }
        #endregion

        #region Oasis
        private static void OnOasisLive(PacketOasisLive packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllOases().TryGetValue(packet.ID, out OasisModel model))
            {
                if (model.gameObj != null)
                {
                    var oasis = model.gameObj.GetComponent<Oasis>();
                    oasis.SetLive(!model.gameObj.activeInHierarchy);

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
                }
            }
        }

        private static void OnOasis(PacketOasis packet)
        {
            ApplyEach(packet.Oasis, o => "oasis " + o.ID, oasisData =>
            {
                if (SRSingleton<SceneContext>.Instance.GameModel.AllOases().TryGetValue(oasisData.ID, out OasisModel model))
                {
                    model.isLive = oasisData.Model.isLive;

                    model.Init();
                    model.NotifyParticipants();
                }
            });
        }
        #endregion

        #region Exchanges
        private static void OnExchangeProgress(PacketExchangeProgress packet)
        {
            var type = (ExchangeDirector.OfferType)packet.Type;
            if (SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.currOffers.TryGetValue(type, out var offer))
            {
                foreach (var request in offer.requests.Where(r => r.id == (Identifiable.Id)packet.Ident))
                {
                    request.progress = Math.Max(request.progress, packet.Progress); // items just handed in here are still on their way to the host
                }
                SRSingleton<SceneContext>.Instance.ExchangeDirector.OfferDidChange();
            }
            if (packet.Completed)
            {
                foreach (var netAcceptor in Globals.ExchangeAcceptors.Values)
                {
                    netAcceptor.ShowReward(type);
                }
            }
        }

        private static void OnExchangePrepareDaily(PacketExchangePrepareDaily packet)
        {
            SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.pendingOfferRancherIds = packet.pendingOfferRancherIds;
            SRSingleton<SceneContext>.Instance.ExchangeDirector.OfferDidChange();

            SRMP.Log($"ExchangePrepareDaily", "CLIENT");
        }

        private static void OnExchangeClear(PacketExchangeClear packet)
        {
            SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.currOffers.Remove((ExchangeDirector.OfferType)packet.Type);
            SRSingleton<SceneContext>.Instance.ExchangeDirector.OfferDidChange();

            SRMP.Log($"ExchangeClear", "CLIENT");
        }

        private static void OnExchangeOffer(PacketExchangeOffer packet)
        {
            if ((ExchangeDirector.OfferType)packet.Type == ExchangeDirector.OfferType.GENERAL)
            {
                SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.pendingOfferRancherIds.Clear();
            }

            SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.currOffers[(ExchangeDirector.OfferType)packet.Type] = packet.Offer;
            SRSingleton<SceneContext>.Instance.ExchangeDirector.OfferDidChange();

            SRMP.Log($"ExchangeOffer for {(ExchangeDirector.OfferType)packet.Type}", "CLIENT");
        }

        private static void OnExchangeOffers(PacketExchangeOffers packet)
        {
            SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.pendingOfferRancherIds = packet.pendingOfferRancherIds;
            SRSingleton<SceneContext>.Instance.ExchangeDirector.OfferDidChange();
            ApplyEach(packet.Offers, o => "exchange offer " + o.Type, offerData =>
            {
                SRSingleton<SceneContext>.Instance.ExchangeDirector.worldModel.currOffers[(ExchangeDirector.OfferType)offerData.Type] = offerData.Offer;
                SRSingleton<SceneContext>.Instance.ExchangeDirector.OfferDidChange();
            });
        }
        #endregion

        #region TreasurePods
        private static void OnTreasurePodOpen(PacketTreasurePodOpen packet)
        {
            if (Globals.TreasurePods.TryGetValue(packet.ID, out NetworkTreasurePod netTreasurePod))
            {
                netTreasurePod.Activate();
                SRMP.Log($"TreasurePot {packet.ID} activated", "CLIENT");
            }
        }

        private static void OnTreasurePodPrize(PacketTreasurePodPrize packet)
        {
            if (Globals.TreasurePods.TryGetValue(packet.ID, out NetworkTreasurePod netTreasurePod) && Globals.Actors.TryGetValue(packet.Actor, out NetworkActor item))
            {
                netTreasurePod.Throw(item);
            }
        }

        private static void OnTreasurePods(PacketTreasurePods packet)
        {
            ApplyEach(packet.TreasurePods, p => "treasure pod " + p.ID, pod =>
            {
                if (SRSingleton<SceneContext>.Instance.GameModel.AllPods().TryGetValue(pod.ID, out TreasurePodModel model))
                {
                    model.state = pod.Model.state;

                    model.Init();
                    model.NotifyParticipants();
                }
            });
        }
        #endregion

        #region Drones
        private static void OnDroneActive(PacketDroneActive packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().drone.onActiveCue.enabled = packet.Enabled;
                }
            }
        }

        private static void OnDronePosition(PacketDronePosition packet)
        {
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
        }

        private static void OnDroneStationEnabled(PacketDroneStationEnabled packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().station.animator.SetEnabled(packet.Enabled);
                }
            }
        }

        private static void OnDroneLiquid(PacketDroneLiquid packet)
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
        }

        private static void OnDronePrograms(PacketDronePrograms packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    var drone = model.attached.transform.GetComponent<DroneGadget>();
                    drone.SetPrograms(drone.ProgramsFromData(packet.Programs));
                }
            }
        }

        private static void OnDroneAnimation(PacketDroneAnimation packet)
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
        }

        private static void OnDroneAmmoRemove(PacketDroneAmmoRemove packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().drone.ammo.Decrement(0, packet.Count);
                }
            }
        }

        private static void OnDroneAmmoClear(PacketDroneAmmoClear packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().drone.ammo.Clear();
                }
            }
        }

        private static void OnDroneAmmoAdd(PacketDroneAmmoAdd packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<DroneGadget>().drone.ammo.MaybeAddToSpecificSlot((Identifiable.Id)packet.Ident, null, 0, 1);
                }
            }
        }
        #endregion

        #region Fashions
        private static void OnFashionDetachAll(PacketFashionDetachAll packet)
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
        }

        private static void OnFashionAttach(PacketFashionAttach packet)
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
        }
        #endregion

        #region Gadgets
        private static void OnGadgetEchoNetTime(PacketGadgetEchoNetTime packet)
        {
            if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite))
            {
                var echoNet = netSite.Site.GetComponentInChildren<EchoNet>(true);
                if (echoNet != null)
                {
                    echoNet.ResetSpawnTime(echoNet.model);
                }
            }
        }
        private static void OnGadgetSnareGordo(PacketGadgetSnareGordo packet)
        {
            if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite))
            {
                var snare = netSite.Site.GetComponentInChildren<GordoSnare>(true);
                if (snare != null)
                {
                    if (!snare.IsBaited() || snare.HasSnaredGordo())
                    {
                        return;
                    }
                    snare.SnareGordo((Identifiable.Id)packet.Ident);
                }
            }
        }

        private static void OnGadgetSnareAttach(PacketGadgetSnareAttach packet)
        {
            if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite))
            {
                var snare = netSite.Site.GetComponentInChildren<GordoSnare>(true);
                if (snare != null)
                {
                    snare.AttachBait((Identifiable.Id)packet.Ident);
                }
            }
        }

        private static void OnGadgetTurrets(PacketGadgetTurrets packet)
        {
            if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite))
            {
                netSite.AddSamples(packet.SendTime, packet.Owner, packet.Turrets);
            }
        }

        private static void OnGadgetExtractorUpdate(PacketGadgetExtractorUpdate packet)
        {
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
        }

        private static void OnGadgetSpawn(PacketGadgetSpawn packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                GameObject prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetGadgetDefinition((Gadget.Id)packet.Ident).prefab;
                Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite);
                NetworkRegion.WhileAwake(netSite?.Region, () =>
                {
                    var gadgetObj = SRSingleton<SceneContext>.Instance.GameModel.InstantiateGadget(prefab, model);
                    gadgetObj.transform.eulerAngles = new Vector3(0, packet.Rotation, 0);
                });

                GameObject.FindObjectOfType<PlaceGadgetUI>()?.RebuildUI();
            }
        }

        private static void OnGadgetSpend(PacketGadgetSpend packet)
        {
            SRSingleton<SceneContext>.Instance.GadgetDirector.SpendGadget((Gadget.Id)packet.ID);
            GameObject.FindObjectOfType<PlaceGadgetUI>()?.RebuildUI();
        }

        private static void OnGadgetAddBlueprint(PacketGadgetAddBlueprint packet)
        {
            SRSingleton<SceneContext>.Instance.GadgetDirector.AddBlueprint((Gadget.Id)packet.ID);
            GameObject.FindObjectOfType<GadgetBlueprintUI>()?.RebuildUI();
        }

        private static void OnGadgetAdd(PacketGadgetAdd packet)
        {
            SRSingleton<SceneContext>.Instance.GadgetDirector.AddGadget((Gadget.Id)packet.ID);
            GameObject.FindObjectOfType<PlaceGadgetUI>()?.RebuildUI();
        }

        private static void OnGadgetRefinerySpend(PacketGadgetRefinerySpend packet)
        {
            foreach (var data in packet.Amounts)
            {
                SRSingleton<SceneContext>.Instance.GameModel.GetGadgetsModel().craftMatCounts[(Identifiable.Id)data.Key] -= data.Value;
                if (SRSingleton<SceneContext>.Instance.GameModel.GetGadgetsModel().craftMatCounts[(Identifiable.Id)data.Key] < 0)
                {
                    SRSingleton<SceneContext>.Instance.GameModel.GetGadgetsModel().craftMatCounts[(Identifiable.Id)data.Key] = 0;
                }
            }
            GameObject.FindObjectOfType<RefineryUI>()?.Rebuild();
        }

        private static void OnGadgetRefineryAdd(PacketGadgetRefineryAdd packet)
        {
            SRSingleton<SceneContext>.Instance.GadgetDirector.AddToRefinery((Identifiable.Id)packet.ID, packet.Count, true);
            GameObject.FindObjectOfType<RefineryUI>()?.Rebuild();
        }

        private static void OnGadgetFabricate(PacketGadgetFabricate packet)
        {
            var ui = GameObject.FindObjectOfType<FabricateGadgetUI>();
            if (ui == null)
            {
                return;
            }
            if (packet.Made)
            {
                ui.ClearStatus();
                ui.PlayPurchaseCue();
                ui.purchaseUI.PlayPurchaseFX();
                ui.purchaseUI.Rebuild(false);
            }
            else // another player was faster
            {
                var definition = SRSingleton<GameContext>.Instance.LookupDirector.GetGadgetDefinition((Gadget.Id)packet.ID);
                ui.PlayErrorCue();
                ui.Error(SRSingleton<SceneContext>.Instance.GadgetDirector.CanAddGadget(definition) ? FabricateGadgetUI.ERR_INSUF_CRAFT_RESOURCES : FabricateGadgetUI.ERR_CANNOT_ADD_GADGET);
            }
        }

        private static void OnGadgetsFabricated(PacketGadgetsFabricated packet)
        {
            var director = SRSingleton<SceneContext>.Instance.AchievementsDirector;
            director.AddToStat(AchievementsDirector.GameIntStat.FABRICATED_GADGETS, packet.Count - director.GetGameIntStat(AchievementsDirector.GameIntStat.FABRICATED_GADGETS));
        }

        private static void OnGadgetRotation(PacketGadgetRotation packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.attached.transform.GetComponent<Gadget>().SetRotation(packet.Rotation);
                }
            }
        }

        private static void OnGadgetRemove(PacketGadgetRemove packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(packet.ID, out GadgetSiteModel model))
            {
                if (model.HasAttached())
                {
                    model.transform.GetComponent<GadgetSite>().DestroyAttached();
                    GameObject.FindObjectOfType<PlaceGadgetUI>()?.RebuildUI();
                }
            }
        }

        private static void OnGadgets(PacketGadgets packet)
        {
            foreach (var gadgets in packet.Gadgets.GroupBy(g => Globals.GadgetSites.TryGetValue(g.ID, out NetworkGadgetSite netSite) ? netSite.Region : null))
            {
                NetworkRegion.WhileAwake(gadgets.Key, () => ApplyEach(gadgets, g => $"gadget {g.gadgetId} at {g.ID}", ApplyGadget));
            }
        }

        private static void ApplyGadget(PacketGadgets.GadgetSiteData gadgetData)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllGadgetSites().TryGetValue(gadgetData.ID, out GadgetSiteModel model))
            {
                GameObject gameObj = SRSingleton<GameContext>.Instance.AutoSaveDirector.SavedGame.prefabInstantiator.InstantiateGadget(gadgetData.gadgetId, model, SRSingleton<SceneContext>.Instance.GameModel);
                GadgetModel attached = model.attached;
                attached.PushBase(gadgetData.waitForChargeupTime, gadgetData.yRotation);
                if (attached is ExtractorModel)
                {
                    ((ExtractorModel)attached).cyclesRemaining = ((ExtractorModel)gadgetData.Model).cyclesRemaining;
                    ((ExtractorModel)attached).queuedToProduce = ((ExtractorModel)gadgetData.Model).queuedToProduce;
                    ((ExtractorModel)attached).cycleEndTime = ((ExtractorModel)gadgetData.Model).cycleEndTime;
                    ((ExtractorModel)attached).nextProduceTime = ((ExtractorModel)gadgetData.Model).nextProduceTime;
                }
                else if (attached is WarpDepotModel)
                {
                    ((WarpDepotModel)attached).Push(((WarpDepotModel)gadgetData.Model).isPrimary, ((WarpDepotModel)gadgetData.Model).ammo.slots);
                }
                else if (attached is SnareModel)
                {
                    ((SnareModel)attached).Push(((SnareModel)gadgetData.Model).baitTypeId, ((SnareModel)gadgetData.Model).gordoTypeId, ((SnareModel)gadgetData.Model).gordoEatenCount, ((SnareModel)gadgetData.Model).fashions);
                }
                else if (attached is EchoNetModel)
                {
                    ((EchoNetModel)attached).Push(((EchoNetModel)gadgetData.Model).lastSpawnTime);
                }
                else if (attached is DroneModel)
                {
                    ((DroneModel)attached).position = ((DroneModel)gadgetData.Model).position;
                    ((DroneModel)attached).rotation = ((DroneModel)gadgetData.Model).rotation;
                    ((DroneModel)attached).ammo.Push(((DroneModel)gadgetData.Model).ammo.slots);
                    ((DroneModel)attached).fashions = ((DroneModel)gadgetData.Model).fashions;
                    ((DroneModel)attached).noClip = ((DroneModel)gadgetData.Model).noClip;
                    ((DroneModel)attached).batteryDepleteTime = ((DroneModel)gadgetData.Model).batteryDepleteTime;
                    ((DroneModel)attached).programs = ((DroneModel)gadgetData.Model).programs;
                }
                else
                {
                    BasicGadgetModel basicGadgetModel = attached as BasicGadgetModel;
                }
                attached.NotifyParticipants(gameObj);
            }
        }
        #endregion

        #region Pedia
        private static void OnPediaUnlock(PacketPediaUnlock packet)
        {
            SRSingleton<SceneContext>.Instance.PediaDirector.Unlock(packet.IDs.Select(i => (PediaDirector.Id)i).ToArray());
        }

        private static void OnPediaShowPopup(PacketPediaShowPopup packet)
        {
            SRSingleton<SceneContext>.Instance.PediaDirector.MaybeShowPopup((PediaDirector.Id)packet.ID);
        }
        #endregion

        #region PuzzleSlots
        private static void OnPuzzleGateActivate(PacketPuzzleGateActivate packet)
        {
            var puzzleGateActivator = GameObject.FindObjectOfType<PuzzleGateActivator>();
            if (puzzleGateActivator != null && puzzleGateActivator.gameObject.activeInHierarchy)
            {
                puzzleGateActivator.StartCoroutine(puzzleGateActivator.DoDeactivateSequence());
            }
        }

        private static void OnPuzzleSlotFilled(PacketPuzzleSlotFilled packet)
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
        }

        private static void OnPuzzleSlots(PacketPuzzleSlots packet)
        {
            ApplyEach(packet.PuzzleSlots, p => "puzzle slot " + p.ID, puzzleSlotData =>
            {
                if (SRSingleton<SceneContext>.Instance.GameModel.AllSlots().TryGetValue(puzzleSlotData.ID, out PuzzleSlotModel model))
                {
                    model.filled = puzzleSlotData.Model.filled;
                    model.NotifyParticipants();
                }
            });
        }
        #endregion

        #region Gordos
        private static void OnGordoEat(PacketGordoEat packet)
        {
            if (!Globals.Gordos.TryGetValue(packet.ID, out NetworkGordo netGordo))
            {
                if (Globals.GadgetSites.TryGetValue(packet.ID, out NetworkGadgetSite netSite))
                {
                    netGordo = netSite.GetComponentInChildren<NetworkGordo>(true);
                }
            }
            if (netGordo != null)
            {
                netGordo.Feed(packet);
            }
        }

        private static void OnGordos(PacketGordos packet)
        {
            ApplyEach(packet.Gordos, g => "gordo " + g.ID, gordoData =>
            {
                if (SRSingleton<SceneContext>.Instance.GameModel.AllGordos().TryGetValue(gordoData.ID, out GordoModel model))
                {
                    model.fashions = gordoData.Model.fashions;
                    model.gordoEatenCount = gordoData.Model.gordoEatenCount;

                    model.Init();
                    model.NotifyParticipants();
                    if (model.HasPopped()) model.SetGameObjectActive(false); // a party gordo only looks when its area loads
                }
            });
        }

        private static void OnEchoNoteGordo(PacketEchoNoteGordo packet)
        {
            var gordo = EchoNoteGordos.Find(packet.ID);
            if (gordo == null) return;
            if (packet.Burst) EchoNoteGordos.Finish(gordo); else EchoNoteGordos.Start(gordo);
        }
        #endregion

        #region AccessDoors
        private static void OnAccessDoorOpen(PacketAccessDoorOpen packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllDoors().TryGetValue(packet.ID, out AccessDoorModel model))
            {
                GameObject doorObj = model.gameObj;
                if (doorObj != null && doorObj.GetComponent<AccessDoor>() != null)
                {
                    AccessDoor door = doorObj.GetComponent<AccessDoor>();
                    door.CurrState = (AccessDoor.State)packet.State;
                    NetworkHandlerServer.CloseDoorUI(door);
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
                }
            }
        }

        private static void OnAccessDoors(PacketAccessDoors packet)
        {
            ApplyEach(packet.Doors, d => "door " + d.ID, doorData =>
            {
                if (SRSingleton<SceneContext>.Instance.GameModel.AllDoors().TryGetValue(doorData.ID, out AccessDoorModel model))
                {
                    if (model.gameObj != null)
                    {
                        model.state = doorData.Model.state;
                        model.Init();
                        model.NotifyParticipants();
                    }
                }
            });
        }
        #endregion

        #region FX
        private static void OnPlayAudio(PacketPlayAudio packet)
        {
            if (Globals.Audios.TryGetValue(packet.CueName, out SECTR_AudioCue cue))
            {
                var before = cue.Spatialization;
                cue.Spatialization = SECTR_AudioCue.Spatializations.Local3D;
                SECTR_AudioSystem.Play(cue, packet.Position, packet.Loop);
                cue.Spatialization = before;
            }
        }

        private static void OnIncinerateFX(PacketIncinerateFX packet)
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
        }

        private static void OnGlobalFX(PacketGlobalFX packet)
        {
            if (Globals.FXPrefabs.TryGetValue(packet.Name, out GameObject prefabFX))
            {
                SRBehaviour.SpawnAndPlayFX(prefabFX, packet.Position, Quaternion.identity);
            }
        }
        #endregion

        #region World
        private static void OnWorldMailRead(PacketWorldMailRead packet)
        {
            var mail = SRSingleton<SceneContext>.Instance.MailDirector.model.allMail.FirstOrDefault(m => m.Equals(new MailDirector.Mail((MailDirector.Type)packet.Type, packet.Key)));

            if (mail != null)
            {
                SRSingleton<SceneContext>.Instance.MailDirector.MarkRead(mail);
            }
        }

        private static void OnWorldMailSend(PacketWorldMailSend packet)
        {
            SRSingleton<SceneContext>.Instance.MailDirector.SendMail((MailDirector.Type)packet.Type, packet.Key);
        }

        private static void OnWorldCredits(PacketWorldCredits packet)
        {
            SRSingleton<GameContext>.Instance.UITemplates.CreateCreditsPrefab(false);
        }

        private static void OnWorldMarketPrices(PacketWorldMarketPrices packet)
        {
            foreach (var data in packet.Prices)
            {
                SRSingleton<SceneContext>.Instance.EconomyDirector.currValueMap[(Identifiable.Id)data.Key].currValue = data.Value.currValue;
                SRSingleton<SceneContext>.Instance.EconomyDirector.currValueMap[(Identifiable.Id)data.Key].prevValue = data.Value.prevValue;
            }
            foreach (var data in packet.Saturation)
            {
                SRSingleton<SceneContext>.Instance.EconomyDirector.worldModel.marketSaturation[(Identifiable.Id)data.Key] = data.Value;
            }
            SRSingleton<SceneContext>.Instance.EconomyDirector.didUpdateDelegate?.Invoke();
        }

        private static void OnWorldDecorizerSetting(PacketWorldDecorizerSetting packet)
        {
            var storage = SRSingleton<SceneContext>.Instance.GameModel.decorizer.participants.FirstOrDefault(c => ((DecorizerStorage)c).id == packet.ID);
            if (storage != null)
            {
                ((DecorizerStorage)storage).selected = (Identifiable.Id)packet.Selected;
            }
        }

        private static void OnWorldDecorizer(PacketWorldDecorizer packet)
        {
            foreach (var c in packet.Contents)
            {
                for (int i = 0; i < c.Value; i++)
                {
                    SRSingleton<SceneContext>.Instance.GameModel.decorizer.contents.Increment(c.Key);
                }
            }
            foreach (var setting in packet.Settings)
            {
                var storage = SRSingleton<SceneContext>.Instance.GameModel.decorizer.participants.FirstOrDefault(c => ((DecorizerStorage)c).id == setting.Key);
                if (storage != null)
                {
                    ((DecorizerStorage)storage).selected = (Identifiable.Id)setting.Value;
                }
            }
        }

        private static void OnWorldViktorStorage(PacketWorldViktorStorage packet)
        {
            var storage = SRSingleton<SceneContext>.Instance.GameModel.Glitch.storage[packet.ID];
            storage.id = (Identifiable.Id)packet.Ident;
            storage.count = packet.Count;
        }

        private static void OnWorldSwitches(PacketWorldSwitches packet)
        {
            ApplyEach(packet.Switches, w => "switch " + w.ID, switchData =>
            {
                if (SRSingleton<SceneContext>.Instance.GameModel.AllSwitches().TryGetValue(switchData.ID, out MasterSwitchModel model))
                {
                    model.state = switchData.Model.state;
                    model.NotifyParticipants();
                    model.gameObj.GetComponent<WorldStateMasterSwitch>().firstUpdate = true;
                }
            });
        }

        private static void OnWorldSelectPalette(PacketWorldSelectPalette packet)
        {
            SRSingleton<SceneContext>.Instance.GameModel.GetRanchModel().SelectPalette((RanchDirector.PaletteType)packet.Type, (RanchDirector.Palette)packet.Pal);
        }

        private static void OnWorldSlimeLook(PacketWorldSlimeLook packet)
        {
            var director = SRSingleton<SceneContext>.Instance.SlimeAppearanceDirector;
            var slime = director.SlimeDefinitions.GetSlimeByIdentifiableId((Identifiable.Id)packet.Slime);
            var look = slime?.GetAppearanceForSet((SlimeAppearance.AppearanceSaveSet)packet.Look);
            if (look == null) return; // from a mod or DLC this player doesn't have
            director.UnlockAppearance(slime, look);
            if (packet.Chosen) director.UpdateChosenSlimeAppearance(slime, look);
        }

        private static void OnWorldSwitchActivate(PacketWorldSwitchActivate packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllSwitches().TryGetValue(packet.ID, out MasterSwitchModel model))
            {
                var master = model.gameObj.GetComponent<WorldStateMasterSwitch>();
                master.SetStateForAll((SwitchHandler.State)packet.State, !model.gameObj.activeInHierarchy);
                master.blockSwitchActivationUntil = Time.time + 2f;
            }
        }

        private static void OnWorldMapUnlock(PacketWorldMapUnlock packet)
        {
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
        }

        private static void OnWorldKey(PacketWorldKey packet)
        {
            if (packet.Added)
            {
                SRSingleton<SceneContext>.Instance.PlayerState.AddKey();
            }
            else
            {
                SRSingleton<SceneContext>.Instance.PlayerState.SpendKey();
            }
        }

        private static void OnWorldProgress(PacketWorldProgress packet)
        {
            SRSingleton<SceneContext>.Instance.ProgressDirector.SetProgress((ProgressDirector.ProgressType)packet.Type, packet.Amount);
            GameObject.FindObjectOfType<CorporatePartnerUI>()?.RebuildUI();
        }

        private static void OnWorldFastForward(PacketWorldFastForward packet)
        {
            SRSingleton<SceneContext>.Instance.TimeDirector.FastForwardTo(packet.FastForwardTill);
        }

        private static void OnWorldTime(PacketWorldTime packet)
        {
            SRSingleton<SceneContext>.Instance.TimeDirector.worldModel.worldTime = packet.Time;
        }

        private static void OnWorldMarketSold(PacketWorldMarketSold packet)
        {
            SRSingleton<SceneContext>.Instance.AchievementsDirector.AddToStat(AchievementsDirector.GameIdDictStat.PLORT_TYPES_SOLD, (Identifiable.Id)packet.Ident, packet.Count);
        }

        private static void OnWorldEndTime(PacketWorldEndTime packet)
        {
            var state = SRSingleton<SceneContext>.Instance.PlayerState;
            state.SetEndGameTime(state.GetEndGameTime().Value + packet.Added);
        }

        private static void OnRanchAlert(PacketRanchAlert packet)
        {
            RanchAlerts.Show((RanchAlerts.Kind)packet.Kind, packet.Part, (Identifiable.Id)packet.Ident);
        }

        private static void OnMapPin(PacketMapPin packet)
        {
            if (packet.Removed) MapPins.Drop(packet.ID);
            else MapPins.Put(packet.ID, new MapPins.Pin() { X = packet.X, Y = packet.Y, Player = packet.Player });
        }

        private static void OnWorldInstrument(PacketWorldInstrument packet)
        {
            var director = SRSingleton<SceneContext>.Instance.InstrumentDirector;
            if (packet.New) director.UnlockInstrument((InstrumentModel.Instrument)packet.Instrument);
            else director.SelectInstrument((InstrumentModel.Instrument)packet.Instrument);
        }

        /// <summary>The game picks these by this PC's date when the world loads. The host's may have loaded yesterday, or be in another time zone.</summary>
        private static void OnWorldHolidays(PacketWorldHolidays packet)
        {
            var world = SRSingleton<SceneContext>.Instance.GameModel;
            var holidays = world.GetHolidayModel();
            foreach (var gordo in holidays.eventGordos.Where(e => !packet.PartyGordos.Contains(e.id)).ToList())
            {
                holidays.eventGordos.Remove(gordo);
                world.GetGordoModel(gordo.objectId)?.SetGameObjectActive(false);
            }
            ApplyEach(HolidayModel.EventGordo.INSTANCES.Where(e => packet.PartyGordos.Contains(e.id) && holidays.eventGordos.Add(e)), e => "party gordo " + e.id, gordo =>
            {
                world.GetGordoModel(gordo.objectId)?.EventGordoActivate(true);
            });

            holidays.eventEchoNoteGordos.Clear();
            holidays.eventEchoNoteGordos.UnionWith(HolidayModel.EventEchoNoteGordo.INSTANCES.Where(e => packet.EchoNoteGordos.Contains(e.id)));
            ApplyEach(world.AllEchoNoteGordos(), g => "echo note gordo " + g.Key, gordo =>
            {
                gordo.Value.state = packet.BurstEchoNoteGordos.Contains(gordo.Key) ? EchoNoteGordoModel.State.POPPED : EchoNoteGordoModel.State.NOT_POPPED;
                gordo.Value.gameObject.SetActive(false);
                gordo.Value.gameObject.SetActive(EchoNoteGordos.Find(gordo.Key) != null);
            });

            Apply("instruments", () =>
            {
                var director = SRSingleton<SceneContext>.Instance.InstrumentDirector;
                foreach (var instrument in packet.Instruments) director.model.UnlockInstrument((InstrumentModel.Instrument)Enum.Parse(typeof(InstrumentModel.Instrument), instrument));
                if (packet.Instrument >= 0) director.SelectInstrument((InstrumentModel.Instrument)packet.Instrument);
                ((InstrumentDirector.OnInstrumentUnlockedDelegate)AccessTools.Field(typeof(InstrumentDirector), "onInstrumentUnlocked").GetValue(director)).Invoke(); // shows the ranch's instrument changer
            });
        }

        private static void OnWorldData(PacketWorldData packet)
        {
            if (packet.EndTime != 0) Apply("the time left", () => SRSingleton<SceneContext>.Instance.PlayerState.SetEndGameTime(packet.EndTime));
            foreach (var plort in packet.PlortsSold)
            {
                SRSingleton<SceneContext>.Instance.AchievementsDirector.AddToStat(AchievementsDirector.GameIdDictStat.PLORT_TYPES_SOLD, (Identifiable.Id)plort.Key, plort.Value);
            }
            SRSingleton<SceneContext>.Instance.GameModel.player.SetKeys(packet.Keys);
            SRSingleton<SceneContext>.Instance.GameModel.player.SetCurrency(packet.Currency);
            UnconfirmedCurrency = 0;
            SRSingleton<SceneContext>.Instance.TimeDirector.worldModel.worldTime = packet.WorldTime;
            SRSingleton<SceneContext>.Instance.GameModel.player.SetUnlockedZoneMaps(packet.MapUnlocks.Select(m => (ZoneDirector.Zone)m).ToList());
            ApplyEach(packet.Progress, p => "progress " + p.Key, progress =>
            {
                SRSingleton<SceneContext>.Instance.ProgressDirector.SetProgress((ProgressDirector.ProgressType)progress.Key, progress.Value);
            });
            SRSingleton<SceneContext>.Instance.GadgetDirector.model.blueprints = packet.GadgetsModel.blueprints;
            SRSingleton<SceneContext>.Instance.GadgetDirector.model.blueprintLockData = packet.GadgetsModel.blueprintLockData;
            SRSingleton<SceneContext>.Instance.GadgetDirector.model.availBlueprints = packet.GadgetsModel.availBlueprints;
            SRSingleton<SceneContext>.Instance.GadgetDirector.model.registeredBlueprints = packet.GadgetsModel.registeredBlueprints;
            SRSingleton<SceneContext>.Instance.GadgetDirector.model.gadgets = packet.GadgetsModel.gadgets;
            SRSingleton<SceneContext>.Instance.GadgetDirector.model.craftMatCounts = packet.GadgetsModel.craftMatCounts;
            ApplyEach(packet.Palette, p => "palette " + p.Key, pal =>
            {
                SRSingleton<SceneContext>.Instance.GameModel.GetRanchModel().SelectPalette((RanchDirector.PaletteType)pal.Key, (RanchDirector.Palette)pal.Value);
            });
            foreach (var upgrade in packet.AvailUpgrades.Select(u => (PlayerState.Upgrade)u))
            {
                if (!SRSingleton<SceneContext>.Instance.PlayerState.model.availUpgrades.Contains(upgrade))
                {
                    SRSingleton<SceneContext>.Instance.PlayerState.model.availUpgrades.Add(upgrade);
                }
                SRSingleton<SceneContext>.Instance.PlayerState.model.upgradeLocks.Remove(upgrade);
            }
            Apply("upgrades", () => SRSingleton<SceneContext>.Instance.PlayerState.model.SetUpgrades(packet.Upgrades.Select(u => (PlayerState.Upgrade)u).ToList()));
            Apply("pedia", () => SRSingleton<SceneContext>.Instance.PediaDirector.Unlock(packet.PediaUnlocks.Select(u => (PediaDirector.Id)u).ToArray()));

            SRSingleton<SceneContext>.Instance.EconomyDirector.worldModel.econSeed = packet.Seed;
            ApplyEach(packet.Prices, d => "price " + d.Key, data =>
            {
                SRSingleton<SceneContext>.Instance.EconomyDirector.currValueMap[(Identifiable.Id)data.Key].currValue = data.Value.currValue;
                SRSingleton<SceneContext>.Instance.EconomyDirector.currValueMap[(Identifiable.Id)data.Key].prevValue = data.Value.prevValue;
            });
            foreach (var data in packet.Saturation)
            {
                SRSingleton<SceneContext>.Instance.EconomyDirector.worldModel.marketSaturation[(Identifiable.Id)data.Key] = data.Value;
            }
            Apply("market display", () => SRSingleton<SceneContext>.Instance.EconomyDirector.didUpdateDelegate?.Invoke());

            SRSingleton<SceneContext>.Instance.MailDirector.model.Reset();
            ApplyEach(packet.Mails, m => "mail " + m.key, mail =>
            {
                SRSingleton<SceneContext>.Instance.MailDirector.model.AddMail(mail);
            });
            Apply("mail list", () => SRSingleton<SceneContext>.Instance.MailDirector.model.MailListChanged());

            ApplyEach(Resources.FindObjectsOfTypeAll<MapDataEntry>(), m => "map " + m, mapDataEntry =>
            {
                if (mapDataEntry != null && mapDataEntry.hologram != null && mapDataEntry.collider != null && mapDataEntry.activeFx != null)
                {
                    mapDataEntry.UpdateHologramState();
                }
            });

            var phaseSiteDirector = GameObject.FindObjectOfType<PhaseSiteDirector>();
            if (phaseSiteDirector != null)
            {
                phaseSiteDirector.ResetAllSites();
                foreach (PhaseSite phaseSite in new List<PhaseSite>(phaseSiteDirector.availablePhaseSites))
                {
                    if (packet.LemonTrees.Contains(phaseSite.id))
                    {
                        phaseSiteDirector.PlacePhaseObject(phaseSite);
                    }
                }
            }
            else
            {
                SRMP.Log("Could not find PhaseSiteDirector", "CLIENT");
            }
        }
        #endregion

        #region LandPlots
        private static void OnLandPlotSiloAmmoClear(PacketLandPlotSiloAmmoClear packet)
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
            }
            else
            {
                SRMP.Log("NetworkAmmo not found for clear: " + packet.ID);
            }
        }

        private static void OnLandPlotSiloContent(PacketLandPlotSiloContent packet)
        {
            if (NetworkAmmo.All.TryGetValue(packet.ID, out NetworkAmmo ammo))
            {
                ammo.Slots[packet.Slot] = packet.Count > 0 ? new Ammo.Slot((Identifiable.Id)packet.Ident, packet.Count) : null;
            }
        }

        private static void OnLandPlotSiloAmmoRemove(PacketLandPlotSiloAmmoRemove packet)
        {
            if (NetworkAmmo.All.TryGetValue(packet.ID, out NetworkAmmo ammo))
            {
                ammo.Decrement(packet.Slot, packet.Count);
            }
            else
            {
                SRMP.Log("NetworkAmmo not found for remove: " + packet.ID);
            }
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
        }

        private static void OnLandPlotSiloTake(PacketLandPlotSiloTake packet)
        {
            if (Globals.Actors.TryGetValue(packet.Actor, out NetworkActor item) && item.IsLocal)
            {
                SRSingleton<SceneContext>.Instance.Player.GetComponentInChildren<WeaponVacuum>().ForceJoint(item.GetComponent<Vacuumable>());
            }
        }

        private static void OnLandPlotSiloAmmoAdd(PacketLandPlotSiloAmmoAdd packet)
        {
            if (NetworkAmmo.All.TryGetValue(packet.ID, out NetworkAmmo ammo))
            {
                ammo.MaybeAddToSpecificSlot((Identifiable.Id)packet.Ident, null, packet.Slot, packet.Count, packet.Overflow);
            }
            else
            {
                SRMP.Log("NetworkAmmo not found for add: " + packet.ID);
            }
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
        }

        private static void OnLandPlotStartCollection(PacketLandPlotStartCollection packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                var collector = model.gameObj.GetComponentInChildren<PlortCollector>();
                if (collector != null)
                {
                    collector.StartCollection();
                }
            }
        }

        private static void OnLandPlotPlantGarden(PacketLandPlotPlantGarden packet)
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
                }
            }
        }

        private static void OnLandPlotUpgrade(PacketLandPlotUpgrade packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel landPlot))
            {
                var upgrade = (LandPlot.Upgrade)packet.Upgrade;
                GameObject plotObj = landPlot.gameObj;
                //SRMP.Log($"Upgrade {plotObj.name} with {upgrade}", "CLIENT");
                if (plotObj != null && !landPlot.HasUpgrade(upgrade))
                {
                    if (plotObj.activeInHierarchy)
                    {
                        plotObj.GetComponentInChildren<LandPlot>(true).AddUpgrade(upgrade);
                        GameObject.FindObjectOfType<LandPlotUI>()?.RebuildUI();
                    }
                    else
                    {
                        landPlot.upgrades.Add(upgrade);
                        foreach (PlotUpgrader plotUpgrader in plotObj.GetComponentsInChildren<PlotUpgrader>(true))
                        {
                            plotUpgrader.Apply(upgrade);
                        }
                    }
                }
            }
        }

        private static void OnLandPlotReplace(PacketLandPlotReplace packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                if (model.gameObj != null)
                {
                    NetworkHandlerServer.CloseLandPlotUI(model);
                    model.InstantiatePlot(SRSingleton<GameContext>.Instance.LookupDirector.GetPlotPrefab((LandPlot.Id)packet.Type), false);
                    model.Init();

                    model.gameObj.GetComponentInChildren<LandPlot>(true)?.Awake();
                    model.gameObj.GetComponentInChildren<GardenCatcher>(true)?.Awake();
                    model.gameObj.GetComponentInChildren<SiloStorage>(true)?.Awake();

                    model.NotifyParticipants();
                }
            }
        }

        private static void OnLandPlotCollect(PacketLandPlotCollect packet)
        {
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
        }

        private static void OnLandPlotFeed(PacketLandPlotFeed packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                model.nextFeedingTime = packet.NextTime;
                model.remainingFeedOperations = packet.Remaining;
            }
        }

        private static void OnLandPlotFeederSpeed(PacketLandPlotFeederSpeed packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                model.gameObj.GetComponentInChildren<SlimeFeeder>().SetFeederSpeed((SlimeFeeder.FeedSpeed)packet.Speed);
            }
        }

        private static void OnLandPlotSiloSlot(PacketLandPlotSiloSlot packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                model.siloStorageIndices[packet.ActivatorID] = packet.Slot;
                var activator = model.gameObj.GetComponentsInChildren<SiloStorageActivator>().FirstOrDefault(a => a.activatorIdx == packet.ActivatorID);
                if (activator != null)
                {
                    activator.OnActiveSlotChanged();
                }
            }
        }

        private static void OnLandPlotAsh(PacketLandPlotAsh packet)
        {
            if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(packet.ID, out LandPlotModel model))
            {
                model.ashUnits = packet.Amount;
                model.gameObj.GetComponentInChildren<FillableAshSource>().UpdateAshPosition();
            }
        }

        private static void OnLandPlotSiloRemove(PacketLandPlotSiloRemove packet)
        {
            SRSingleton<SceneContext>.Instance.GameModel.decorizer.Remove((Identifiable.Id)packet.Ident);
        }

        private static void OnLandPlotSiloInsert(PacketLandPlotSiloInsert packet)
        {
            SRSingleton<SceneContext>.Instance.GameModel.decorizer.Add((Identifiable.Id)packet.Ident);
        }

        private static void OnLandPlots(PacketLandplots packet)
        {
            ApplyEach(packet.LandPlots, l => "land plot " + l.ID, plotData =>
            {
                if (SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().TryGetValue(plotData.ID, out LandPlotModel model))
                {
                    if (model.gameObj != null)
                    {
                        model.InstantiatePlot(SRSingleton<GameContext>.Instance.LookupDirector.GetPlotPrefab(plotData.Model.typeId), false);
                        model.gameObj.GetComponentInChildren<LandPlot>(true)?.Awake();
                        model.Init();

                        model.ashUnits = plotData.Model.ashUnits;
                        model.attachedDeathTime = plotData.Model.attachedDeathTime;
                        model.attachedId = plotData.Model.attachedId;
                        model.attachedResourceId = plotData.Model.attachedResourceId;
                        model.collectorNextTime = plotData.Model.collectorNextTime;
                        model.feederCycleSpeed = plotData.Model.feederCycleSpeed;
                        model.nextFeedingTime = plotData.Model.nextFeedingTime;
                        model.remainingFeedOperations = plotData.Model.remainingFeedOperations;
                        model.siloStorageIndices = plotData.Model.siloStorageIndices;
                        model.typeId = plotData.Model.typeId;
                        model.upgrades = plotData.Model.upgrades.ToHashSet();
                        foreach (var ammo in plotData.Model.siloAmmo)
                        {
                            if (model.siloAmmo.TryGetValue(ammo.Key, out AmmoModel ammoModel))
                            {
                                ammoModel.usableSlots = ammo.Value.usableSlots;
                                ammoModel.slots = ammo.Value.slots;
                            }
                            else
                            {
                                ammoModel = new AmmoModel();
                                ammoModel.usableSlots = ammo.Value.usableSlots;
                                ammoModel.slots = ammo.Value.slots;
                                model.siloAmmo.Add(ammo.Key, ammoModel);
                            }
                        }
                        model.NotifyParticipants();
                    }
                }
            });
        }
        #endregion

        #region Actors
        private static void OnActorFX(PacketActorFX packet)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor)) NetworkActorFX.Apply(netActor, packet);
        }

        private static void OnActorGlitch(PacketActorGlitch packet)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor)) netActor.GetComponent<GlitchSlime>().enabled = true;
        }

        private static void OnActorFeral(PacketActorFeral packet)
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
        }

        private static void OnActorEmotions(PacketActorEmotions packet)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                var emotions = netActor.GetComponentInChildren<SlimeEmotions>(true);
                if (emotions != null)
                {
                    emotions.model.emotionAgitation.currVal = packet.Agitation;
                    emotions.model.emotionFear.currVal = packet.Fear;
                    emotions.model.emotionHunger.currVal = packet.Hunger;
                }
            }
        }

        private static void OnActorReproduceTime(PacketActorReproduceTime packet)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                var reproduce = netActor.GetComponentInChildren<Reproduce>(true);
                if (reproduce != null)
                {
                    reproduce.model.nextReproduceTime = packet.Time;
                }
            }
        }

        private static void OnActorResourceState(PacketActorResourceState packet)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                var cycle = netActor.GetComponentInChildren<ResourceCycle>(true);
                if (cycle != null)
                {
                    var state = (ResourceCycle.State)packet.State;
                    //SRMP.Log($"Resource state for {netActor.name} ({netActor.ID}): {state}", "CLIENT");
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
        }

        private static void OnActorResourceAttach(PacketActorResourceAttach packet)
        {
            if (packet.PlotID.Length < 1)
            {
                if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor) && Globals.SpawnResources.TryGetValue(packet.ResourceID, out NetworkSpawnResource netSpawnResource))
                {
                    var cycle = netActor.GetComponentInChildren<ResourceCycle>(true);
                    var joint = netSpawnResource.SpawnResource.SpawnJoints[packet.JointIndex];
                    //SRMP.Log($"Adding {cycle.name} to {joint.gameObject.GetGameObjectPath()}", "CLIENT");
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
                    //SRMP.Log($"Adding {cycle.name} to {joint.gameObject.GetGameObjectPath()}", "CLIENT");
                    cycle?.Attach(joint, new ResourceCycle.AdditionalRipeness(spawner.AdditionalRipenessPerSecond), null);
                }
            }
        }

        private static void OnActorPositions(PacketActorPositions packet)
        {
            foreach (var pose in packet.Poses)
            {
                if (Globals.Actors.TryGetValue(pose.ID, out NetworkActor netActor))
                {
                    netActor.AddSample(packet.SendTime, packet.Owner, pose.Position, pose.Rotation);
                }
            }
        }

        private static void OnActorOwner(PacketActorOwner packet)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                if (netActor.IsLocal && packet.Owner != Globals.LocalID) // the host wants it for another player
                {
                    netActor.DropOwnership(packet.Owner);
                    return;
                }
                netActor.SetOwnership(packet.Owner);
                if (netActor.IsLocal && !netActor.isActiveAndEnabled) // walked away since asking for it
                {
                    netActor.DropOwnership();
                }
            }
        }

        private static void OnActorDestroy(PacketActorDestroy packet)
        {
            if (Globals.Actors.TryGetValue(packet.ID, out NetworkActor netActor))
            {
                Globals.Actors.Remove(netActor.ID);
                Destroyer.DestroyActor(netActor.gameObject, "NetworkHandlerServer.OnActorDestroy");
                netActor.OnDestroyEffect(); // last, so that an actor without its effect is destroyed all the same
            }
        }

        private static void OnActorSpawn(PacketActorSpawn packet)
        {
            if (!Globals.Actors.ContainsKey(packet.ID))
            {
                var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab((Identifiable.Id)packet.Ident);
                var actorObj = SRBehaviour.InstantiateActor(prefab, (RegionRegistry.RegionSetId)packet.RegionSet, packet.Position, packet.Rotation, false);
                var netActor = actorObj.AddComponent<NetworkActor>();
                netActor.ID = packet.ID;
                netActor.Owner = packet.Owner;
                netActor.Ident = packet.Ident;
                netActor.RegionSet = packet.RegionSet;
                netActor.PlaceAt(packet.Position, packet.Rotation);

                Globals.Actors.Add(netActor.ID, netActor);
            }
            else
            {
                SRMP.Log($"Dublicate Actor ID: {packet.ID}");
            }
        }

        /// <summary>Shows an actor what its model holds now. Not its Identifiable, which would add it to its cell's list a second time.</summary>
        private static void NotifyParticipants(ActorModel model, GameObject actorObj)
        {
            foreach (var participant in actorObj.GetComponentsInChildren<ActorModel.Participant>(true).Where(p => !(p is Identifiable)))
            {
                participant.SetModel(model);
            }
        }

        private static void OnActors(PacketActors packet)
        {
            foreach (var actorData in packet.Actors)
            {
                if (!Globals.Actors.ContainsKey(actorData.ID))
                {
                    try
                    {
                        var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab((Identifiable.Id)actorData.Ident);
                        var actorObj = SRBehaviour.InstantiateActor(prefab, (RegionRegistry.RegionSetId)actorData.RegionSet, actorData.Position, actorData.Rotation, false);
                        var netActor = actorObj.AddComponent<NetworkActor>();
                        netActor.ID = actorData.ID;
                        netActor.Owner = actorData.Owner;
                        netActor.Ident = actorData.Ident;
                        netActor.RegionSet = actorData.RegionSet;
                        netActor.PlaceAt(actorData.Position, actorData.Rotation);

                        if (actorData.ProduceModel != null)
                        {
                            var resourceCycle = actorObj.GetComponentInChildren<ResourceCycle>(true);
                            if (resourceCycle != null)
                            {
                                resourceCycle.SetInitState(actorData.ProduceModel.state, actorData.ProduceModel.progressTime);
                            }
                        }
                        if (actorData.PlortDestroyTime.HasValue)
                        {
                            var plortDestroy = actorObj.GetComponentInChildren<DestroyPlortAfterTime>(true);
                            if (plortDestroy != null)
                            {
                                plortDestroy.plortModel.destroyTime = actorData.PlortDestroyTime.Value;
                            }
                        }
                        if (actorData.AnimalModel != null)
                        {
                            var model = netActor.AnimalModel;
                            if (model != null)
                            {
                                model.fashions = actorData.AnimalModel.fashions;
                                model.nextReproduceTime = actorData.AnimalModel.nextReproduceTime;
                                model.transformTime = actorData.AnimalModel.transformTime;

                                NotifyParticipants(model, actorObj);
                            }
                        }
                        if (actorData.SlimeModel != null)
                        {
                            var slimeEat = actorObj.GetComponentInChildren<SlimeEat>(true);
                            if (slimeEat != null)
                            {
                                slimeEat.slimeModel.emotionAgitation.currVal = actorData.SlimeModel.emotionAgitation.currVal;
                                slimeEat.slimeModel.emotionFear.currVal = actorData.SlimeModel.emotionFear.currVal;
                                slimeEat.slimeModel.emotionHunger.currVal = actorData.SlimeModel.emotionHunger.currVal;
                                slimeEat.slimeModel.isFeral = actorData.SlimeModel.isFeral;
                                slimeEat.slimeModel.isGlitch = actorData.SlimeModel.isGlitch;
                                slimeEat.slimeModel.fashions = actorData.SlimeModel.fashions;

                                NotifyParticipants(slimeEat.slimeModel, actorObj);
                            }
                        }

                        Globals.Actors.Add(netActor.ID, netActor);
                        if (netActor.Owner == 0 && netActor.isActiveAndEnabled)
                        {
                            netActor.TakeOwnership();
                        }
                    }
                    catch (Exception ex)
                    {
                        SRMP.Log($"Could not create actor {actorData.ID}: {ex}");
                    }
                }
                else
                {
                    SRMP.Log($"Dublicate Actor ID: {actorData.ID}");
                }
            }
        }
        #endregion

        #region Regions
        private static void OnRegionOwner(PacketRegionOwner packet)
        {
            if (Globals.Regions.TryGetValue(packet.ID, out NetworkRegion netRegion))
            {
                if (netRegion.IsLocal && packet.Owner != Globals.LocalID) // the host wants it
                {
                    netRegion.DropOwnership(packet.Owner);
                    return;
                }
                netRegion.SetOwnership(packet.Owner);
                if (netRegion.IsLocal && !netRegion.Region.root.activeInHierarchy) // walked away since asking for it
                {
                    netRegion.DropOwnership();
                }
            }
        }

        private static void OnSpawnResources(PacketSpawnResources packet)
        {
            foreach (var data in packet.SpawnResources)
            {
                NetworkSpawnResource.Find(data.PlotID, data.ResourceID)?.SetState(data);
            }
        }

        private static void OnSpawnResourceWater(PacketSpawnResourceWater packet)
        {
            var netSpawnResource = NetworkSpawnResource.Find(packet.PlotID, packet.ResourceID);
            if (netSpawnResource != null && netSpawnResource.IsReady)
            {
                netSpawnResource.SpawnResource.AddLiquid(Identifiable.Id.WATER_LIQUID, packet.Amount);
                netSpawnResource.ShowWater();
            }
        }
        #endregion

        #region Players
        private static void OnPlayerChat(PacketPlayerChat packet)
        {
            ChatUI.Instance.AddChatMessage(packet.message);
        }

        private static void OnPlayerUpgradeUnlock(PacketPlayerUpgradeUnlock packet)
        {
            if (!SRSingleton<SceneContext>.Instance.PlayerState.HasUpgrade((PlayerState.Upgrade)packet.Upgrade) &&
                !SRSingleton<SceneContext>.Instance.PlayerState.model.availUpgrades.Contains((PlayerState.Upgrade)packet.Upgrade))
            {
                SRSingleton<SceneContext>.Instance.PlayerState.model.availUpgrades.Add((PlayerState.Upgrade)packet.Upgrade);
                SRSingleton<SceneContext>.Instance.PlayerState.popupDir.QueueForPopup(new PlayerState.AvailUpgradePopupCreator((PlayerState.Upgrade)packet.Upgrade));
                SRSingleton<SceneContext>.Instance.PlayerState.popupDir.MaybePopupNext();
            }
            SRSingleton<SceneContext>.Instance.PlayerState.model.upgradeLocks.Remove((PlayerState.Upgrade)packet.Upgrade);
        }

        private static void OnPlayerUpgrade(PacketPlayerUpgrade packet)
        {
            SRSingleton<SceneContext>.Instance.PlayerState.AddUpgrade((PlayerState.Upgrade)packet.Upgrade);
            GameObject.FindObjectOfType<PersonalUpgradeUI>()?.RebuildUI();
        }

        private static void OnPlayerCurrencyDisplay(PacketPlayerCurrencyDisplay packet)
        {
            SRSingleton<SceneContext>.Instance.PlayerState.SetCurrencyDisplay(packet.IsNull ? null : new int?(packet.Currency));
            if (packet.IsNull)
            {
                SRSingleton<PopupElementsUI>.Instance.CreateCoinsPopup(packet.Currency, PlayerState.CoinsType.DRONE);
            }
        }

        private static void OnPlayerCurrency(PacketPlayerCurrency packet)
        {
            if (packet.Player == Globals.LocalID)
            {
                UnconfirmedCurrency -= packet.Adjust;
            }
            else
            {
                SRSingleton<PopupElementsUI>.Instance.CreateCoinsPopup(packet.Adjust, (PlayerState.CoinsType)packet.Type);
            }
            SRSingleton<SceneContext>.Instance.PlayerState.model.currency = Math.Max(0, packet.Total + UnconfirmedCurrency);
        }

        private static void OnPlayerFX(PacketPlayerFX packet)
        {
            if (Globals.Players.TryGetValue(packet.ID, out NetworkPlayer player))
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
                }
            }
        }

        private static void OnPlayerAnimation(PacketPlayerAnimation packet)
        {
            //handle character animation triggers
            PacketPlayerAnimation.AnimationType type = (PacketPlayerAnimation.AnimationType)packet.Type;



            if (Globals.Players.TryGetValue(packet.ID, out NetworkPlayer player) && player.HasLoaded)
            {
                if(type == PacketPlayerAnimation.AnimationType.Speed)
                    player.ReadAnimatorSpeed(packet.internalData);
                else if (type == PacketPlayerAnimation.AnimationType.Parameters)
                {
                    player.ReadParameters(packet.internalData);
                }
                else
                    player.ReadAnimatorLayer(packet.internalData);
            }
        }

        private static void OnPlayerVacpack(PacketPlayerVacpack packet)
        {
            try
            {
                VacpackSlot.Restore(SRSingleton<SceneContext>.Instance.PlayerState, JsonConvert.DeserializeObject<List<VacpackSlot>>(packet.Slots));
            }
            catch (JsonException e)
            {
                SRMP.Log($"Ignoring an unreadable vacpack from the host: {e.Message}");
            }
        }

        private static void OnPlayerPosition(PacketPlayerPosition packet)
        {
            if (Globals.Players.TryGetValue(packet.ID, out NetworkPlayer player) && !player.IsLocal && player.HasLoaded && Globals.GameLoaded)
            {
                player.AddSample(packet.SendTime, packet.Position, packet.Rotation, packet.WeaponY);
                player.CurrentRegionSet = (RegionRegistry.RegionSetId)packet.RegionSet;
            }
        }

        private static void OnPlayerTeleport(PacketPlayerTeleport packet)
        {
            if (Globals.Players.TryGetValue(packet.ID, out NetworkPlayer player) && player.IsLocal && player.HasLoaded && Globals.GameLoaded)
            {
                if (packet.OnLoad)
                {
                    SRSingleton<SceneContext>.Instance.player.GetComponentInChildren<vp_FPCamera>().SetRotation(new Vector2(Mathf.DeltaAngle(0, packet.WeaponY), packet.Rotation));
                    SRMP.Log("Player is being placed where the host's save left them", "CLIENT");
                }
                else
                {
                    SRMP.Log("Player is being teleported", "CLIENT");
                }

                SRSingleton<SceneContext>.Instance.player.transform.position = packet.Position;
                SRSingleton<SceneContext>.Instance.player.transform.eulerAngles = new Vector3(0, packet.Rotation, 0);
                SRSingleton<SceneContext>.Instance.PlayerState.model.SetCurrRegionSet((RegionRegistry.RegionSetId)packet.RegionSet);

                if (!packet.OnLoad)
                {
                    SRSingleton<Overlay>.Instance.PlayTeleport();
                }
            }
        }

        private static void OnPlayerLoaded(PacketPlayerLoaded packet)
        {
            if (Globals.Players.TryGetValue(packet.ID, out NetworkPlayer player))
            {
                if (player.IsLocal)
                {
                    Globals.ClientLoaded = true;
                    foreach (var netRegion in Globals.Regions.Values)
                    {
                        if (netRegion.Owner == 0 && netRegion.Region.root.activeInHierarchy) netRegion.TakeOwnership();
                    }
                    SRMP.Log("Received all data, multiplayer fully loaded!", "CLIENT");
                }
                else if (!player.HasLoaded)
                {
                    player.HasLoaded = true;

                    if (Globals.GameLoaded)
                    {
                        player.Spawn();
                    }
                }
                Globals.LocalPlayer.AnnouncePosition(); // the host ignored any sent before it knew this player had loaded
            }
        }

        private static void OnPlayerLeft(PacketPlayerLeft packet)
        {
            if (Globals.Players.TryGetValue(packet.ID, out NetworkPlayer player))
            {
                GameObject.Destroy(player.gameObject);
                Globals.Players.Remove(packet.ID);
            }
        }

        private static void OnPlayerJoined(PacketPlayerJoined packet)
        {
            if (Globals.Players.ContainsKey(packet.ID)) return; // the host announces someone who connects at the same time as this guest twice

            AddPlayer(packet.ID, packet.Username);
        }

        internal static NetworkPlayer AddPlayer(byte id, string username)
        {
            var playerObj = new GameObject($"{username} ({id})");
            GameObject.DontDestroyOnLoad(playerObj);
            var player = playerObj.AddComponent<NetworkPlayer>();
            player.ID = id;
            player.Username = username;

            Globals.Players.Add(id, player);
            return player;
        }
        #endregion
    }
}
