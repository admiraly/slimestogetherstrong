#if DEBUG
using HarmonyLib;
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test builds only: AutoTest's commands for one-time rewards and world events (tests/rewards.sh).
    /// </summary>
    public static class RewardTests
    {
        internal static readonly List<KeyValuePair<Identifiable.Id, Vector3>> Appeared = new List<KeyValuePair<Identifiable.Id, Vector3>>();

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        private static ExchangeDirector Exchange => Scene.ExchangeDirector;

        private static T Parse<T>(string s) => (T)Enum.Parse(typeof(T), s, true);

        /// <summary>Runs the command and returns true, or returns false if it isn't one of these.</summary>
        public static bool Run(string[] a)
        {
            switch (a[0].ToLower())
            {
                case "mark": // mark TEXT (guests): tells when a message to the host has come back; all that was sent before it has arrived by then
                    new PacketPlayerChat() { message = "mark " + a[1] }.Send();
                    SRMP.Instance.StartCoroutine(AwaitMark(a[1]));
                    break;
                case "acceptors": // where items are handed in, for which offers, and who then gives the reward
                    foreach (var acceptor in Globals.ExchangeAcceptors.Values)
                    {
                        var givers = acceptor.transform.parent.GetComponentsInChildren<ExchangeDirector.Awarder>(true);
                        AutoTest.Out($"acceptor {acceptor.ID} {acceptor.gameObject.GetGameObjectPath()} at {acceptor.transform.position:F1} {acceptor.Region.Region.setId} on={acceptor.gameObject.activeInHierarchy} takes={string.Join(",", acceptor.Acceptor.offerTypes)} gives={string.Join(",", givers.Select(Giver))}");
                    }
                    break;
                case "offers": // offers TYPE
                    AutoTest.Out("offers " + string.Join("", Exchange.worldModel.currOffers.Where(o => o.Key == Parse<ExchangeDirector.OfferType>(a[1])).Select(o => $"{o.Key} {o.Value.offerId} {string.Join(",", o.Value.requests.Select(r => $"{r.id}={r.progress}/{r.count}"))}")));
                    break;
                case "offer": // offer TYPE ITEM COUNT REWARD REWARD_COUNT [RANCHER]: start this offer and announce it, as picking a daily offer does
                    {
                        var type = Parse<ExchangeDirector.OfferType>(a[1]);
                        var spec = Enum.TryParse(a[4], true, out ExchangeDirector.NonIdentReward s) ? s : ExchangeDirector.NonIdentReward.NONE;
                        var offer = new ExchangeDirector.Offer("test" + a[2] + a[4], a.Length > 6 ? a[6] : "thora", Scene.TimeDirector.HoursFromNow(24), Scene.TimeDirector.HoursFromNow(1),
                            new List<ExchangeDirector.RequestedItemEntry> { new ExchangeDirector.RequestedItemEntry(Parse<Identifiable.Id>(a[2]), int.Parse(a[3]), 0, ExchangeDirector.NonIdentReward.NONE) },
                            new List<ExchangeDirector.ItemEntry> { new ExchangeDirector.ItemEntry(spec == ExchangeDirector.NonIdentReward.NONE ? Parse<Identifiable.Id>(a[4]) : Identifiable.Id.NONE, int.Parse(a[5]), spec) });
                        Exchange.worldModel.currOffers[type] = offer;
                        Exchange.OfferDidChange();
                        new PacketExchangeOffer() { Type = (byte)type, Offer = offer }.Send();
                        break;
                    }
                case "pick": // pick RANCHER: choose this one's daily offer on the exchange's screen
                    Exchange.SelectDailyOffer(a[1], false);
                    break;
                case "offerdrop": // the host's daily offer runs out
                    Exchange.ClearOffer(ExchangeDirector.OfferType.GENERAL);
                    break;
                case "handin": // handin ACCEPTOR ITEM [COUNT]: shoot new items into the acceptor's trigger
                    {
                        var acceptor = Globals.ExchangeAcceptors[int.Parse(a[1])];
                        for (int i = 0; i < (a.Length > 3 ? int.Parse(a[3]) : 1); i++)
                            acceptor.Acceptor.OnTriggerEnter(Spawn(a[2], acceptor.transform.position + Vector3.up * 5f));
                        break;
                    }
                case "secondlook": // secondlook SLIME: a copy of its look takes the place of the one from the DLC, which test games don't have; also in the menu
                    {
                        var slime = SRSingleton<GameContext>.Instance.SlimeDefinitions.GetSlimeByIdentifiableId(Parse<Identifiable.Id>(a[1]));
                        var copy = UnityEngine.Object.Instantiate(slime.Appearances.First());
                        copy.SaveSet = SlimeAppearance.AppearanceSaveSet.SECRET_STYLE;
                        slime.AppearancesDynamic.Add(copy);
                        if (Globals.GameLoaded) Scene.SlimeAppearanceDirector.RegisterDependentAppearances(slime, copy);
                        break;
                    }
                case "slimelook": // slimelook SLIME [NUMBER]: unlock this look and choose it, as on the Slimepedia's page for looks; prints the looks it has
                    {
                        var looks = Scene.SlimeAppearanceDirector;
                        var slime = looks.SlimeDefinitions.GetSlimeByIdentifiableId(Parse<Identifiable.Id>(a[1]));
                        if (a.Length > 2)
                        {
                            looks.UnlockAppearance(slime, slime.Appearances.ElementAt(int.Parse(a[2])));
                            var page = UnityEngine.Object.Instantiate(Resources.FindObjectsOfTypeAll<SlimeAppearanceUI>().First().slimeAppearanceCarouselPrefab);
                            var carousel = page.GetComponentInChildren<SlimeAppearanceCarousel>();
                            carousel.onSlimeAppearanceConfirmed += looks.UpdateChosenSlimeAppearance;
                            carousel.ShowSlime(slime);
                            carousel.ConfirmSlimeAppearance(int.Parse(a[2]));
                            UnityEngine.Object.Destroy(page);
                        }
                        AutoTest.Out($"slimelook {a[1]} {looks.GetChosenSlimeAppearance(slime).SaveSet} of {string.Join(",", looks.GetUnlockedAppearances(slime).Select(l => l.SaveSet).OrderBy(l => l))}, exist {slime.Appearances.Count()}");
                        break;
                    }
                case "watch": // start counting what appears in the world
                    Appeared.Clear();
                    AutoTest.Out("watching");
                    break;
                case "new": // new X Y Z ID[,ID]: how many of them appeared within 10 metres since then, also when they were eaten or fell into the sea
                    {
                        var place = new Vector3(float.Parse(a[1]), float.Parse(a[2]), float.Parse(a[3]));
                        var ids = a[4].Split(',').Select(Parse<Identifiable.Id>).ToList();
                        AutoTest.Out($"new {Appeared.Count(x => ids.Contains(x.Key) && Vector3.Distance(x.Value, place) < 10f)}");
                        break;
                    }
                case "actors": // actors ID...: how many there are in the whole world, loaded areas or not
                    foreach (var name in a.Skip(1))
                    {
                        var id = Parse<Identifiable.Id>(name);
                        var all = Globals.Actors.Values.Where(x => x != null && x.Ident == (ushort)id).ToList();
                        AutoTest.Out($"actors {name} {all.Count}");
                        foreach (var x in all.Take(4))
                            AutoTest.Out($"  {name}#{x.ID} owner={x.Owner} at {x.transform.position:F1} on={x.gameObject.activeInHierarchy} kinematic={x.GetComponent<Rigidbody>()?.isKinematic}");
                    }
                    break;
                case "gordo": // gordo ID: eaten count, whether it can be seen
                    {
                        var gordo = Gordo(a[1]);
                        AutoTest.Out($"gordo {a[1]} " + (gordo == null ? "none" : $"{gordo.name} {gordo.GetEatenCount()}/{gordo.GetTargetCount()} {(gordo.gameObject.activeSelf ? "shown" : "hidden")} loaded={gordo.transform.parent.gameObject.activeInHierarchy} netId={gordo.GetComponent<NetworkGordo>()?.ID} rewards={(gordo.rewards?.activeRewards == null ? "unset" : string.Join(",", gordo.rewards.activeRewards.Select(r => r.name)))}"));
                        break;
                    }
                case "gordoset": // gordoset ID COUNT: this game's eaten count, not announced
                    Gordo(a[1]).SetEatenCount(int.Parse(a[2]));
                    break;
                case "gordoeat": // gordoeat ID FOOD [COUNT]: put new food in the gordo's mouth
                    {
                        var gordo = Gordo(a[1]);
                        int ate = 0;
                        for (int i = 0; i < (a.Length > 3 ? int.Parse(a[3]) : 1); i++)
                        {
                            var food = Spawn(a[2], gordo.transform.position + Vector3.up * 20f);
                            if (gordo.MaybeEat(food)) ate++;
                            else Destroyer.DestroyActor(food.gameObject, "RewardTests");
                        }
                        AutoTest.Out($"gordoeat {a[1]} ate={ate}");
                        break;
                    }
                case "gordosend": // gordosend ID COUNT: only send that this player fed the gordo, as a packet that comes too late does
                    new PacketGordoEat() { ID = Gordo(a[1]).GetComponent<NetworkGordo>().ID, Position = Gordo(a[1]).transform.position, Rotation = Quaternion.identity, Count = int.Parse(a[2]) }.Send();
                    break;
                case "gordofavorites": // the food each gordo in the world likes best
                    AutoTest.Out("gordofavorites " + string.Join(" | ", Globals.Gordos.Values.Select(g => $"{g.ID} {g.Gordo.name} {g.Gordo.slimeDefinition.Diet.EatMap.Select(e => e.eats).FirstOrDefault()} at {g.transform.position:F0} {g.Region?.Region.setId} gives={(g.Gordo.rewards.activeRewards == null ? "unset" : string.Join(",", g.Gordo.rewards.activeRewards.Select(r => r.name)))}")));
                    break;
                case "place": // place SITE GADGET: put a new gadget on the site, in the site's window
                    {
                        Scene.GadgetDirector.AddGadget(Parse<Gadget.Id>(a[2]));
                        Scene.GameModel.AllGadgetSites()[a[1]].transform.GetComponent<GadgetSite>().Activate();
                        UnityEngine.Object.FindObjectOfType<PlaceGadgetUI>().Place(Parse<Gadget.Id>(a[2]));
                        break;
                    }
                case "bait": // bait SITE FOOD
                    Snare(a[1]).AttachBait(Parse<Identifiable.Id>(a[2]));
                    break;
                case "snare": // snare SITE [GORDO]: what the night does to a baited snare
                    if (a.Length > 2) Snare(a[1]).SnareGordo(Parse<Identifiable.Id>(a[2])); else Snare(a[1]).SnareGordo();
                    break;
                case "echonet": // echonet SITE: reset the net's timer, as arriving at it does
                    {
                        var net = Globals.GadgetSites[a[1]].GetComponentInChildren<EchoNet>(true);
                        net.ResetSpawnTime(net.model);
                        break;
                    }
                case "echotime": // echotime SITE: how many game minutes ago the net last spawned echoes (one passes per second)
                    {
                        var net = Globals.GadgetSites[a[1]].GetComponentInChildren<EchoNet>(true);
                        AutoTest.Out($"echotime {(Scene.TimeDirector.WorldTime() - net.model.lastSpawnTime) / 60:0}");
                        break;
                    }
                case "decorizers":
                    AutoTest.Out("decorizers " + string.Join(" | ", Decorizers().Select(d => $"{d.id} at {d.transform.position:F1} on={d.gameObject.activeInHierarchy} shows={d.selected}")));
                    break;
                case "stored": // stored ID...: how many of each the decorizers hold
                    AutoTest.Out("stored " + string.Join(",", a.Skip(1).Select(id => id + "=" + Scene.GameModel.decorizer.contents.GetCount(Parse<Identifiable.Id>(id)))));
                    break;
                case "cleanup": // cleanup DECORIZER: its screen's button that stores the area's loose decorations
                    Decorizers().First(d => d.id == a[1]).Cleanup(DecorizerModel.ITEM_CLASSES.SelectMany(c => c));
                    break;
                case "generators":
                    AutoTest.Out("generators " + string.Join(" | ", QuicksilverEnergyGenerator.allGenerators.Select(g => $"{g.id} at {g.transform.position:F1} {g.model.state} here={Globals.LocalPlayer.CurrentGenerator == g}")));
                    break;
                case "generator": // generator GENERATOR
                    AutoTest.Out($"generator {a[1]} {QuicksilverEnergyGenerator.allGenerators.First(g => g.id == a[1]).model.state}");
                    break;
                case "race": // race GENERATOR start|end
                    {
                        var generator = QuicksilverEnergyGenerator.allGenerators.First(g => g.id == a[1]);
                        if (a[2] == "start") Scene.PlayerState.SetAmmoMode(PlayerState.AmmoMode.NIMBLE_VALLEY); // the vacpack's race display
                        if (a[2] == "start") generator.Activate(); else generator.SetState(QuicksilverEnergyGenerator.State.COOLDOWN, false); // as dying in a race does
                        break;
                    }
                case "nutcrackers":
                    AutoTest.Out("nutcrackers " + string.Join(" | ", Globals.Nutcrackers.Values.Select(n => $"{n.ID} at {n.transform.position:F1} on={n.gameObject.activeInHierarchy}")));
                    break;
                case "crack": // crack NUTCRACKER: put a new nut in it
                    {
                        var cracker = Globals.Nutcrackers[int.Parse(a[1])];
                        cracker.Cracker.OnTriggerEnter(Spawn(cracker.Cracker.convertFromId.ToString(), cracker.transform.position + Vector3.up));
                        break;
                    }
                case "offerclear": // offerclear TYPE: only send that this player's crate was opened, as a packet that comes too late does
                    new PacketExchangeClear() { Type = (byte)Parse<ExchangeDirector.OfferType>(a[1]) }.Send();
                    break;
                case "keys": // keys [COUNT]: how many the party has; with a count, set this game's, not announced
                    if (a.Length > 1) Scene.PlayerState.model.keys = int.Parse(a[1]);
                    AutoTest.Out($"keys {Scene.PlayerState.GetKeys()}");
                    break;
                case "takekey": // takekey [ACTOR]: touch a key, or this one if another player hasn't taken it yet
                    SlimeKey.allKeys.FirstOrDefault(k => a.Length < 2 || k.GetComponent<NetworkActor>().ID == int.Parse(a[1]))?.OnTriggerEnter(Scene.Player.GetComponent<Collider>());
                    break;
                case "akey": // the actor ID of a key in the world
                    AutoTest.Out($"akey {SlimeKey.allKeys.First().GetComponent<NetworkActor>().ID}");
                    break;
                case "gates":
                    AutoTest.Out("gates " + string.Join(" | ", Gates().Select(g => $"{g.gateDoor.id} {g.gateDoor.CurrState} at {g.transform.position:F1}")));
                    break;
                case "gate": // gate DOOR [open]: its state; open: press its button as a player with a key does
                    {
                        var gate = Gates().First(g => g.gateDoor.id == a[1]);
                        if (a.Length > 2) { if (gate.gateDoor.CurrState == AccessDoor.State.LOCKED && Scene.PlayerState.GetKeys() > 0) gate.Activate(); }
                        else AutoTest.Out($"gate {a[1]} {gate.gateDoor.CurrState}");
                        break;
                    }
                case "notes": // notes GORDO: whether this echo note gordo has burst, what is shown of it, the notes in the world and the instruments the party has
                    {
                        var gordo = Scene.GameModel.GetEchoNoteGordoModel(a[1]).gameObject.GetComponent<EchoNoteGordo>();
                        AutoTest.Out($"notes {gordo.id} {gordo.model.state} there={gordo.gameObject.activeSelf}" + (!gordo.gameObject.activeSelf ? "" : $" body={gordo.gordo.activeSelf} way={gordo.ring.activeSelf} notes={Scene.GameModel.AllActors().Values.Count(m => Identifiable.IsEchoNote(m.ident))} instruments={string.Join(",", Scene.InstrumentDirector.GetUnlockedInstruments().OrderBy(i => i))}"));
                        break;
                    }
                case "notesat": // notesat GORDO: where it is
                    AutoTest.Out($"notesat {Num(Scene.GameModel.GetEchoNoteGordoModel(a[1]).gameObject.GetComponent<EchoNoteGordo>().gordo.transform.position)}");
                    break;
                case "notesday": // notesday GORDO: this gordo is there today, too; not announced
                    Scene.GameModel.GetHolidayModel().eventEchoNoteGordos.Add(HolidayModel.EventEchoNoteGordo.INSTANCES.First(e => e.objectId == a[1]));
                    Scene.GameModel.GetEchoNoteGordoModel(a[1]).Activate(true);
                    break;
                case "instrument": // instrument [next]: the one the echo notes sound like; next: press the ranch's button for it
                    if (a.Length > 1) Scene.InstrumentDirector.SelectNextInstrument();
                    AutoTest.Out($"instrument {Scene.GameModel.GetInstrumentModel().GetCurrentlySelectedInstrument()}");
                    break;
                case "timeleft": // timeleft [HOURS]: until a rush mode world ends; with a number, make this world end then, not announced
                    if (a.Length > 1) Scene.PlayerState.model.endGameTime = Math.Round(Scene.TimeDirector.HoursFromNow(float.Parse(a[1])));
                    AutoTest.Out($"timeleft {Scene.PlayerState.GetEndGameTime() - s_End:0}");
                    s_End = Scene.PlayerState.GetEndGameTime() ?? 0;
                    break;
                case "progress": // progress TYPE [AMOUNT]: how far the players have got with something, MOCHI_REWARDS for example. With an amount they get that far first
                    if (a.Length > 2) Scene.ProgressDirector.SetProgress(Parse<ProgressDirector.ProgressType>(a[1]), int.Parse(a[2]));
                    AutoTest.Out($"progress {a[1]} {Scene.ProgressDirector.GetProgress(Parse<ProgressDirector.ProgressType>(a[1]))}");
                    break;
                default:
                    return false;
            }
            return true;
        }

        private static double s_End;

        private static string Num(Vector3 v) => FormattableString.Invariant($"{v.x:0.0} {v.y:0.0} {v.z:0.0}");

        private static IEnumerator AwaitMark(string text)
        {
            while (!ChatUI.Instance.HasForTests("mark " + text)) yield return null;
            AutoTest.Out($"mark {text} is back");
        }

        private static string Giver(ExchangeDirector.Awarder giver)
        {
            var c = (Component)giver;
            var region = c.GetComponentInParent<Region>();
            string gives = giver is ExchangeEjector e ? $"{e.offerType}:{e.cratePrefab.name}/kinematic={e.cratePrefab.GetComponent<Rigidbody>().isKinematic}/onStart={e.cratePrefab.GetComponent<ExchangeBreakOnImpact>().breakOpenOnStart}"
                : giver is DirectRewardEjector d ? $"{d.offerType}:{d.rewardPrefab.name}x{d.rewardCount}/kinematic={d.rewardPrefab.GetComponent<Rigidbody>()?.isKinematic}"
                : giver is RancherProgressAwarder p ? $"{p.offerType}:{p.progressType}" : giver.GetType().Name;
            return $"{gives}@{c.transform.position:F1}/on={c.gameObject.activeInHierarchy}/region={(region == null ? "none" : region.name)}";
        }

        private static Collider Spawn(string id, Vector3 at) => SRBehaviour.InstantiateActor(
            SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Parse<Identifiable.Id>(id)), Scene.GameModel.player.currRegionSetId, at, Quaternion.identity).GetComponentInChildren<Collider>();

        private static GordoEat Gordo(string id) => Globals.GadgetSites.TryGetValue(id, out var site) ? site.GetComponentInChildren<GordoEat>(true) : Globals.Gordos[id].Gordo;

        private static IEnumerable<SlimeGateActivator> Gates() => Resources.FindObjectsOfTypeAll<SlimeGateActivator>().Where(g => g.gateDoor != null && g.gateDoor.model != null);

        private static GordoSnare Snare(string site) => Globals.GadgetSites[site].GetComponentInChildren<GordoSnare>(true);

        private static IEnumerable<DecorizerStorage> Decorizers() => Scene.GameModel.decorizer.participants.Cast<DecorizerStorage>();
    }

    [HarmonyPatch(typeof(GameModel), "RegisterActor")]
    static class RewardTests_RegisterActor
    {
        static void Postfix(GameObject gameObj)
        {
            if (AutoTest.Active) RewardTests.Appeared.Add(new KeyValuePair<Identifiable.Id, Vector3>(Identifiable.GetId(gameObj), gameObj.transform.position));
        }
    }
}
#endif
