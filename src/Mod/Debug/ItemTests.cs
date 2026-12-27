#if DEBUG
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Networking;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test commands of tests/items.sh, run through AutoTest: each does what a player's or a plot's action does, by calling
    /// the game's own method for it, or shows what this game believes about items, crops, storage and money.
    /// </summary>
    internal static class ItemTests
    {
        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        private static Func<string> s_Bought;

        private static void Out(string msg) => AutoTest.Out(msg);

        private static Identifiable.Id Id(string s) => (Identifiable.Id)Enum.Parse(typeof(Identifiable.Id), s, true);

        private static string Owner(NetworkActor actor) => actor == null ? "-" : actor.IsLocal ? "me" : actor.Owner.ToString();

        private static string Num(double d) => d.ToString("0.00", CultureInfo.InvariantCulture);

        private static double Hours(double worldTime) => worldTime / 3600.0;

        private static GameObject Plot(string id) => Scene.GameModel.AllLandPlots()[id].gameObj;

        /// <summary>What grows in this land plot, or the wild patch with this network ID.</summary>
        private static SpawnResource Spawner(string s) => int.TryParse(s, out int id) ? Globals.SpawnResources[id].SpawnResource : Plot(s).GetComponentInChildren<SpawnResource>(true);

        /// <summary>The nearest wild phase lemon tree.</summary>
        private static SpawnResource LemonTree => UnityEngine.Object.FindObjectsOfType<LemonPhasor>().OrderBy(t => (t.transform.position - Scene.Player.transform.position).sqrMagnitude).First().GetComponent<SpawnResource>();

        /// <summary>A silo opening that is in use, switched to this slot as its button does.</summary>
        private static SiloCatcher Catcher(string plot, string slot)
        {
            var catcher = Plot(plot).GetComponentsInChildren<SiloCatcher>().First(c => c.type == SiloCatcher.Type.SILO_DEFAULT);
            catcher.slotIdx = int.Parse(slot);
            return catcher;
        }

        /// <summary>Holds the vac in front of the opening for a moment.</summary>
        internal static void TakeFrom(SiloCatcher catcher)
        {
            var activator = Scene.Player.GetComponentInChildren<SiloActivator>(true);
            Scene.Player.transform.position = catcher.transform.position + catcher.transform.forward * 2.5f;
            activator.transform.position = catcher.transform.position + catcher.transform.forward * 2.5f;
            bool was = activator.enabled;
            activator.enabled = true;
            catcher.nextEject = 0;
            catcher.OnTriggerStay(activator.GetComponentInChildren<Collider>(true));
            activator.enabled = was;
        }

        /// <summary>The actor with this network ID, or the nearest one of this type.</summary>
        private static NetworkActor Actor(string s)
        {
            if (int.TryParse(s, out int id)) return Globals.Actors.TryGetValue(id, out var known) ? known : null;
            var type = Id(s);
            var me = Scene.Player.transform.position;
            return Globals.Actors.Values.Where(x => x != null && x.Ident == (ushort)type).OrderBy(x => (x.transform.position - me).sqrMagnitude).FirstOrDefault();
        }

        private static string Slots(Ammo ammo) =>
            string.Join(" ", ammo.Slots.Select((s, i) => s == null ? null : $"{i}:{s.id}x{s.count}").Where(s => s != null).DefaultIfEmpty("empty"));

        public static bool Run(string[] a, Action<string[]> run, MonoBehaviour host)
        {
            switch (a[0].ToLower())
            {
                case "at": // at UNIX_SECONDS COMMAND...: run a command at this moment, so that both games do something at once
                    host.StartCoroutine(At(double.Parse(a[1], CultureInfo.InvariantCulture), () => run(a.Skip(2).ToArray())));
                    return true;
                case "tally": // tally ID: how many of it exist, shared with the other player and in this one's vacpack, without those that still hang on a plant
                    {
                        var id = Id(a[1]);
                        int world = Scene.GameModel.AllActors().Values.Count(x => x.ident == id && x.transform != null && x.transform.GetComponent<ResourceCycle>()?.joint == null);
                        int Count(Ammo ammo) => ammo.Slots.Where(s => s != null && s.id == id).Sum(s => s.count);
                        int vac = Scene.PlayerState.ammoDict.Values.Sum(Count);
                        int stored = NetworkAmmo.All.Values.Where(x => x.Silo != null).Sum(Count);
                        int drones = Resources.FindObjectsOfTypeAll<Drone>().Where(d => d.gameObject.scene.IsValid() && d.ammo != null).Sum(d => Count(d.ammo));
                        int refinery = Scene.GadgetDirector.GetRefineryCount(id);
                        Out($"tally {id} shared={world + stored + drones + refinery} vac={vac} world={world} stored={stored} drones={drones} refinery={refinery}");
                        return true;
                    }
                case "grab": // grab ACTOR|TYPE: hold the vac on it until it is in the vacpack or gone
                    host.StartCoroutine(Grab(Actor(a[1]), a[1]));
                    return true;
                case "mine": // mine: every actor this game simulates
                    Out("mine " + string.Join(" ", Globals.Actors.Values.Where(x => x != null && x.isActiveAndEnabled && x.IsLocal).Select(x => x.ID).OrderBy(id => id)));
                    return true;
                case "unowned": // every actor and region that is loaded here but simulated by nobody
                    Out($"unowned actors={Globals.Actors.Values.Count(x => x != null && x.isActiveAndEnabled && x.Owner == 0)} regions={Globals.Regions.Values.Count(r => r.Region.root.activeInHierarchy && r.Owner == 0)}");
                    return true;
                case "chomp": // chomp SLIME FOOD: the slime bites the food, as when they touch
                    {
                        var slime = Actor(a[1]);
                        var food = Actor(a[2]);
                        slime.GetComponent<Chomper>().nextChompTime = 0;
                        Out($"chomp {a[1]} owner={Owner(slime)} food #{food.ID} owner={Owner(food)}: {slime.SlimeEat.MaybeSpinAndChomp(food.gameObject, true)}");
                        return true;
                    }
                case "pod": // pod ID [open]: its state; open: press the button on it
                    {
                        var pod = Globals.TreasurePods[a[1]].Pod;
                        if (a.Length > 2 && pod.CurrState == TreasurePod.State.LOCKED) pod.Activate();
                        Out($"pod {a[1]} {pod.CurrState}");
                        return true;
                    }
                case "refinery": // refinery ID [COUNT]: what the refinery holds; COUNT sets it on this side only
                    if (a.Length > 2) Scene.GadgetDirector.model.craftMatCounts[Id(a[1])] = int.Parse(a[2]);
                    Out($"refinery {a[1]} {Scene.GadgetDirector.GetRefineryCount(Id(a[1]))}");
                    return true;
                case "refine": // refine ID COUNT: put it in the refinery, as a drone does
                    Out($"refine {a[1]} {Scene.GadgetDirector.AddToRefinery(Id(a[1]), int.Parse(a[2]), false)}");
                    return true;
                case "gadget": // gadget ID [make]: how many are owned; make: press Fabricate in the fabricator
                    {
                        var id = (Gadget.Id)Enum.Parse(typeof(Gadget.Id), a[1], true);
                        if (a.Length > 2) Fabricator().Fabricate(id);
                        Out($"gadget {id} {Scene.GadgetDirector.GetGadgetCount(id)}");
                        return true;
                    }
                case "earn": // earn AMOUNT [COINS_TYPE]: NONE as a found item that turns into money
                    Scene.PlayerState.AddCurrency(int.Parse(a[1]), a.Length > 2 ? (PlayerState.CoinsType)Enum.Parse(typeof(PlayerState.CoinsType), a[2]) : PlayerState.CoinsType.NORM);
                    return true;
                case "pay":
                    Scene.PlayerState.SpendCurrency(int.Parse(a[1]));
                    return true;
                case "buy": // buy PLOT_TYPE PRICE: an upgrade, a blueprint, a partner level, a door and this type of plot, the first of each still for sale, at this price each and as their screens do it
                    {
                        void Pay() => Scene.PlayerState.SpendCurrency(int.Parse(a[2]));
                        var upgrade = Enum.GetValues(typeof(PlayerState.Upgrade)).Cast<PlayerState.Upgrade>().First(u => !Scene.PlayerState.HasUpgrade(u));
                        var blueprint = SRSingleton<GameContext>.Instance.LookupDirector.GadgetDefinitions.Select(g => g.id).OrderBy(g => g).First(g => !Scene.GadgetDirector.HasBlueprint(g));
                        var door = Scene.GameModel.AllDoors().OrderBy(d => d.Key, StringComparer.Ordinal).First(d => d.Value.state == AccessDoor.State.LOCKED);
                        var plot = Scene.GameModel.AllLandPlots().OrderBy(p => p.Key, StringComparer.Ordinal).First(p => p.Value.typeId == LandPlot.Id.EMPTY);
                        Pay(); Scene.PlayerState.AddUpgrade(upgrade, true);
                        Pay(); Scene.GadgetDirector.AddBlueprint(blueprint);
                        Pay(); Scene.ProgressDirector.AddProgress(ProgressDirector.ProgressType.CORPORATE_PARTNER);
                        Pay(); door.Value.gameObj.GetComponent<AccessDoor>().CurrState = AccessDoor.State.OPEN;
                        Pay(); plot.Value.gameObj.GetComponent<LandPlotLocation>().Replace(plot.Value.gameObj.GetComponentInChildren<LandPlot>(true), SRSingleton<GameContext>.Instance.LookupDirector.GetPlotPrefab((LandPlot.Id)Enum.Parse(typeof(LandPlot.Id), a[1])));
                        s_Bought = () => $"{upgrade}={Scene.PlayerState.HasUpgrade(upgrade)} {blueprint}={Scene.GadgetDirector.HasBlueprint(blueprint)} partner={Scene.ProgressDirector.GetProgress(ProgressDirector.ProgressType.CORPORATE_PARTNER)} {door.Key}={Scene.GameModel.AllDoors()[door.Key].state} {plot.Key}={Scene.GameModel.AllLandPlots()[plot.Key].typeId}";
                        return true;
                    }
                case "bought": // what this game last bought, as it is now
                    Out("bought " + s_Bought());
                    return true;
                case "slots": // slots PLOT: what its storages hold
                    Out($"slots {a[1]} " + string.Join(" | ", Plot(a[1]).GetComponentsInChildren<SiloStorage>(true).Select(s => Slots(s.GetRelevantAmmo()))));
                    return true;
                case "put": // put TYPE PLOT SLOT: shoot a new item into the slot's opening
                    {
                        var catcher = Catcher(a[2], a[3]);
                        var item = SRBehaviour.InstantiateActor(SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Id(a[1])), catcher.region != null ? catcher.region.setId : Scene.GameModel.player.currRegionSetId, catcher.transform.position + catcher.transform.forward * 2f, Quaternion.identity);
                        catcher.OnTriggerEnter(item.GetComponent<Collider>());
                        Out("put " + string.Join(" ", a.Skip(1)));
                        return true;
                    }
                case "take": // take PLOT SLOT: hold the vac in front of the slot's opening for a moment
                    TakeFrom(Catcher(a[1], a[2]));
                    Out("take " + string.Join(" ", a.Skip(1)));
                    return true;
                case "plant": // plant TYPE PLOT: shoot a seed crop into the garden's opening
                    {
                        var catcher = Plot(a[2]).GetComponentInChildren<GardenCatcher>(true);
                        var item = SRBehaviour.InstantiateActor(SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Id(a[1])), Scene.GameModel.player.currRegionSetId, catcher.transform.position + Vector3.up * 5f, Quaternion.identity);
                        catcher.OnTriggerEnter(item.GetComponent<Collider>());
                        Out("plant " + string.Join(" ", a.Skip(1)));
                        return true;
                    }
                case "uproot": // uproot PLOT: clear the garden, as its button does
                    Plot(a[1]).GetComponentInChildren<LandPlot>().DestroyAttached();
                    return true;
                case "water": // water PLOT|PATCH: a splash of water on it
                    Spawner(a[1]).AddLiquid(Identifiable.Id.WATER_LIQUID, 1f);
                    return true;
                case "sprout": // sprout PLOT|PATCH: its next crops are due now, and not ripe right away as the first ones in a new game are
                    Spawner(a[1]).model.nextSpawnTime = Scene.TimeDirector.WorldTime();
                    Spawner(a[1]).model.nextSpawnRipens = false;
                    return true;
                case "garden": // garden PLOT|PATCH: what grows there, whether it is watered, and each crop's joint, network ID and state
                    {
                        var spawner = Spawner(a[1]);
                        Out($"garden {a[1]} " + (spawner == null ? "nothing planted" : $"{spawner.GetPrimarySpawnId()} watered={spawner.IsWatered()} " + string.Join(" ", Crops(spawner).Select(c => $"{c.Key}={c.Value.ID}:{c.Value.ResourceCycle.model.state}").DefaultIfEmpty("no crops"))));
                        return true;
                    }
                case "patches": // patches [awake]: when each wild patch grows its next crops (game hours); awake: only those in the areas around this player
                    Out("patches " + string.Join(" ", Globals.SpawnResources.Values.Where(p => p.LandPlot == null && p.IsReady && (a.Length < 2 || p.gameObject.activeInHierarchy))
                        .OrderBy(p => p.ID).Select(p => $"{p.ID}={Num(Hours(p.SpawnResource.model.nextSpawnTime))}")));
                    return true;
                case "nextcrops": // nextcrops PLOT|PATCH: when it grows its next crops, and when the state of each crop there ends (game hours)
                    Out($"nextcrops {a[1]} {Num(Hours(Spawner(a[1]).model.nextSpawnTime))} " + string.Join(" ", Crops(Spawner(a[1])).Select(c => $"{c.Key}={Num(Hours(c.Value.ResourceCycle.model.progressTime))}")));
                    return true;
                case "undrone": // undrone SITE: take the drone's gadget down, as its button does
                    Scene.GameModel.AllGadgetSites()[a[1]].transform.GetComponent<GadgetSite>().DestroyAttached();
                    return true;
                case "cargo": // cargo: what every drone carries, also those without a gadget
                    Out("cargo " + string.Join(" | ", Resources.FindObjectsOfTypeAll<Drone>().Where(d => d.gameObject.scene.IsValid() && d.ammo != null).Select(d => (d.GetComponentInParent<DroneGadget>() == null ? "loose " : "") + Slots(d.ammo)).OrderBy(s => s).DefaultIfEmpty("no drones")));
                    return true;
                case "price": // price PLORT: what it sells for now
                    Out("price " + Scene.EconomyDirector.GetCurrValue(Id(a[1])));
                    return true;
                case "lemontree": // lemontree [now]: the nearest wild phase lemon tree and how many lemons hang on it; now: its next ones are due, and ripe
                    if (a.Length > 1)
                    {
                        LemonTree.model.nextSpawnTime = Scene.TimeDirector.WorldTime();
                        LemonTree.model.nextSpawnRipens = true;
                    }
                    Out($"lemontree {LemonTree.transform.position} lemons={LemonTree.SpawnJoints.Count(j => j.connectedBody != null)}");
                    return true;
                case "phase": // phase TYPE: a new fruit touches a ripe lemon on that tree
                    SRBehaviour.InstantiateActor(SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Id(a[1])), Scene.GameModel.player.currRegionSetId, LemonTree.PickRipeResourceJoint().transform.position, Quaternion.identity);
                    Out("phase " + a[1]);
                    return true;
                case "index": // index: how well the cells list the actors, for slimes looking for food, drones and the limit on slimes in a cell. wrong: not listed where they are, or listed where they aren't
                    {
                        var cells = CellDirector.allCellDirectors.ToDictionary(c => c, c => c.identifiableIndex.GetAllRegistered().ToList());
                        int wrong = cells.Sum(c => c.Value.Count(e => e.GameObject != null && !e.GameObject.GetComponent<RegionMember>().regions.Any(r => r.cellDir == c.Key))) +
                            Globals.Actors.Values.Where(x => x != null).Select(x => x.GetComponent<Identifiable>()).Where(i => i.model != null)
                            .Sum(i => i.member.regions.Count(r => !r.cellDir.identifiableIndex.IsRegistered(i.id, i.gameObject, i.model)));
                        Out($"index twice={cells.Values.Sum(c => c.Count - c.Distinct().Count())} destroyed={cells.Values.Sum(c => c.Count(e => e.GameObject == null))} wrong={wrong}");
                        return true;
                    }
                case "carry": // carry TYPE X Y Z: the one this game simulates is there now, as after walking there with it in front of the vacpack
                    Globals.Actors.Values.First(x => x != null && x.isActiveAndEnabled && x.IsLocal && x.Ident == (ushort)Id(a[1])).transform.position = new Vector3(float.Parse(a[2], CultureInfo.InvariantCulture), float.Parse(a[3], CultureInfo.InvariantCulture), float.Parse(a[4], CultureInfo.InvariantCulture));
                    return true;
                case "sky": // sky HOURS: move the clock forward
                    Scene.TimeDirector.FastForwardTo(Scene.TimeDirector.WorldTime() + double.Parse(a[1], CultureInfo.InvariantCulture) * 3600);
                    return true;
                case "die": // die HOURS: wait for this long after dying, as in a game mode that skips some hours
                    Scene.Player.GetComponent<LockOnDeath>().LockUntil(Scene.TimeDirector.WorldTime() + double.Parse(a[1], CultureInfo.InvariantCulture) * 3600, 5f);
                    return true;
                case "clock": // clock: the time in the game's hours, whether it skips ahead, and whether the player still waits after dying or sleeping
                    {
                        var death = Scene.Player.GetComponent<LockOnDeath>();
                        Out($"clock {(Scene.TimeDirector.WorldTime() / 3600).ToString("0.00", CultureInfo.InvariantCulture)} skipping={Scene.TimeDirector.IsFastForwarding()} waiting={death.locked} sound={death.timePassingInstance.Active}");
                        return true;
                    }
                case "breakfx": // breakfx ACTOR|TYPE: its destroy effect throws, as a missing effect does
                    Actor(a[1]).gameObject.AddComponent<BreakOnImpact>();
                    return true;
                default:
                    return false;
            }
        }

        private static IEnumerable<KeyValuePair<int, NetworkActor>> Crops(SpawnResource spawner) =>
            spawner.SpawnJoints.Select((j, i) => new KeyValuePair<int, NetworkActor>(i, j.connectedBody == null ? null : j.connectedBody.GetComponent<NetworkActor>())).Where(c => c.Value != null);

        private static IEnumerator At(double when, Action act)
        {
            while (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0 < when) yield return null;
            try { act(); }
            catch (Exception e) { Out("command failed: " + e); }
        }

        private static IEnumerator Grab(NetworkActor item, string what)
        {
            if (item == null) { Out("grab " + what + " nothing there"); yield break; }
            var vac = Scene.Player.GetComponentInChildren<WeaponVacuum>();
            var vacuumable = item.GetComponent<Vacuumable>();
            var type = (Identifiable.Id)item.Ident;
            int id = item.ID, had = Scene.PlayerState.Ammo.GetCount(type);
            for (float end = Time.time + 8f; vacuumable != null && Time.time < end;) // the vac lets go of an item it can't take for a second
            {
                if (!vacuumable.isCaptive() && vacuumable.canCapture()) vac.ForceJoint(vacuumable);
                if (vacuumable.isCaptive()) yield return vac.StartCoroutine(vac.StartConsuming(vacuumable, type));
                yield return null;
            }
            Out($"grab {what} #{id} " + (vacuumable != null ? "still there" : Scene.PlayerState.Ammo.GetCount(type) > had ? "got it" : "someone else got it"));
        }

        private static FabricateGadgetUI Fabricator()
        {
            var open = UnityEngine.Object.FindObjectOfType<FabricateGadgetUI>();
            return open != null ? open : UnityEngine.Object.Instantiate(Resources.FindObjectsOfTypeAll<FabricateGadgetUI>().First(ui => !ui.gameObject.scene.IsValid()));
        }
    }
}
#endif
