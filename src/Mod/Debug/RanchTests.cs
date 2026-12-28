#if DEBUG
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Networking;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test commands of tests/ranch.sh, run through AutoTest: what only shows after a while, or once one of the players was away.
    /// Each does what the game does then, or shows what this game believes.
    /// </summary>
    internal static class RanchTests
    {
        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;

        private static void Out(string msg) => AutoTest.Out(msg);

        private static Identifiable.Id Id(string s) => (Identifiable.Id)Enum.Parse(typeof(Identifiable.Id), s, true);

        private static GameObject Plot(string id) => Scene.GameModel.AllLandPlots()[id].gameObj;

        /// <summary>Those that are awake in this game, the nearest first.</summary>
        private static IEnumerable<NetworkActor> Awake(Func<Identifiable.Id, bool> kind) => Globals.Actors.Values.Where(x => x != null && x.isActiveAndEnabled && kind((Identifiable.Id)x.Ident))
            .OrderBy(x => (x.transform.position - Scene.Player.transform.position).sqrMagnitude);

        public static bool Run(string[] a)
        {
            switch (a[0].ToLower())
            {
                case "throw": // throw TYPE TARGET: shoot a new item at the nearest one of that type from above it, as the vacpack does, the host and a guest from two sides
                    {
                        var target = Awake(i => i == Id(a[2])).First().transform.position;
                        var from = target + Vector3.up * 1.5f + (Globals.IsServer ? Vector3.right : Vector3.back);
                        var item = SRBehaviour.InstantiateActor(SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Id(a[1])), Scene.GameModel.player.currRegionSetId, from, Quaternion.identity);
                        item.GetComponent<Rigidbody>().velocity = (target - from).normalized * 25f;
                        item.GetComponent<Vacuumable>().Launch(Vacuumable.LaunchSource.PLAYER);
                        Out($"throw {a[1]} {a[2]}");
                        return true;
                    }
                case "runs": // runs: whether a gold or lucky slime here runs away, or is gone, as they are once something is in their way
                    {
                        var flee = UnityEngine.Object.FindObjectsOfType<GoldSlimeFlee>().Select(f => f.IsFleeing()).Concat(UnityEngine.Object.FindObjectsOfType<LuckySlimeFlee>()
                            .Select(f => f.fleeTriggeredDisappearTime.HasValue || f.fleeProximityDisappearTime.HasValue)).ToList();
                        Out("runs " + (flee.Count == 0 ? "gone" : flee.Contains(true).ToString()));
                        return true;
                    }
                case "calm": // calm TYPE: these slimes stay where they are put, and don't hop about
                    foreach (var actor in Globals.Actors.Values.Where(x => x != null && (Identifiable.Id)x.Ident == Id(a[1])).ToList()) actor.GetComponent<SlimeSubbehaviourPlexer>().enabled = false;
                    return true;
                case "tidy": // tidy TYPE|slimes...: all of them are gone
                    foreach (var x in Globals.Actors.Values.Where(x => x != null && a.Skip(1).Any(i => i == "slimes" ? Identifiable.IsSlime((Identifiable.Id)x.Ident) : x.Ident == (ushort)Id(i))).ToList()) Destroyer.DestroyActor(x.gameObject, "tidy");
                    return true;
                case "visit": // visit TYPE: stand next to the nearest one
                    Scene.Player.transform.position = Awake(i => i == Id(a[1])).First().transform.position + new Vector3(1f, 1f, 1f);
                    return true;
                case "rage": // rage TYPE: the nearest one is as hungry and as angry as it gets, and stays so until it eats
                    foreach (var emotion in Awake(i => i == Id(a[1])).First().SlimeEat.emotions.GetAll().Where(e => e.emotion != SlimeEmotions.Emotion.FEAR)) emotion.currVal = 1f;
                    return true;
                case "wild": // wild: how many slimes live here outside of the ranch, and what they are called
                    {
                        var ids = Awake(Identifiable.IsSlime).Where(x => !CellDirector.IsOnRanch(x.GetComponent<RegionMember>())).Select(x => x.ID).OrderBy(i => i).ToList();
                        Out($"wild {ids.Count} {string.Join(" ", ids)}");
                        return true;
                    }
                case "fed": // fed RADIUS [now]: how hungry the slimes this near are, on average, in hundredths; now: those this game simulates have just eaten
                    {
                        var near = Awake(Identifiable.IsSlime).Where(x => x.SlimeEat != null && (x.transform.position - Scene.Player.transform.position).magnitude < float.Parse(a[1], CultureInfo.InvariantCulture)).ToList();
                        if (a.Length > 2) near.Where(x => x.IsLocal).ToList().ForEach(x => x.SlimeEat.emotions.model.emotionHunger.currVal = 0f);
                        Out($"fed {a[1]} {Mathf.RoundToInt(100f * near.Average(x => x.SlimeEat.emotions.GetCurr(SlimeEmotions.Emotion.HUNGER)))}");
                        return true;
                    }
                case "bare": // bare: how many actors here the other games can't know about, for they have no network part
                    Out("bare " + Scene.GameModel.AllActors().Values.Count(x => x.transform != null && x.ident != Identifiable.Id.NONE && x.ident != Identifiable.Id.PLAYER && !Identifiable.SCENE_OBJECTS.Contains(x.ident) && x.transform.GetComponent<NetworkActor>() == null));
                    return true;
                case "setplot": // setplot PLOT TYPE: this kind of plot stands there now, as after buying it
                    {
                        var place = Plot(a[1]).GetComponent<LandPlotLocation>();
                        place.Replace(place.GetComponentInChildren<LandPlot>(), SRSingleton<GameContext>.Instance.LookupDirector.GetPlotPrefab((LandPlot.Id)Enum.Parse(typeof(LandPlot.Id), a[2], true)));
                        return true;
                    }
                case "standing": // standing PLOT: what stands there and how it is set, also while it is asleep
                    {
                        var plot = Scene.GameModel.AllLandPlots()[a[1]];
                        Out($"standing {string.Join("+", plot.gameObj.GetComponentsInChildren<LandPlot>(true).Select(p => $"{p.typeId}({p.GetAttachedCropId()})"))} model={plot.typeId} upgrades={string.Join(",", plot.upgrades.OrderBy(u => u))} speed={plot.feederCycleSpeed} slots={string.Join(",", plot.siloStorageIndices)} holds={string.Join("+", plot.gameObj.GetComponentsInChildren<SiloStorage>(true).SelectMany(s => s.LocalAmmo.Slots).Where(s => s != null && s.count > 0).Select(s => $"{s.id}x{s.count}"))}");
                        return true;
                    }
                case "twice": // twice: how many places of the ranch don't have exactly one plot
                    Out("twice " + Scene.GameModel.AllLandPlots().Values.Count(p => p.gameObj.GetComponentsInChildren<LandPlot>(true).Length != 1));
                    return true;
                case "ison": // ison PLOT: whether its part of the ranch is there, or switched off because this player is too far away
                    Out($"ison {Plot(a[1]).activeInHierarchy}");
                    return true;
                case "feederspeed": // feederspeed PLOT: press the button on its feeder
                    Plot(a[1]).GetComponentInChildren<SlimeFeeder>(true).StepFeederSpeed();
                    return true;
                case "siloslot": // siloslot PLOT: press the first button on the silo
                    Plot(a[1]).GetComponentInChildren<SiloStorageActivator>(true).Activate();
                    return true;
                case "intopond": // intopond TYPE PLOT: put the nearest one into the pond on that plot
                    {
                        var item = Awake(i => i == Id(a[1])).First();
                        item.transform.position = Plot(a[2]).GetComponentInChildren<LiquidSource>().transform.position + Vector3.up * 0.5f;
                        item.GetComponent<Rigidbody>().velocity = Vector3.zero;
                        return true;
                    }
                case "feeder": // feeder PLOT [TYPE COUNT]: put these in, then show how much food it holds and how many feedings are due now
                    {
                        var feeder = Plot(a[1]).GetComponentInChildren<SlimeFeeder>(true);
                        for (int i = 0; a.Length > 3 && i < int.Parse(a[3]); i++) feeder.storage.MaybeAddIdentifiable(Id(a[2]));
                        Out($"feeder {a[1]} food={feeder.GetFoodCount()} due={feeder.model.remainingFeedOperations}");
                        return true;
                    }
                case "collected": // collected PLOT TYPE [COUNT]: put this many in the plort collector, then show how many of them it holds
                    {
                        var storage = Plot(a[1]).GetComponentInChildren<PlortCollector>(true).storage;
                        for (int i = 0; a.Length > 3 && i < int.Parse(a[3]); i++) storage.MaybeAddIdentifiable(Id(a[2]));
                        Out($"collected {a[1]} {a[2]} {storage.GetRelevantAmmo().GetCount(Id(a[2]))}");
                        return true;
                    }
                case "known": // known PLOT: what the drones and the catch-up of a sleeping ranch know of the plot
                    Out($"known {a[1]} " + string.Join("+", Resources.FindObjectsOfTypeAll<DroneNetwork>().SelectMany(n => n.Plots).Where(p => p.plot.transform.parent == Plot(a[1]).transform)
                        .Select(p => $"{p.plot.typeId} feeders={p.feeders.Length} collectors={p.plortCollectors.Length} silos={p.silos.Length}")));
                    return true;
                default:
                    return false;
            }
        }
    }
}
#endif
