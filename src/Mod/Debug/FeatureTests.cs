#if DEBUG
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.Script.Util.Extensions;
using InControl;
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Persist;
using SRMultiplayer.Features;
using SRMultiplayer.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test builds only: AutoTest's commands for what the mod adds to the game, and for its keys.
    /// </summary>
    public static class FeatureTests
    {
        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        private static AutoSaveDirector Saves => SRSingleton<GameContext>.Instance.AutoSaveDirector;
        private static readonly Dictionary<HeldKey, PlayerAction> s_Held = new Dictionary<HeldKey, PlayerAction>();

        /// <summary>Runs the command and returns true, or returns false if it isn't one of these.</summary>
        public static bool Run(string[] a)
        {
            switch (a[0].ToLower())
            {
                case "hud": // the vacpack as the player has it: the slot in use, how many can be used, and what the HUD shows of each
                    {
                        var ammo = Scene.PlayerState.Ammo;
                        var ui = SRSingleton<AmmoSlotUI>.Instance;
                        AutoTest.Out($"hud at={ammo.GetSelectedAmmoIdx()} usable={ammo.GetUsableSlotCount()} max={ammo.GetSlotMaxCount(Identifiable.Id.PINK_SLIME, 0)} shown=" + string.Join(" ", ui.slots
                            .Where(s => s.anim.gameObject.activeInHierarchy)
                            .OrderBy(s => s.anim.transform.GetSiblingIndex())
                            .Select(s => $"{s.keyBinding.GetComponentInChildren<TMP_Text>(true).text}:{(s.icon.enabled ? s.label.text.Replace(' ', '_') : "-")}:{s.bar.currValue}/{s.bar.maxValue}")));
                        break;
                    }
                case "stow": // stow ID COUNT: suck this many up; prints how many went in
                    {
                        var id = (Identifiable.Id)System.Enum.Parse(typeof(Identifiable.Id), a[1]);
                        AutoTest.Out($"stow {a[1]} {Enumerable.Range(0, int.Parse(a[2])).Count(i => Scene.PlayerState.Ammo.MaybeAddToSlot(id, null))}");
                        break;
                    }
                case "emptyvac":
                    Scene.PlayerState.Ammo.Clear();
                    break;
                case "savedslots": // the vacpack in the newest file of this world, in the order it has there
                    {
                        string newest = Directory.GetFiles(((FileStorageProvider)Saves.StorageProvider).SavePath(), Saves.SavedGame.GetName() + "_*.sav").OrderBy(File.GetLastWriteTimeUtc).Last();
                        var game = new GameV12();
                        using (var file = File.OpenRead(newest)) game.Load(file);
                        AutoTest.Out("savedslots " + string.Join(" ", game.player.ammo[PlayerState.AmmoMode.DEFAULT].Select(s => s.count == 0 ? "-" : $"{s.id}x{s.count}")));
                        break;
                    }
                case "labstate": // what the terminal in Viktor's lab says to this player
                    AutoTest.Out($"labstate {SRSingleton<GlitchRegionHelper_Viktor>.Instance.activator.GetLinkState()}");
                    break;
                case "build": // build TYPE CELL [UPGRADE...]: on the first empty plot of this part of the ranch, as buying it there does; prints the plot's ID and place
                    {
                        var spot = Scene.GameModel.AllLandPlots().OrderBy(p => p.Key, System.StringComparer.Ordinal)
                            .FirstOrDefault(p => p.Value.typeId == LandPlot.Id.EMPTY && p.Value.gameObj.GetComponentInParent<CellDirector>(true)?.name == a[2]).Value;
                        var location = spot.gameObj.GetComponent<LandPlotLocation>();
                        location.Replace(spot.gameObj.GetComponentInChildren<LandPlot>(true), SRSingleton<GameContext>.Instance.LookupDirector.GetPlotPrefab((LandPlot.Id)System.Enum.Parse(typeof(LandPlot.Id), a[1])));
                        foreach (string upgrade in a.Skip(3)) location.GetComponentInChildren<LandPlot>(true).AddUpgrade((LandPlot.Upgrade)System.Enum.Parse(typeof(LandPlot.Upgrade), upgrade));
                        var place = location.transform.position;
                        AutoTest.Out(System.FormattableString.Invariant($"build {location.id} {place.x:0.0} {place.y:0.0} {place.z:0.0}"));
                        break;
                    }
                case "stock": // stock PLOT ID: put one in the silo, which may be in an area that sleeps, as a drone does
                    Scene.GameModel.AllLandPlots()[a[1]].gameObj.GetComponentInChildren<SiloStorage>(true).MaybeAddIdentifiable((Identifiable.Id)System.Enum.Parse(typeof(Identifiable.Id), a[2]));
                    break;
                case "storage": // what the storage overview shows
                    AutoTest.Out("storage " + (StorageScreen.Current == null ? "closed" : StorageScreen.Current.ForTests()));
                    break;
                case "aim": // aim TYPE|off: keep looking at the nearest actor of this type
                    s_Aim = a[1] == "off" ? null : Nearest(a[1]).transform;
                    if (s_Aim != null) Scene.StartCoroutine(Aim(s_Aim));
                    break;
                case "target": // what the HUD says about what the player looks at
                    {
                        var ui = SRSingleton<TargetingUI>.Instance;
                        var at = Scene.PlayerState.Targeting;
                        AutoTest.Out("target " + (ui.nameText.enabled ? ui.nameText.text + " | " + ui.infoText.text.Replace("\n", " | ") : "none, but it looks at " + (at != null ? at.transform.root.name + "/" + at.name : "nothing")));
                        break;
                    }
                case "corral": // corral CELL [n]: the n-th corral of this part of the ranch: its plot's ID, the middle of its floor and how many slimes live in it
                    {
                        var corral = CorralRegion.allCorrals.Where(c => c.GetComponentInParent<CellDirector>(true)?.name == a[1]).OrderBy(c => c.GetComponentInParent<LandPlotLocation>(true).id, System.StringComparer.Ordinal).ElementAt(a.Length > 2 ? int.Parse(a[2]) : 0);
                        var floor = corral.transform.TransformPoint(0, -0.5f, 0);
                        AutoTest.Out(System.FormattableString.Invariant($"corral {corral.GetComponentInParent<LandPlotLocation>(true).id} {floor.x:0.0} {floor.y:0.0} {floor.z:0.0} home to {RanchAlerts.LivingIn(corral.GetComponentInParent<LandPlot>(true))}"));
                        break;
                    }
                case "carry": // carry ACTOR_ID|TYPE x y z: move this actor, or the nearest of the type, there at once if this game owns it
                    {
                        var actor = int.TryParse(a[1], out int number) ? Globals.Actors[number] : Nearest(a[1]);
                        AutoTest.Out($"carry {(actor.IsLocal ? "done" : "not ours")}");
                        if (actor.IsLocal) actor.transform.position = new Vector3(Number(a[2]), Number(a[3]), Number(a[4]));
                        break;
                    }
                case "holding": // what this player's vacpack holds in front of it
                    AutoTest.Out($"holding {Scene.Player.GetComponentInChildren<WeaponVacuum>().HeldIdent()}");
                    break;
                case "helper": // helper [ORDER [WHERE|- [COUNT [TYPE]]]]: ask the AI player for this; prints what is known of it: state, order, what it's doing
                    if (a.Length > 1) Ai.AiStatus.Ask((Ai.Order)System.Enum.Parse(typeof(Ai.Order), a[1]), a.Length > 2 && a[2] != "-" ? a[2] : "",
                        a.Length > 4 ? (Identifiable.Id)System.Enum.Parse(typeof(Identifiable.Id), a[4]) : Identifiable.Id.NONE, a.Length > 3 ? int.Parse(a[3]) : 0);
                    AutoTest.Out($"helper {Ai.AiStatus.State} {Ai.AiStatus.Order} {(Ai.AiStatus.Doing.Length > 0 ? Ai.AiStatus.Doing : "-")}");
                    break;
                case "aimenu": // whether the AI player's menu is open, whether time stands still, which keys count, and what is selected
                    AutoTest.Out($"aimenu {(Ai.AiScreen.Current != null ? "open" : "closed")} time={Time.timeScale} keys={(SRInput.Actions.Enabled ? "playing" : SRInput.PauseActions.Enabled ? "menu" : "none")} selected={(EventSystem.current?.currentSelectedGameObject == null ? "nothing" : EventSystem.current.currentSelectedGameObject.name)}");
                    break;
                case "onplot": // onplot PLOT TYPE: how many of these are on this plot
                    AutoTest.Out($"onplot {Ai.Ranch.On(Scene.GameModel.AllLandPlots()[a[1]].gameObj.GetComponentInChildren<LandPlot>(true)).Count(x => ((Identifiable.Id)x.Ident).ToString() == a[2])}");
                    break;
                case "incorral": // incorral TYPE: how many of these are in a corral, whichever
                    AutoTest.Out($"incorral {Globals.Actors.Values.Count(x => x != null && ((Identifiable.Id)x.Ident).ToString() == a[1] && Ai.Ranch.IsInCorral(x.transform.position))}");
                    break;
                case "wilds": // what the AI player knows of the wild
                    foreach (var area in Ai.Wild.Areas)
                    {
                        foreach (var part in Ai.Wild.PartsOf(area))
                        {
                            AutoTest.Out($"wilds {area} {part.name} {part.setId} at {part.transform.position} {(part.Hibernated ? "asleep" : "awake")} plants={part.GetComponentsInChildren<SpawnResource>(true).Length} slimes={part.GetComponentsInChildren<DirectedSlimeSpawner>(true).Length} animals={part.GetComponentsInChildren<DirectedAnimalSpawner>(true).Length} there={string.Join(",", Globals.Actors.Values.Where(x => x != null && Ai.Wild.IsIn(x, part)).GroupBy(x => (Identifiable.Id)x.Ident).Select(g => g.Key + "x" + g.Count()))}");
                        }
                    }
                    break;
                case "kinds": // what the AI player could bring
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    Ai.Wild.Kinds();
                    AutoTest.Out($"kinds in {clock.Elapsed.TotalMilliseconds:0} ms: " + string.Join(" ", Ai.Wild.Kinds().OrderBy(k => k)));
                    break;
                case "gordoshape": // each gordo: what it's made of
                    foreach (var gordo in Globals.Gordos.Values)
                    {
                        AutoTest.Out($"gordoshape {gordo.ID} {Identifiable.GetId(gordo.Gordo.gameObject)} {gordo.Gordo.GetEatenCount()}/{gordo.Gordo.GetTargetCount()} at {gordo.transform.position} in {gordo.GetComponentInParent<MonomiPark.SlimeRancher.Regions.Region>(true)?.name} " +
                            string.Join(" ", gordo.GetComponentsInChildren<Collider>(true).Select(c => $"{c.name}/{LayerMask.LayerToName(c.gameObject.layer)}{(c.isTrigger ? "/trigger" : "")}:{c.GetType().Name}:{c.bounds.size}{(c.GetComponent<GordoEatTrigger>() != null ? ":eats" : "")}")));
                    }
                    break;
                case "wander": // wander COUNT SEED: the AI player's game: walk to this many random places around here, one after the other
                    Ai.AiPlayer.Instance.BeginForTests(AiTests.Wander(int.Parse(a[1]), int.Parse(a[2])));
                    break;
                case "plotted": // what is on each plot that isn't empty: type, what is in its feeder, and each kind of thing with its states
                    foreach (var plot in Ai.Ranch.PlotsForTests().Select(p => p.plot))
                    {
                        AutoTest.Out($"plotted {Ai.Ranch.IdOf(plot)} {plot.typeId} [{string.Join(" ", Ai.Ranch.PlotsForTests().First(p => p.plot == plot).feeders.Select(f => f.id + "x" + f.count))}] trackers={Ai.Ranch.PlotsForTests().First(p => p.plot == plot).trackers.Length} " + string.Join(" ", Ai.Ranch.On(plot)
                            .GroupBy(x => $"{(Identifiable.Id)x.Ident}{(x.ResourceCycle == null ? "" : ":" + x.ResourceCycle.model.state)}").Select(g => $"{g.Key}x{g.Count()}")));
                    }
                    break;
                case "takeable": // takeable TYPE: each of them: whether the vacpack could take it, and if not why
                    foreach (var actor in Globals.Actors.Values.Where(x => x != null && ((Identifiable.Id)x.Ident).ToString() == a[1]))
                    {
                        var vac = actor.GetComponent<Vacuumable>();
                        var member = actor.GetComponent<MonomiPark.SlimeRancher.Regions.RegionMember>();
                        AutoTest.Out(System.FormattableString.Invariant($"takeable #{actor.ID} owner={(actor.IsLocal ? "L" : "R" + actor.Owner)} active={actor.gameObject.activeInHierarchy} used={actor.IsUsedUp} vac={vac.enabled} can={vac.canCapture()} captive={vac.isCaptive()} held={vac.isHeld()} hibernating={member.hibernating} regions={string.Join(",", member.regions.Select(r => r.name))} at {actor.transform.position}"));
                    }
                    break;
                case "opengate": // opengate PROGRESS: every gate that counts for it, UNLOCK_LAB for example
                    var goal = (ProgressDirector.ProgressType)System.Enum.Parse(typeof(ProgressDirector.ProgressType), a[1]);
                    foreach (var gate in Scene.GameModel.AllDoors().Values.Where(d => d.progress.Contains(goal)).ToList()) gate.gameObj.GetComponent<AccessDoor>().CurrState = AccessDoor.State.OPEN;
                    AutoTest.Out($"opengate {Scene.ProgressDirector.GetProgress(goal)}");
                    break;
                case "barred": // barred AREA...: how many of the plants and the places where slimes and animals turn up are behind a closed gate there, of how many
                    AutoTest.Out("barred " + string.Join(" ", a.Skip(1).Select(area =>
                    {
                        var parts = Ai.Wild.PartsOf((ZoneDirector.Zone)System.Enum.Parse(typeof(ZoneDirector.Zone), area));
                        int Count<T>() where T : Component => parts.Sum(part => part.GetComponentsInChildren<T>(true).Length);
                        int Open<T>() where T : Component => parts.Sum(part => Ai.Wild.In<T>(part).Count());
                        int all = Count<SpawnResource>() + Count<DirectedActorSpawner>();
                        return $"{area}={all - Open<SpawnResource>() - Open<DirectedActorSpawner>()}/{all}";
                    })));
                    break;
                case "visited": // open all gates to the wild, and have a player been everywhere there
                    foreach (var x in Scene.GameModel.AllSwitches().Values.Where(x => x.state == SwitchHandler.State.UP).ToList()) x.gameObj.GetComponent<WorldStateMasterSwitch>().Activate();
                    foreach (var gate in Scene.GameModel.AllDoors().Values.ToList()) gate.gameObj.GetComponent<AccessDoor>().CurrState = AccessDoor.State.OPEN;
                    foreach (var zone in new[] { "QUARRY", "MOSS", "DESERT", "RUINS", "WILDS" })
                    {
                        Scene.ProgressDirector.AddProgress((ProgressDirector.ProgressType)System.Enum.Parse(typeof(ProgressDirector.ProgressType), "UNLOCK_" + zone));
                        Scene.PediaDirector.Unlock((PediaDirector.Id)System.Enum.Parse(typeof(PediaDirector.Id), zone));
                    }
                    AutoTest.Out($"visited {string.Join(" ", Ai.Wild.Areas)}");
                    break;
                case "crop": // crop TYPE: the nearest one: whose it is, its state, and what holds it
                    {
                        var crop = Nearest(a[1]);
                        var cycle = crop.ResourceCycle;
                        var body = crop.GetComponent<Rigidbody>();
                        var vac = crop.GetComponent<Vacuumable>();
                        AutoTest.Out(System.FormattableString.Invariant($"crop #{crop.ID} owner={(crop.IsLocal ? "L" : "R" + crop.Owner)} {cycle.model.state} joint={cycle.joint != null} kinematic={body.isKinematic} pending={vac.Pending} vac={vac.enabled} cycle={cycle.enabled} at {crop.transform.position} asleep={!crop.gameObject.activeInHierarchy}"));
                        break;
                    }
                case "ripen": // everything that grows in this game's own regions is ripe
                    foreach (var actor in Globals.Actors.Values.Where(x => x != null && x.IsLocal && x.ResourceCycle != null).ToList()) actor.ResourceCycle.ImmediatelyRipen(0);
                    break;
                case "grow": // grow TYPE: every plant here that bears this and has none does now, and it is ripe
                    foreach (var plant in Object.FindObjectsOfType<SpawnResource>().Where(x => x.model != null && x.ObjectsToSpawn.Any(kind => Identifiable.GetId(kind).ToString() == a[1]) && x.SpawnJoints.All(joint => joint.connectedBody == null)))
                    {
                        plant.model.nextSpawnTime = Scene.TimeDirector.WorldTime();
                        plant.model.nextSpawnRipens = true;
                    }
                    break;
                case "starve": // starve TYPE: all of these slimes that this game owns are hungry
                    foreach (var actor in Globals.Actors.Values.Where(x => x != null && x.IsLocal && ((Identifiable.Id)x.Ident).ToString() == a[1]).ToList()) actor.GetComponent<SlimeEmotions>().Adjust(SlimeEmotions.Emotion.HUNGER, 1);
                    break;
                case "probe": // the AI player's game: where it could step from here
                    foreach (string line in Ai.Paths.ProbeForTests(Ai.Body.Position)) AutoTest.Out("probe " + line);
                    break;
                case "jump": // the AI player's game: jump once; how high it got
                    Ai.AiPlayer.Instance.BeginForTests(AiTests.Jump());
                    break;
                case "alert": // the ranch alert on the screen
                    {
                        var popup = Object.FindObjectOfType<RanchAlertPopup>();
                        AutoTest.Out("alert " + (popup == null ? "none" : string.Join(" | ", popup.GetComponentsInChildren<TMP_Text>().Select(t => t.text))));
                        break;
                    }
                case "drain": // drain SITE_ID: this drone's battery runs out in a minute of the game's time, a second or so
                    ((DroneModel)Scene.GameModel.AllGadgetSites()[a[1]].attached).batteryDepleteTime = Scene.TimeDirector.WorldTime() + 60;
                    break;
                case "pins": // the pins on the map: ID:player@x,y
                    AutoTest.Out("pins " + string.Join(" ", MapPins.All.OrderBy(p => p.Key).Select(p => System.FormattableString.Invariant($"{p.Key}:{p.Value.Player}@{p.Value.X:0},{p.Value.Y:0}"))));
                    break;
                case "shownpins": // those that the open map shows
                    AutoTest.Out("shownpins " + (PinsView.isActiveAndEnabled ? PinsView.ForTests() : "closed"));
                    break;
                case "point": // point X Y: the mouse is here, in hundredths of the screen from its lower left corner
                    MapPinsView.TestPointer = new Vector2(Number(a[1]) / 100 * Screen.width, Number(a[2]) / 100 * Screen.height);
                    break;
                case "clickpin": // clickpin ID: click on it on the map
                    AutoTest.Out($"clickpin {(PinsView.Click(int.Parse(a[1])) ? "done" : "covered")}");
                    break;
                case "mapbuttons": // the teleport buttons on the open map, and those that can't be pressed
                    AutoTest.Out("mapbuttons " + (TeleportButtons.isActiveAndEnabled ? TeleportButtons.ForTests() : "closed"));
                    break;
                case "clickteleport": // clickteleport NUMBER: click on this one of them
                    AutoTest.Out($"clickteleport {(TeleportButtons.Click(int.Parse(a[1])) ? "done" : "covered")}");
                    break;
                case "teleport": // what the player sees of a teleport
                    AutoTest.Out($"teleport {Teleport.Instance.ForTests()}");
                    break;
                case "pings": // the marks on the screen: player, name, distance
                    AutoTest.Out("pings " + Pings.Instance.ForTests());
                    break;
                case "liquid": // whether the game takes the player for being under water
                    AutoTest.Out($"liquid water={Scene.AmbianceDirector.waterCount} sea={Scene.AmbianceDirector.seaCount} under={Scene.Player.GetComponentInChildren<vp_FPPlayerEventHandler>().Underwater.Active}");
                    break;
                case "vacuums": // vacuums NAME: whether this other player seems to be vacuuming
                    {
                        var other = Globals.Players.Values.First(p => p.Username == a[1]);
                        AutoTest.Out($"vacuums heard={other.VacHeardForTests} seen={other.VacFX.activeSelf}");
                        break;
                    }
                case "behind": // behind NAME: how many hundredths of a second behind its newest pose this other player is drawn
                    AutoTest.Out($"behind {Globals.Players.Values.First(p => p.Username == a[1]).BehindForTests * 100:0}");
                    break;
                case "chatstate":
                    AutoTest.Out("chatstate " + ChatUI.Instance.ForTests());
                    break;
                case "tutorials": // tutorials [ID]: show this one if it's time for it; prints how many are done in this world and whether one is on the screen
                    if (a.Length > 1) Scene.TutorialDirector.MaybeShowPopup((TutorialDirector.Id)System.Enum.Parse(typeof(TutorialDirector.Id), a[1]));
                    AutoTest.Out($"tutorials {Scene.TutorialDirector.tutModel.completedIds.Count} {(Scene.TutorialDirector.currPopup == null ? "none" : "one")} on the screen");
                    break;
                case "view": // view [PITCH YAW]: look this way; prints which way the player looks
                    {
                        var camera = Scene.Player.GetComponentInChildren<vp_FPCamera>();
                        if (a.Length > 1) camera.SetRotation(new Vector2(Number(a[1]), Number(a[2])));
                        AutoTest.Out($"view {camera.Angle.x:0} {Mathf.Repeat(camera.Angle.y, 360):0}");
                        break;
                    }
                case "hold": // hold ACTION: press its key, a made-up one that takes the same way as a real one
                    {
                        var key = new HeldKey();
                        s_Held.Add(key, Action(a[1]));
                        s_Held[key].AddBinding(key);
                        break;
                    }
                case "release": // let go of all of them
                    foreach (var key in s_Held) key.Value.RemoveBinding(key.Key);
                    s_Held.Clear();
                    break;
                case "pad": // pad [BUTTON...]: hold these buttons of a made-up controller, and let go of all others
                    if (s_Pad == null) InputManager.AttachDevice(s_Pad = new Pad());
                    s_Pad.Held.Clear();
                    s_Pad.Held.UnionWith(a.Skip(1).Select(b => (InputControlType)System.Enum.Parse(typeof(InputControlType), b)));
                    break;
                case "tough": // so that no slime can kill this player while something else is tested
                    Scene.PlayerState.model.maxHealth = 1000000;
                    Scene.PlayerState.model.currHealth = 1000000;
                    break;
                case "hurt": // hurt COUNT: as a slime does; prints how much it was
                    {
                        float before = Scene.PlayerState.model.currHealth;
                        Scene.PlayerState.Damage(int.Parse(a[1]), null);
                        AutoTest.Out($"hurt {before - Scene.PlayerState.model.currHealth:0}");
                        break;
                    }
                case "kill": // the player dies, as falling into the sea does
                    DeathHandler.Kill(Scene.Player, DeathHandler.Source.UNDEFINED, null, "FeatureTests");
                    break;
                case "bind": // bind ACTION KEY|none: choose this key for it in the controls menu and close the menu
                    SRInput.AddOrReplaceBinding(Action(a[1]), new BindingV01() { action = a[1], primKey = (int)System.Enum.Parse(typeof(Key), a[2], true) });
                    Saves.SaveProfile();
                    AutoTest.Out("bind done");
                    break;
                case "choose": // choose ACTION BUTTON: in the controls menu, click on its controller button and press this one on the made-up controller
                    if (s_Pad == null) InputManager.AttachDevice(s_Pad = new Pad());
                    {
                        var menu = Object.Instantiate(SRSingleton<PauseMenu>.Instance.optionsUI).GetComponent<OptionsUI>();
                        menu.StartCoroutine(Choose(menu, Action(a[1]), (InputControlType)System.Enum.Parse(typeof(InputControlType), a[2])));
                        break;
                    }
                case "firstkeys": // load the player's keys as if they had never played with the mod
                    {
                        var bindings = new BindingsV05();
                        Saves.ProfileManager.PullBindings(bindings, SRInput.Actions.Actions);
                        bindings.bindings.RemoveAll(b => b.action.StartsWith("SlimesTogether"));
                        Saves.ProfileManager.PushBindings(bindings, SRSingleton<GameContext>.Instance.InputDirector);
                        break;
                    }
                case "controls": // every line of the controls menus: what it's for and its keys
                    {
                        var menu = Object.Instantiate(SRSingleton<PauseMenu>.Instance.optionsUI).GetComponent<OptionsUI>();
                        menu.StartCoroutine(PrintKeys(menu));
                        break;
                    }
                default:
                    return false;
            }
            return true;
        }

        private static PlayerAction Action(string name) => Controls.Find(name) ?? SRInput.GetAction(name);

        private static TeleportButtons TeleportButtons => SRSingleton<Map>.Instance.mapUI.GetComponent<TeleportButtons>();
        private static MapPinsView PinsView => SRSingleton<Map>.Instance.mapUI.GetComponent<MapPinsView>();

        private static NetworkActor Nearest(string type) => Globals.Actors.Values.Where(x => x != null && x.Ident == (ushort)(Identifiable.Id)System.Enum.Parse(typeof(Identifiable.Id), type))
            .OrderBy(x => (x.transform.position - Scene.Player.transform.position).sqrMagnitude).First();

        private static float Number(string text) => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        private static Transform s_Aim;

        private static System.Collections.IEnumerator Aim(Transform at)
        {
            var camera = Scene.Player.GetComponentInChildren<vp_FPCamera>();
            while (s_Aim == at && at != null)
            {
                var angles = Quaternion.LookRotation(at.position - camera.transform.position).eulerAngles;
                camera.SetRotation(new Vector2(angles.x, angles.y));
                yield return null;
            }
        }

        private static System.Collections.IEnumerator OpenControllerTab(OptionsUI menu)
        {
            yield return null;
            for (var part = menu.GetComponentInChildren<GamepadPanel>(true).transform; part != menu.transform; part = part.parent) part.gameObject.SetActive(true);
            yield return null;
            yield return null;
        }

        private static System.Collections.IEnumerator Choose(OptionsUI menu, PlayerAction action, InputControlType button)
        {
            yield return OpenControllerTab(menu);
            menu.GetComponentsInChildren<BindingLineUI>(true).First(l => l.action == action && l.leftBtnMode == SRInput.ButtonType.GAMEPAD).BindPrimary();
            yield return new WaitForSecondsRealtime(0.2f);
            s_Pad.Held.Add(button);
            yield return new WaitForSecondsRealtime(0.2f);
            s_Pad.Held.Clear();
            yield return new WaitForSecondsRealtime(0.2f);
            menu.Close();
            AutoTest.Out($"choose done, still waiting for a key: {TabByMenuKeys.disabledForBinding}");
        }

        private static System.Collections.IEnumerator PrintKeys(OptionsUI menu)
        {
            yield return OpenControllerTab(menu);
            foreach (var line in menu.GetComponentsInChildren<BindingLineUI>(true))
            {
                line.Refresh();
                AutoTest.Out($"control {(line.leftBtnMode == SRInput.ButtonType.GAMEPAD ? "pad" : "board")} {line.transform.Find("ActionText").GetComponent<TMP_Text>().text} = " +
                    string.Join(", ", new[] { line.leftBtn, line.rightBtn }.Where(b => b != null).Select(b => b.GetComponentInChildren<TMP_Text>(true).text)));
            }
            menu.Close();
            AutoTest.Out("controls done");
        }

        private static Pad s_Pad;

        private class Pad : InputDevice
        {
            public readonly HashSet<InputControlType> Held = new HashSet<InputControlType>();
            private static readonly InputControlType[] Buttons = {
                InputControlType.LeftStickUp, InputControlType.LeftStickDown, InputControlType.LeftStickLeft, InputControlType.LeftStickRight, InputControlType.RightStickUp, InputControlType.RightStickDown, InputControlType.RightStickLeft,
                InputControlType.RightStickRight, InputControlType.DPadUp, InputControlType.DPadDown, InputControlType.DPadLeft, InputControlType.DPadRight, InputControlType.Action1, InputControlType.Action2, InputControlType.Action3,
                InputControlType.Action4, InputControlType.LeftBumper, InputControlType.RightBumper, InputControlType.LeftTrigger, InputControlType.RightTrigger, InputControlType.Start, InputControlType.Back, InputControlType.Select };

            public Pad() : base("Test pad")
            {
                foreach (var button in Buttons) AddControl(button, button.ToString());
            }

            public override void Update(ulong updateTick, float deltaTime)
            {
                foreach (var button in Buttons) UpdateWithState(button, Held.Contains(button), updateTick, deltaTime);
            }
        }

        private class HeldKey : BindingSource
        {
            public override string Name => "Test";
            public override string DeviceName => "Test";
            public override InputDeviceClass DeviceClass => InputDeviceClass.Keyboard;
            public override InputDeviceStyle DeviceStyle => InputDeviceStyle.Unknown;
            public override BindingSourceType BindingSourceType => BindingSourceType.KeyBindingSource;
            public override float GetValue(InputDevice device) => 1f;
            public override bool GetState(InputDevice device) => true;
            public override bool Equals(BindingSource other) => ReferenceEquals(this, other);
            public override void Save(BinaryWriter writer) { }
            public override void Load(BinaryReader reader, ushort version) { }
        }
    }
}
#endif
