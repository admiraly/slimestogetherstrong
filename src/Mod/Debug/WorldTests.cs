#if DEBUG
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
    /// Test builds only: AutoTest's commands for the world and its progress (tests/world.sh).
    /// </summary>
    public static class WorldTests
    {
        private static readonly Identifiable.Id[] Crates = Enum.GetValues(typeof(Identifiable.Id)).Cast<Identifiable.Id>().Where(i => i.ToString().StartsWith("CRATE_")).ToArray();

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        private static LookupDirector Lookup => SRSingleton<GameContext>.Instance.LookupDirector;

        private static T Parse<T>(string s) => (T)Enum.Parse(typeof(T), s, true);
        private static Vector3 Point(string[] a, int i) => new Vector3(float.Parse(a[i]), float.Parse(a[i + 1]), float.Parse(a[i + 2]));
        private static IEnumerable<NetworkActor> Actors(params Identifiable.Id[] ids) => Globals.Actors.Values.Where(x => x != null && ids.Contains((Identifiable.Id)x.Ident));

        /// <summary>Runs the command and returns true, or returns false if it isn't one of these.</summary>
        public static bool Run(string[] a)
        {
            switch (a[0].ToLower())
            {
                case "stay": // stay REGIONSET x y z SECONDS: goto, held there until the ground has loaded
                    SRMP.Instance.StartCoroutine(Stay(a[1], Point(a, 2), float.Parse(a[5])));
                    break;
                case "evening": // the host moves everyone's clock on to 20:00
                    Scene.TimeDirector.worldModel.worldTime = Scene.TimeDirector.GetNextHour(20);
                    new PacketWorldTime() { Time = Scene.TimeDirector.worldModel.worldTime }.Send();
                    break;
                case "crates": // every crate there is
                    AutoTest.Out("crates " + string.Join(" ", Actors(Crates).Select(x => x.ID).OrderBy(id => id)));
                    break;

                case "freesites": // freesites COUNT: the nearest gadget sites with nothing on them
                    AutoTest.Out("freesites " + string.Join(" ", Globals.GadgetSites.Values.Where(s => !s.Site.HasAttached() && s.Region.Region.setId == RegionRegistry.RegionSetId.HOME)
                        .OrderBy(s => Vector3.Distance(s.transform.position, Scene.Player.transform.position)).Take(int.Parse(a[1])).Select(s => s.Site.id)));
                    break;
                case "onsite": // onsite SITE: the gadget the game knows of, and what stands there
                    {
                        var site = Globals.GadgetSites[a[1]].Site;
                        AutoTest.Out($"onsite {site.GetAttachedId()} standing={string.Join(",", site.GetComponentsInChildren<Gadget>(true).Select(g => g.id))}");
                        break;
                    }
                case "sitewindow": // sitewindow SITE [close]: opens the site's window if it isn't open; what its button says
                    {
                        var ui = UnityEngine.Object.FindObjectOfType<PlaceGadgetUI>();
                        if (ui == null)
                        {
                            Globals.GadgetSites[a[1]].Site.Activate();
                            ui = UnityEngine.Object.FindObjectOfType<PlaceGadgetUI>();
                        }
                        AutoTest.Out($"sitewindow {ui.purchaseUI.purchaseBtnText.text}");
                        if (a.Length > 2) ui.Close();
                        break;
                    }
                case "pickup": // pickup SITE: with the button in the site's window
                    {
                        Globals.GadgetSites[a[1]].Site.Activate();
                        var ui = UnityEngine.Object.FindObjectOfType<PlaceGadgetUI>();
                        ui.PickUp();
                        ui.Close();
                        break;
                    }
                case "drills": // drills SITE: how many the game counts, and whether one more may stand on this site
                    AutoTest.Out($"drills {Scene.GadgetDirector.GetPlacedCount(Lookup.GetGadgetDefinition(Gadget.Id.EXTRACTOR_DRILL_NOVICE).GetGadgetsToCountIds())} {(Scene.GadgetDirector.CanPlaceGadget(Globals.GadgetSites[a[1]].Site, Gadget.Id.EXTRACTOR_DRILL_NOVICE) ? "more" : "full")}");
                    break;
                case "fabricate": // fabricate GADGET COUNT: with the fabricator's window; the materials are free
                    SRMP.Instance.StartCoroutine(Fabricate(Parse<Gadget.Id>(a[1]), int.Parse(a[2])));
                    break;
                case "cracker": // cracker UPGRADE: how many gadgets were fabricated, and whether this treasure cracker is for sale
                    AutoTest.Out($"cracker {Scene.AchievementsDirector.GetGameIntStat(AchievementsDirector.GameIntStat.FABRICATED_GADGETS)} {(Scene.PlayerState.CanGetUpgrade(Parse<PlayerState.Upgrade>(a[1])) ? "for sale" : "locked")}");
                    break;

                case "storm": // the host starts a firestorm, and the first fire comes at once
                    Scene.GameModel.world.nextFirestormTime = 0;
                    Scene.Player.GetComponent<FirestormActivator>().MaybeStartFirestorm();
                    Scene.GameModel.world.nextFirecolumnTime = Scene.TimeDirector.WorldTime();
                    break;
                case "fires": // fires: the storm's mode and which columns burn around this player
                    AutoTest.Out($"fires {Scene.GameModel.world.currFirestormMode} {string.Join(" ", UnityEngine.Object.FindObjectsOfType<FireColumn>().Where(c => c.IsFireActive()).Select(c => c.GetComponent<NetworkFireColumn>().ID).OrderBy(id => id))}");
                    break;
                case "throwfire": // throwfire COUNT: the first burning column throws this much; how many slimes were among it
                    {
                        int before = Actors(Identifiable.Id.FIRE_SLIME).Count();
                        var column = UnityEngine.Object.FindObjectsOfType<FireColumn>().Where(c => c.IsFireActive()).OrderBy(c => c.GetComponent<NetworkFireColumn>().ID).First();
                        for (int i = 0; i < int.Parse(a[1]); i++) column.SpawnFireball();
                        AutoTest.Out($"throwfire {Actors(Identifiable.Id.FIRE_SLIME).Count() - before}");
                        break;
                    }

                case "viktor": // viktor [put ITEM|take]: what Viktor's first storage holds; put: a new item is shot in; take: the vacpack takes one out
                    {
                        var catcher = Catcher(SiloCatcher.Type.VIKTOR_STORAGE, "cellVIKTOR_ViktorLab");
                        Use(catcher, a);
                        var storage = catcher.GetComponentsInParent<GlitchStorage>(true).First();
                        AutoTest.Out($"viktor {storage.selected} {storage.count}");
                        break;
                    }
                case "deco": // deco put ITEM|take: the same with the ranch's decorizer (switched on as if it had been unlocked)
                    {
                        var catcher = Catcher(SiloCatcher.Type.DECORIZER, "cellRanch_Home");
                        catcher.GetComponentsInParent<Transform>(true).First(t => t.name == "techDecorizer").gameObject.SetActive(true);
                        Use(catcher, a);
                        AutoTest.Out($"deco {catcher.storageDecorizer.selected} {catcher.storageDecorizer.GetCount()}");
                        break;
                    }

                case "portal": // portal ID...: whether the teleporter behind this puzzle works; with slots: the plorts they want touch them
                    foreach (var slot in a.Skip(1).Select(id => Scene.GameModel.AllSlots()[id].gameObj.GetComponent<PuzzleSlot>())) slot.OnTriggerEnter(Spawn(slot.catchId, slot.transform.position + Vector3.up * 5));
                    AutoTest.Out("portal " + (Resources.FindObjectsOfTypeAll<PuzzleTeleportLock>().First(p => p.gameObject.scene.IsValid() && p.name == "ruinPortalPlatform").teleporter.IsLinkActive() ? "open" : "shut"));
                    break;
                case "closedpod": // closedpod few|many: a closed treasure pod in the main world with at least three things in it, no plorts, which go bad: ID, place, what
                    var pod = Globals.TreasurePods.Values.Where(p => p.Pod.CurrState != TreasurePod.State.OPEN && p.Region.Region.setId == RegionRegistry.RegionSetId.HOME && p.Pod.spawnObjs != null && p.Pod.spawnObjs.Length > 2 && !p.Pod.spawnObjs.Any(o => Identifiable.IsPlort(Identifiable.GetId(o))))
                        .OrderBy(p => p.Pod.spawnObjs.Length * (a[1] == "many" ? -1 : 1)).ThenBy(p => p.Pod.id, StringComparer.Ordinal).First();
                    AutoTest.Out($"closedpod {pod.Pod.id} {pod.transform.position.x:0.0} {pod.transform.position.y:0.0} {pod.transform.position.z:0.0} {string.Join(",", pod.Pod.spawnObjs.Select(Identifiable.GetId))}");
                    break;
                case "funds": // the money the players have
                    AutoTest.Out($"funds {Scene.PlayerState.GetCurrency()}");
                    break;
                case "mode": // mode GAMEMODE: this game takes the world for one of this mode
                    Scene.GameModel.currGameMode = Parse<PlayerState.GameMode>(a[1]);
                    break;

                case "ambush": // ambush [ID [enter]]: the nearest one that can come now: ID, how many slimes, where; ID: it is due, for sure; enter: this player walks in
                    {
                        if (a.Length == 1)
                        {
                            var place = Triggers().Where(t => t.spawner.CanSpawnSomething() && t.spawner is DirectedSlimeSpawner).OrderBy(t => Vector3.Distance(t.transform.position, Scene.Player.transform.position)).First();
                            var at = place.spawner.transform.position;
                            AutoTest.Out($"ambush {Path(place)} {place.minSpawn} {place.maxSpawn} {at.x:0.0} {at.y:0.0} {at.z:0.0}");
                            break;
                        }
                        var trigger = Triggers().First(t => Path(t) == a[1]);
                        if (a.Length > 2)
                        {
                            trigger.OnTriggerEnter(Scene.Player.GetComponentsInChildren<Collider>().First(c => !c.isTrigger && c.GetComponentInParent<Identifiable>() != null));
                            break;
                        }
                        trigger.chanceOfTrigger = 1f;
                        trigger.model.nextTriggerTime = 0;
                        AutoTest.Out($"ambush runs={trigger.GetComponentInParent<NetworkRegion>().IsLocal}");
                        break;
                    }
                case "newslimes": // newslimes x y z: how many have appeared around this place since "watch"
                    AutoTest.Out($"newslimes {RewardTests.Appeared.Count(x => Identifiable.IsSlime(x.Key) && Vector3.Distance(x.Value, Point(a, 1)) < 15f)}");
                    break;
                default:
                    return false;
            }
            return true;
        }

        private static IEnumerable<SpawnerTrigger> Triggers() => Resources.FindObjectsOfTypeAll<SpawnerTrigger>().Where(t => t.gameObject.scene.IsValid() && t.spawner != null && t.model != null);

        private static string Path(SpawnerTrigger trigger) => trigger.gameObject.GetGameObjectPath().GetHashCode().ToString();

        private static SiloCatcher Catcher(SiloCatcher.Type type, string area) =>
            Resources.FindObjectsOfTypeAll<SiloCatcher>().Where(c => c.gameObject.scene.IsValid() && c.type == type && c.GetComponentsInParent<Region>(true).FirstOrDefault()?.name == area).OrderBy(c => c.transform.position.x).First();

        private static void Use(SiloCatcher catcher, string[] a)
        {
            if (a.Length < 2) return;

            if (!catcher.isActiveAndEnabled) throw new InvalidOperationException("It isn't loaded here.");
            if (a[1] == "put") catcher.OnTriggerEnter(Spawn(Parse<Identifiable.Id>(a[2]), catcher.transform.position + Vector3.up * 5));
            else ItemTests.TakeFrom(catcher);
        }

        private static Collider Spawn(Identifiable.Id id, Vector3 at) =>
            SRBehaviour.InstantiateActor(Lookup.GetPrefab(id), Scene.GameModel.player.currRegionSetId, at, Quaternion.identity).GetComponentsInChildren<Collider>().First(c => !c.isTrigger);

        private static IEnumerator Fabricate(Gadget.Id gadget, int count)
        {
            foreach (var cost in Lookup.GetGadgetDefinition(gadget).craftCosts) Scene.GadgetDirector.AddToRefinery(cost.id, Math.Min(900, cost.amount * count), true);
            var ui = UnityEngine.Object.Instantiate(Resources.FindObjectsOfTypeAll<FabricateGadgetUI>().First(x => !x.gameObject.scene.IsValid()).gameObject).GetComponent<FabricateGadgetUI>();
            for (int i = 0; i < count; i++)
            {
                yield return new WaitForSecondsRealtime(0.1f);
                ui.Fabricate(gadget);
            }
            yield return new WaitForSecondsRealtime(0.5f);
            ui.Close();
        }

        private static IEnumerator Stay(string set, Vector3 at, float seconds)
        {
            WorldProbe.GoTo(set, at);
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                Scene.Player.transform.position = at;
                yield return null;
            }
        }
    }
}
#endif
