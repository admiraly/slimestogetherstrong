#if DEBUG
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.Script.Util.Extensions;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Ai;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>Test builds only: measures the map of ways that the AI player follows over long distances (tests/ways.sh), and shows what it knows.</summary>
    internal static class RouteTests
    {
        private const float Apart = 12; // metres of way between the points of the map: Ways.SpotWithin
        private const float Reach = 36; // metres of way that a path between two points has at most
        private const float SameLeap = 1.5f, OtherLeap = 4; // metres: where a leap begins and ends that close to another, it goes wrong like that one, and only from there on it may go better
        private const int Repairs = 8, LeapsToEach = 3;
        private const float Detour = 1.15f; // a path is left out if the way over another point is hardly longer
        private const int Large = 300; // squares
        private const float JumpCosts = 10, FlightCosts = 80; // metres that it would rather walk
        private const float DetourOfJump = 80, DetourOfFlight = 200; // metres that a leap has to save
        private const float FromGate = 60; // metres
        private const float Spares = 3.5f; // metres around where players may build something

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;

        private sealed class Spot
        {
            public Vector3 Place;
            public bool IsEdge, IsTaken;
            public int Order, Stage, Patch = -1;
            public Spot Via;
            public readonly List<KeyValuePair<Spot, float>> Next = new List<KeyValuePair<Spot, float>>();
        }

        private const float InOneFrame = 6, AtExit = 6; // metres

        private static bool s_Travels; // the player of this game does what the AI player would
        private static Vector3? s_Was;
        private static RegionRegistry.RegionSetId s_WasIn;

        /// <summary>A test has just put the player somewhere.</summary>
        public static bool IsMoved { private get; set; }

        /// <summary>Every frame: says when the AI player got somewhere without walking there, and whether anyone could have: by a teleporter, home, or to a player.</summary>
        public static void Watch()
        {
            var player = (AiGame.Active || s_Travels) && Globals.GameLoaded ? Scene?.Player : null;
            if (player == null) { s_Was = null; return; }
            var now = player.transform.position;
            var set = Scene.PlayerState.model.currRegionSetId;
            float limit = Mathf.Max(InOneFrame, 40 * Time.deltaTime); // it falls fast, and a frame may take long
            if (s_Was != null && !IsMoved && (set != s_WasIn || Vector3.Distance(now, s_Was.Value) > limit))
            {
                var exits = All<TeleportDestination>().Select(x => new KeyValuePair<string, Vector3>("the teleporter " + x.teleportDestinationName, x.transform.position))
                    .Concat(new[] { new KeyValuePair<string, Vector3>("home", Scene.GetWakeUpDestination().transform.position) })
                    .Concat(Globals.Players.Values.Where(p => !p.IsLocal).Select(p => new KeyValuePair<string, Vector3>("a player", p.transform.position)))
                    .Where(x => Vector3.Distance(x.Value, now) < AtExit).OrderBy(x => Vector3.Distance(x.Value, now)).Select(x => x.Key).ToList();
                AutoTest.Out(FormattableString.Invariant($"through space from {s_Was.Value} {s_WasIn} to {now} {set}: {(exits.Count > 0 ? "by " + exits[0] : "BY NOTHING")}"));
            }
            IsMoved = false;
            s_Was = now;
            s_WasIn = set;
        }

        /// <summary>Runs the command and returns true, or returns false if it isn't one of these.</summary>
        public static bool Run(string[] a)
        {
            switch (a[0].ToLower())
            {
                case "teleporters": // every teleporter of the game: where it is and where it goes
                    foreach (var source in Resources.FindObjectsOfTypeAll<TeleportSource>().Where(x => x.gameObject.scene.IsValid()))
                        AutoTest.Out(FormattableString.Invariant($"teleporter {source.GetType().Name} {source.name} {At(source)} to {source.destinationSetName}: {string.Join(" | ", Scene.TeleportNetwork.GetDestinations(source.destinationSetName).Select(At))} on={(source.blockingGenerator != null ? "generator" : Scene.TeleportNetwork.IsLinkFullyActive(source).ToString())} needs={source.activationProgress} waits={source.waitForExternalActivation} blocked={source.activationBlocker != null && source.activationBlocker.activeSelf} size={source.GetComponent<Collider>()?.bounds.size} off={string.Join(",", source.GetComponentsInParent<Transform>(true).Where(x => !x.gameObject.activeSelf).Select(x => x.name))} collider={source.GetComponent<Collider>()?.enabled}"));
                    AutoTest.Out("teleporters end");
                    break;
                case "seas": // what kills: where, and how high it reaches
                    foreach (var sea in All<KillOnTrigger>())
                    {
                        var shape = sea.GetComponent<Collider>();
                        AutoTest.Out(FormattableString.Invariant($"sea {sea.name} {shape?.GetType().Name} {sea.GetComponentInParent<Region>(true)?.setId} top {shape?.bounds.max.y:0.00} from {shape?.bounds.min} to {shape?.bounds.max} active={sea.isActiveAndEnabled} rotated={sea.transform.rotation != Quaternion.identity}"));
                    }
                    AutoTest.Out("measure end");
                    break;
                case "progressed": // what comes or goes as the players get further in the game
                    foreach (var x in All<ActivateOnProgressRange>())
                    {
                        AutoTest.Out(FormattableString.Invariant($"progressed {x.name} {At(x)} {x.progressType} {x.minProgress}-{x.maxProgress} active={x.gameObject.activeInHierarchy} colliders={string.Join(",", x.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).Take(4).Select(c => c.name))}"));
                    }
                    AutoTest.Out("measure end");
                    break;
                case "loader": // how far around the player the world is there
                    {
                        var loader = Resources.FindObjectsOfTypeAll<RegionLoader>().First(x => x.gameObject.scene.IsValid());
                        AutoTest.Out($"loader loads {loader.LoadSize} wakes {loader.WakeSize}");
                        break;
                    }
                case "measure": // measure x y z [x y z...]: the map of all ways from these places, in the part of the world where the player is; writes routes-SET.txt next to the log
                    SRMP.Instance.StartCoroutine(Measure(Enumerable.Range(0, (a.Length - 1) / 3).Select(i => AutoTest.V(a, 1 + 3 * i)).ToList()));
                    break;
                case "tryleaps": // tryleaps FIRST STEP [FILE]: does every STEP-th leap of the map in this part of the world, but not those in the file, and tells which go wrong
                    SRMP.Instance.StartCoroutine(TryLeaps(int.Parse(a[1]), int.Parse(a[2]), a.Length > 3 ? a[3] : null));
                    break;
                case "trips": // trips COUNT SEED [all]: goes from one thing in this part of the world, or anywhere, to another, chosen at random
                    SRMP.Instance.StartCoroutine(Trips(int.Parse(a[1]), int.Parse(a[2]), a.Length > 3));
                    break;
                case "way": // way SET x y z: how long the AI player's way there is from here
                    if (!AiGame.Active) Body.Awake();
                    var took = System.Diagnostics.Stopwatch.StartNew();
                    new Ways.Survey();
                    AutoTest.Out($"survey took {took.ElapsedMilliseconds} ms");
                    AutoTest.Out(FormattableString.Invariant($"way {new Ways.Survey().LengthTo(AutoTest.V(a, 2), (RegionRegistry.RegionSetId)Enum.Parse(typeof(RegionRegistry.RegionSetId), a[1])):0} m"));
                    break;
                case "unreached": // unreached [all]: what the AI player can't get to from here, with all gates open and, if wanted, all teleporters on
                    SetGates(true);
                    Scene.PlayerState.model.hasJetpack = true;
                    if (a.Length > 1) LinkTeleporters();
                    if (!AiGame.Active) Body.Awake();
                    var now = new Ways.Survey();
                    foreach (var set in new[] { RegionRegistry.RegionSetId.HOME, RegionRegistry.RegionSetId.DESERT, RegionRegistry.RegionSetId.VALLEY, RegionRegistry.RegionSetId.VIKTOR_LAB })
                    {
                        var things = Things(set).Where(x => !Ranch.RegionOf(x).name.Contains("RaceTrack")).ToList();
                        var not = things.Where(x => float.IsInfinity(now.LengthTo(x.transform.position, set))).ToList();
                        foreach (var x in not) AutoTest.Out(FormattableString.Invariant($"unreached {x.GetType().Name} {x.name} {At(x)} open={Gates.AreOpenTo(x.transform.position)}"));
                        AutoTest.Out($"unreached in {set}: {not.Count} of {things.Count}");
                    }
                    AutoTest.Out("measure end");
                    break;
                case "links": // all teleporters on, as at the end of the game
                    LinkTeleporters();
                    AutoTest.Out("links on");
                    break;
                case "leaptest": // how far and high one gets: with a running jump, off an edge, and with the jetpack
                    SRMP.Instance.StartCoroutine(LeapTest());
                    break;
                default:
                    return false;
            }
            return true;
        }

        /// <summary>Does this with the player of this game, as the AI player would in its own.</summary>
        private static IEnumerator Drive(IEnumerator steps, float seconds)
        {
            var job = new Job(steps);
            for (float until = Time.time + seconds; Time.time < until && job.Continue(Time.deltaTime);)
            {
                Application.targetFrameRate = -1; // as fast as this PC can,
                Time.captureFramerate = 30; // while it is always the same time between two frames, that of the AI player's game
                Body.Update(Time.deltaTime);
                yield return null;
            }
            Hands.ReleaseAll();
            Time.captureFramerate = 0;
        }

        private static IEnumerator TryLeaps(int first, int step, string done)
        {
            Body.Awake();
            SetGates(true);
            Scene.PlayerState.model.hasJetpack = true;
            yield return new WaitForSeconds(3);
            var legs = Ways.LegsForTests(Scene.PlayerState.model.currRegionSetId).Where(l => l.By == Ways.By.Jump || l.By == Ways.By.Jetpack).ToList();
            var known = new HashSet<string>(done == null ? new string[0] : File.ReadAllLines(done)); // "x y z x y z KIND"
            legs.RemoveAll(l => known.Contains(FormattableString.Invariant($"{l.From.Place.x:0.0} {l.From.Place.y:0.0} {l.From.Place.z:0.0} {l.To.Place.x:0.0} {l.To.Place.y:0.0} {l.To.Place.z:0.0} {l.By}")));
            var player = Scene.Player.GetComponent<vp_FPController>();
            int good = 0, all = 0;
            for (int i = first; i < legs.Count; i += step)
            {
                all++;
                string result = "";
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    player.SetPosition(legs[i].From.Place + Vector3.up * 0.1f);
                    player.Stop();
                    Scene.PlayerState.model.currEnergy = Scene.PlayerState.model.maxEnergy;
                    yield return Drive(Body.Land(), 10);
                    var from = Body.Position;
                    yield return Drive(Body.Leap(legs[i].To.Place, legs[i].By == Ways.By.Jump ? Leaps.Kind.Jump : Leaps.Kind.Jetpack), 15);
                    if (Body.Arrived) break;
                    result += FormattableString.Invariant($" from {from} landed at {Body.Position}");
                }
                if (Body.Arrived) good++;
                AutoTest.Out(FormattableString.Invariant($"leap {i} {legs[i].By} {legs[i].From.Place:F1} {legs[i].To.Place:F1} {(Body.Arrived ? result == "" ? "ok" : "second" : "FAIL")}{result}"));
            }
            AutoTest.Out($"leaps {good} of {all} went well");
            AutoTest.Out("measure end");
        }

        private static void LinkTeleporters()
        {
            foreach (var source in All<TeleportSource>().Where(x => x.destinationSetName != "echoNoteGordo_destination"))
            {
                source.waitForExternalActivation = false;
                for (var part = source.transform; part != null && part.gameObject != source.GetComponentInParent<Region>(true)?.root && part.GetComponent<Region>() == null; part = part.parent) part.gameObject.SetActive(true); // those to the vaults
                if (source.activationBlocker != null) source.activationBlocker.SetActive(false);
                if (source.activationProgress != ProgressDirector.ProgressType.NONE) Scene.ProgressDirector.SetProgress(source.activationProgress, 1);
            }
        }

        private static IEnumerator Trips(int count, int seed, bool everywhere)
        {
            Body.Awake();
            SetGates(true);
            Scene.PlayerState.model.hasJetpack = true;
            yield return new WaitForSeconds(3);
            var random = new System.Random(seed);
            s_Travels = true;
            Scene.PlayerState.model.maxHealth = 1000000; // the AI player can't be hurt
            Scene.PlayerState.model.currHealth = 1000000;
            if (everywhere) LinkTeleporters();
            var sets = everywhere ? new[] { RegionRegistry.RegionSetId.HOME, RegionRegistry.RegionSetId.DESERT, RegionRegistry.RegionSetId.VALLEY, RegionRegistry.RegionSetId.VIKTOR_LAB } : new[] { Scene.PlayerState.model.currRegionSetId };
            // The vaults and islands out in the sea have nothing it is ever sent for, and only teleporters that the game keeps switched off until they are found
            bool isAGoal(Component thing) => !(thing is TeleportSource) && !Ranch.RegionOf(thing).name.Contains("RaceTrack") && !Ranch.RegionOf(thing).name.StartsWith("cellSea_");
            var things = sets.SelectMany(Things).Where(isAGoal).OrderBy(t => t.transform.position.x).ToList();
            int good = 0;
            for (int i = 0; i < count; i++)
            {
                var thing = things[random.Next(things.Count)];
                var from = Body.Position;
                float start = Time.time, length = new Ways.Survey().LengthTo(thing.transform.position, Ranch.RegionOf(thing).setId);
                yield return Drive(Travel.To(thing.transform.position, Ranch.RegionOf(thing).setId), float.IsInfinity(length) ? 60 : 240 + length / 6);
                if (Body.Arrived) good++;
                AutoTest.Out(FormattableString.Invariant($"trip {i} from {from:F0} to {thing.name} {thing.transform.position:F0} in {Ranch.RegionOf(thing).name}: {(Body.Arrived ? "ok" : float.IsInfinity(length) ? "NOWAY" : "FAIL")} {length:0} m in {Time.time - start:0} s, at {Body.Position:F0}, {Vector3.Distance(Body.Position, thing.transform.position):0} m from it"));
            }
            s_Travels = false;
            AutoTest.Out($"trips {good} of {count} went well");
            AutoTest.Out("measure end");
        }

        private static IEnumerator LeapTest()
        {
            var player = Scene.Player;
            var legs = player.GetComponent<vp_FPController>();
            var eyes = player.GetComponentInChildren<vp_FPCamera>();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(100, 299, -100);
            floor.transform.localScale = new Vector3(20, 2, 80); // its top is at 300 and its end at z = -60
            foreach (string kind in new[] { "walk", "run", "walkjump", "runjump", "jetpack", "walkjetpack" })
            {
                bool runs = kind == "run" || kind == "runjump" || kind == "jetpack", jumps = kind.EndsWith("jump") || kind.EndsWith("jetpack");
                Scene.PlayerState.model.hasJetpack = kind.EndsWith("jetpack");
                legs.SetPosition(new Vector3(100, 300.1f, -130));
                legs.Stop();
                eyes.SetRotation(new Vector2(0, 0), false);
                yield return new WaitForSeconds(1);
                float start = Time.time;
                Scene.PlayerState.model.currEnergy = Scene.PlayerState.model.maxEnergy;
                Hands.Press(SRInput.Actions.verticalPos);
                if (runs) Hands.Press(SRInput.Actions.run);
                while (legs.transform.position.z < -60.5f) yield return new WaitForFixedUpdate();
                float speed = legs.CharacterController.velocity.magnitude;
                var from = legs.transform.position;
                float left = Time.time;
                if (jumps) Hands.Press(SRInput.Actions.jump);
                var line = new List<string>();
                for (int i = 0; legs.transform.position.y > 270 && i < 1200; i++)
                {
                    if (i % 5 == 0) line.Add(FormattableString.Invariant($"{Time.time - left:0.00}:{legs.transform.position.z - from.z:0.0}/{legs.transform.position.y - from.y:0.0}"));
                    yield return new WaitForFixedUpdate();
                }
                Hands.ReleaseAll();
                AutoTest.Out(FormattableString.Invariant($"leap {kind} at {speed:0.0} m/s after {left - start:0.0} s, energy {Scene.PlayerState.GetCurrEnergy()}: ") + string.Join(" ", line));
            }
            UnityEngine.Object.Destroy(floor);
            AutoTest.Out("measure end");
        }

        private static string At(Component x) => FormattableString.Invariant($"{x.transform.position:F1} {x.GetComponentInParent<Region>(true)?.name} {x.GetComponentInParent<Region>(true)?.setId}");

        private static IEnumerable<T> All<T>() where T : Component => Resources.FindObjectsOfTypeAll<T>().Where(x => x.gameObject.scene.IsValid());

        private static IEnumerator Measure(List<Vector3> starts)
        {
            var set = Scene.PlayerState.model.currRegionSetId;
            Body.Awake(); // how large it is, and what is in its way
            foreach (var region in All<Region>().Where(r => r.setId == set)) region.AddNonProxiedReference(); // everything has to be there to bump into
            SetGates(true);
            yield return new WaitForSeconds(5);
            Physics.SyncTransforms();
            var frame = System.Diagnostics.Stopwatch.StartNew();
            var clock = System.Diagnostics.Stopwatch.StartNew();

            // Every place where the AI player can stand, and where it can step from there
            var spots = new Dictionary<Vector3Int, Spot>();
            var open = new Queue<Spot>();
            var all = new List<Spot>();
            Spot Known(Vector3 place)
            {
                var key = Paths.SquareForTests(place);
                return spots.TryGetValue(key, out var spot) || spots.TryGetValue(key + Vector3Int.up, out spot) && Mathf.Abs(spot.Place.y - place.y) < 0.6f || spots.TryGetValue(key + Vector3Int.down, out spot) && Mathf.Abs(spot.Place.y - place.y) < 0.6f ? spot : null;
            }
            int stage = 0;
            Spot Of(Vector3 place, Spot via = null)
            {
                var key = Paths.SquareForTests(place);
                if (spots.TryGetValue(key, out var spot)) return spot;
                spots.Add(key, spot = new Spot() { Place = place, IsEdge = Paths.IsEdge(place), Order = all.Count, Stage = stage, Via = via });
                all.Add(spot);
                open.Enqueue(spot);
                return spot;
            }
            // All this takes minutes, so it is kept for when only what comes after it has changed
            string keep = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath), $"places-{set}.txt");
            bool isKept = File.Exists(keep);
            if (isKept)
            {
                foreach (string[] line in File.ReadAllLines(keep).Select(l => l.Split(' ')))
                {
                    stage = int.Parse(line[3]);
                    Of(AutoTest.V(line, 0), int.Parse(line[4]) is int via && via >= 0 ? all[via] : null);
                }
                stage = 2;
                starts.Clear();
            }
            else starts.AddRange(All<TeleportDestination>().Where(x => x.regionSetId == set && !x.transform.root.name.Contains("(Clone)")).Select(x => x.transform.position));
            foreach (var start in starts)
            {
                var at = Enumerable.Range(-1, 17).Select(i => i < 0 ? start : start + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * (i < 8 ? 1.5f : 3)).Where(p => Paths.StandAt(p, out var stood) && !Paths.IsInRock(stood)).ToList();
                if (at.Count > 0 && Paths.StandAt(at[0], out var place)) Of(place);
                else AutoTest.Out($"measure can't stand at {start}");
            }
            // On foot, then by jumps to where one can't walk and on from there, then the same with the jetpack
            var leapt = new Queue<Spot>();
            for (; stage < 3; stage++)
            {
                if (stage > 0 && !isKept) foreach (var spot in all.Where(IsRim)) leapt.Enqueue(spot);
                while (open.Count > 0 || leapt.Count > 0)
                {
                    if (frame.ElapsedMilliseconds > 500) { yield return null; frame.Restart(); }
                    if (open.Count == 0)
                    {
                        var from = leapt.Dequeue();
                        foreach (var to in Targets(from, stage == 1 ? Leaps.Kind.Jump : Leaps.Kind.Jetpack, ground => Known(ground) == null))
                        {
                            if (Leaps.IsPossible(from.Place, to, stage == 1 ? Leaps.Kind.Jump : Leaps.Kind.Jetpack, out _)) Of(to, from);
                        }
                        continue;
                    }
                    var spot = open.Dequeue();
                    foreach (var to in Paths.Around(spot.Place))
                    {
                        if (!Paths.StepTo(spot.Place, to, out var place)) continue;
                        var next = Of(place, spot);
                        if (next == spot) continue;
                        spot.Next.Add(new KeyValuePair<Spot, float>(next, Vector3.Distance(spot.Place, next.Place) + (place.y - spot.Place.y > Paths.StepHeight ? 2 : 0) + (next.IsEdge ? 1 : 0)));
                    }
                    if (stage > 0 && !isKept && IsRim(spot)) leapt.Enqueue(spot);
                }
                AutoTest.Out($"measure stage {stage}: {all.Count} places after {clock.Elapsed.TotalSeconds:0} s");
                Report(set, all.Select(s => s.Place).ToList(), $"stage{stage}");
            }

            if (!isKept) File.WriteAllLines(keep, all.Select(s => FormattableString.Invariant($"{s.Place.x:R} {s.Place.y:R} {s.Place.z:R} {s.Stage} {(s.Via == null ? -1 : s.Via.Order)}")));

            // Only ground that is large and can be walked to, or where there is something, or that is on the way there. A piece is where one can walk from everywhere to everywhere
            var patches = Pieces(all);
            var columns = all.ToLookup(s => new Vector2Int(Mathf.RoundToInt(s.Place.x / 6), Mathf.RoundToInt(s.Place.z / 6)));
            var kept = new HashSet<int>(patches.Select((patch, i) => new { patch, i }).Where(x => x.patch.Count >= Large && x.patch.Any(s => s.Stage == 0)).Select(x => x.i));
            foreach (var thing in Things(set))
            {
                var at = thing.transform.position;
                var cell = new Vector2Int(Mathf.RoundToInt(at.x / 6), Mathf.RoundToInt(at.z / 6));
                var nearest = Enumerable.Range(0, 9).SelectMany(i => columns[cell + new Vector2Int(i / 3 - 1, i % 3 - 1)]).Where(s => Vector3.Distance(s.Place, at) < 6).OrderBy(s => s.Stage).ThenBy(s => Vector3.Distance(s.Place, at)).FirstOrDefault();
                for (var spot = nearest; spot != null; spot = spot.Via) kept.Add(spot.Patch);
            }
            all = all.Where(s => kept.Contains(s.Patch)).ToList();
            AutoTest.Out($"measure kept {kept.Count} of {patches.Count} pieces of ground, {all.Count} places after {clock.Elapsed.TotalSeconds:0} s");
            foreach (var spot in spots.Where(s => !kept.Contains(s.Value.Patch)).Select(s => s.Key).ToList()) spots.Remove(spot);

            // Points of the map: in the open, not where something can be built, and all others within reach of one
            var built = All<LandPlotLocation>().Select(x => x.transform.position).Concat(All<GadgetSite>().Select(x => x.transform.position)).ToList();
            var plots = All<LandPlotLocation>().Select(x => x.transform).ToList();
            bool IsOnPlot(Vector3 at) => plots.Any(plot => { var from = plot.InverseTransformPoint(at); return Mathf.Abs(from.x) < 6.5f && Mathf.Abs(from.z) < 6.5f && Mathf.Abs(from.y) < 8; });
            foreach (var spot in all) spot.IsTaken = built.Any(b => Vector3.Distance(b, spot.Place) < Spares) || IsOnPlot(spot.Place);
            var pads = new HashSet<Spot>(); // where a teleporter is, or lets one out: there may be walls around it
            foreach (var pad in Things(set).OfType<TeleportSource>().Select(x => x.transform.position).Concat(All<TeleportDestination>().Where(x => x.regionSetId == set).Select(x => x.transform.position)))
            {
                var on = all.Where(s => Vector3.Distance(s.Place, pad) < 3).OrderBy(s => Vector3.Distance(s.Place, pad)).FirstOrDefault();
                if (on != null) pads.Add(on);
            }
            var leaps = new List<Leap>();
            string failures = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath), "leaps-failed.txt"); // SET, from, to and kind of those that went wrong when it really did them
            var bad = !File.Exists(failures) ? new List<Ways.Leg>() : File.ReadAllLines(failures).Select(l => l.Split(' ')).Where(l => l[0] == set.ToString())
                .Select(l => new Ways.Leg() { From = new Ways.Spot() { Place = AutoTest.V(l, 1) }, To = new Ways.Spot() { Place = AutoTest.V(l, 4) }, By = (Ways.By)Enum.Parse(typeof(Ways.By), l[7]) }).ToList();
            bool IsBad(Spot from, Spot to, Leaps.Kind kind) => bad.Any(b => b.By.ToString() == kind.ToString() && Vector3.Distance(b.From.Place, from.Place) < SameLeap && Vector3.Distance(b.To.Place, to.Place) < SameLeap);
            List<Spot> points = null;
            Dictionary<Spot, Dictionary<Spot, float>> lengths = null;
            Dictionary<Spot, Dictionary<Spot, List<Spot>>> paths = null;
            for (int round = 0; round < 2; round++) // the leaps are chosen in the first, and begin and end at points of their own in the second
            {
                points = new List<Spot>();
                var owner = new Dictionary<Spot, Spot>();
                foreach (var spot in leaps.SelectMany(l => new[] { l.From, l.To }).Distinct())
                {
                    points.Add(spot);
                    owner[spot] = spot;
                }
                void Claim(Spot point) { foreach (var near in Within(point, Apart)) if (!owner.ContainsKey(near)) owner.Add(near, point); }
                foreach (var point in points) Claim(point);
                foreach (var spot in all.OrderBy(s => pads.Contains(s) ? -1 : (s.IsEdge ? 1 : 0) + (s.IsTaken ? 2 : 0)).ThenBy(s => s.Order).ToList())
                {
                    if (frame.ElapsedMilliseconds > 500) { yield return null; frame.Restart(); }
                    if (owner.ContainsKey(spot)) continue;
                    points.Add(spot);
                    owner.Add(spot, spot);
                    Claim(spot);
                }
                var isPoint = new HashSet<Spot>(points);
                lengths = new Dictionary<Spot, Dictionary<Spot, float>>();
                paths = new Dictionary<Spot, Dictionary<Spot, List<Spot>>>();
                foreach (var point in points)
                {
                    if (frame.ElapsedMilliseconds > 500) { yield return null; frame.Restart(); }
                    var before = From(point, Reach);
                    lengths[point] = before.Where(b => b.Key != point && isPoint.Contains(b.Key)).ToDictionary(b => b.Key, b => b.Value.Value);
                    paths[point] = lengths[point].Keys.ToDictionary(to => to, to =>
                    {
                        var way = new List<Spot>();
                        for (var at = to; at != null; at = before[at].Key) way.Add(at);
                        way.Reverse();
                        return way;
                    });
                }
                foreach (var point in points)
                {
                    var direct = lengths[point];
                    foreach (var to in direct.Keys.ToList())
                    {
                        if (direct.Any(over => over.Key != to && over.Value < direct[to] && lengths[over.Key].TryGetValue(to, out float rest) && rest < direct[to] && over.Value + rest < direct[to] * Detour)) paths[point].Remove(to);
                    }
                }
                AutoTest.Out($"measure {points.Count} points, {paths.Values.Sum(p => p.Count)} paths after {clock.Elapsed.TotalSeconds:0} s");
                if (round > 0) break;

                // The leaps that lead somewhere one can't walk to, or only by a long way round: the easiest between any two points
                var graph = points.ToDictionary(p => p, p => paths[p].Keys.ToDictionary(to => to, to => lengths[p][to]));
                foreach (var kind in new[] { Leaps.Kind.Jump, Leaps.Kind.Jetpack })
                {
                    var best = new Dictionary<KeyValuePair<Spot, Spot>, Leap>();
                    var distances = new Dictionary<Spot, Dictionary<Spot, float>>();
                    foreach (var from in all.Where(IsRim).ToList())
                    {
                        if (frame.ElapsedMilliseconds > 500) { yield return null; frame.Restart(); }
                        var a = owner[from];
                        if (!distances.TryGetValue(a, out var known)) distances.Add(a, known = Distances(graph, a, WorthLeaping(kind, Leaps.Furthest)));
                        bool IsNews(Vector3 ground)
                        {
                            var there = Known(ground);
                            return there != null && there.Next.Count >= 3 && owner[there] != a && !(known.TryGetValue(owner[there], out float way) && way < WorthLeaping(kind, Vector3.Distance(from.Place, ground)));
                        }
                        foreach (var target in Targets(from, kind, IsNews))
                        {
                            var to = Known(target);
                            if (to == null) continue;
                            var b = owner[to];
                            float cost = CostOf(from, to, kind);
                            if (to.Next.Count < 3 || best.TryGetValue(new KeyValuePair<Spot, Spot>(a, b), out var other) && other.Cost <= cost || IsBad(from, to, kind) || !Leaps.IsPossible(from.Place, to.Place, kind, out _)) continue;
                            best[new KeyValuePair<Spot, Spot>(a, b)] = new Leap() { From = from, To = to, Kind = kind, Cost = cost };
                        }
                    }
                    int before = leaps.Count;
                    foreach (var leap in best.OrderBy(l => l.Value.Cost))
                    {
                        if (frame.ElapsedMilliseconds > 500) { yield return null; frame.Restart(); }
                        if (Distances(graph, leap.Key.Key, WorthLeaping(kind, Vector3.Distance(leap.Value.From.Place, leap.Value.To.Place))).ContainsKey(leap.Key.Value)) continue; // over another leap
                        leaps.Add(leap.Value);
                        graph[leap.Key.Key][leap.Key.Value] = leap.Value.Cost;
                    }
                    AutoTest.Out($"measure {leaps.Count - before} of {best.Count} leaps by {kind} after {clock.Elapsed.TotalSeconds:0} s");
                }

                // Some places still can't be got to: because there is little room, or because the leap there went wrong. They get others, a few each, as some of those may go wrong too
                var arrivals = All<TeleportDestination>().Where(x => x.regionSetId == set && !x.teleportDestinationName.StartsWith("echoNoteGordo")).Select(x => all.OrderBy(s => (s.Place - x.transform.position).sqrMagnitude).First()).Select(s => owner[s]).ToList();
                for (int again = 0; again < Repairs; again++)
                {
                    var reached = Reached(graph, arrivals);
                    var lost = points.Where(p => !reached.Contains(p)).ToList();
                    AutoTest.Out($"measure {lost.Count} points are cut off after {clock.Elapsed.TotalSeconds:0} s");
                    var near = new HashSet<Vector2Int>(lost.Select(p => p.Place).SelectMany(p => Enumerable.Range(0, 9).Select(i => new Vector2Int(Mathf.FloorToInt(p.x / 48) + i / 3 - 1, Mathf.FloorToInt(p.z / 48) + i % 3 - 1))));
                    var best = new Dictionary<KeyValuePair<Spot, Spot>, Leap>();
                    foreach (var from in all.Where(s => IsRim(s) && reached.Contains(owner[s]) && near.Contains(new Vector2Int(Mathf.FloorToInt(s.Place.x / 48), Mathf.FloorToInt(s.Place.z / 48)))).ToList())
                    {
                        if (frame.ElapsedMilliseconds > 500) { yield return null; frame.Restart(); }
                        foreach (var kind in new[] { Leaps.Kind.Jump, Leaps.Kind.Jetpack })
                        {
                            foreach (var target in Targets(from, kind, ground => Known(ground) is Spot there && !reached.Contains(owner[there])))
                            {
                                var to = Known(target);
                                if (to == null || to.Next.Count < 2 || reached.Contains(owner[to])) continue;
                                var pair = new KeyValuePair<Spot, Spot>(owner[from], owner[to]);
                                float cost = CostOf(from, to, kind);
                                if (best.TryGetValue(pair, out var other) && other.Cost <= cost || IsBad(from, to, kind) || !Leaps.IsPossible(from.Place, to.Place, kind, out _)) continue;
                                best[pair] = new Leap() { From = from, To = to, Kind = kind, Cost = cost };
                            }
                        }
                    }
                    int before = leaps.Count;
                    var pieces = PiecesOf(graph, lost);
                    foreach (var piece in best.Values.GroupBy(leap => pieces[owner[leap.To]]))
                    {
                        var chosen = new List<Leap>();
                        foreach (var leap in piece.OrderBy(leap => leap.Cost))
                        {
                            if (chosen.Any(other => Vector3.Distance(other.From.Place, leap.From.Place) < OtherLeap && Vector3.Distance(other.To.Place, leap.To.Place) < OtherLeap)) continue;
                            chosen.Add(leap);
                            graph[owner[leap.From]][owner[leap.To]] = leap.Cost;
                            if (chosen.Count == LeapsToEach) break;
                        }
                        leaps.AddRange(chosen);
                    }
                    if (leaps.Count == before) break;
                    AutoTest.Out($"measure {leaps.Count - before} leaps to them after {clock.Elapsed.TotalSeconds:0} s");
                }
            }
            var number = points.Select((p, i) => new { p, i }).ToDictionary(x => x.p, x => x.i);

            // Which of them a closed gate cuts off
            SetGates(false);
            yield return new WaitForSeconds(5);
            Physics.SyncTransforms();
            var gates = Scene.GameModel.AllDoors().Select(d => new KeyValuePair<string, Vector3>(d.Key, d.Value.gameObj.transform.position))
                .Concat(Scene.GameModel.AllSwitches().SelectMany(s => s.Value.gameObj.GetComponent<WorldStateMasterSwitch>().switchables.Where(d => d != null).Select(d => new KeyValuePair<string, Vector3>(s.Key, d.transform.position))))
                .Concat(Barriers.SelectMany(b => b.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).Select(c => new KeyValuePair<string, Vector3>(b.progressType.ToString(), c.bounds.center)))).ToList();
            string GateAt(Vector3 at)
            {
                var gate = gates.OrderBy(g => Vector3.Distance(g.Value, at)).FirstOrDefault();
                AutoTest.Out(FormattableString.Invariant($"measure barred at {at} by {gate.Key}, {Vector3.Distance(gate.Value, at):0.0} m away"));
                return Vector3.Distance(gate.Value, at) < FromGate ? gate.Key : null; // otherwise something was just passing by there
            }
            var barred = new Dictionary<string, string>();
            foreach (var point in points)
            {
                foreach (var path in paths[point])
                {
                    if (frame.ElapsedMilliseconds > 500) { yield return null; frame.Restart(); }
                    for (int i = 1; i < path.Value.Count; i++)
                    {
                        if (Paths.StepTo(path.Value[i - 1].Place, path.Value[i].Place, out var place) && Vector3.Distance(place, path.Value[i].Place) < 0.7f) continue;
                        string gate = GateAt(path.Value[i].Place);
                        if (gate == null) continue;
                        barred[number[point] + ":" + number[path.Key]] = gate;
                        break;
                    }
                }
            }
            foreach (var leap in leaps) if (!Leaps.IsPossible(leap.From.Place, leap.To.Place, leap.Kind, out _)) leap.Gate = GateAt((leap.From.Place + leap.To.Place) / 2);
            SetGates(true);

            var byStart = leaps.ToLookup(l => l.From);
            var lines = points.Select(p => FormattableString.Invariant($"{p.Place.x:0.0} {p.Place.y:0.0} {p.Place.z:0.0}") +
                string.Concat(paths[p].Keys.Select(to => FormattableString.Invariant($" {number[to]}/{lengths[p][to]:0}") + (barred.TryGetValue(number[p] + ":" + number[to], out string gate) ? "/" + gate : ""))) +
                string.Concat(byStart[p].Select(l => FormattableString.Invariant($" {number[l.To]}/{l.Cost:0}/{l.Kind}") + (l.Gate == null ? "" : "/" + l.Gate))));
            string folder = Path.GetDirectoryName(Application.consoleLogPath);
            File.WriteAllLines(Path.Combine(folder, $"routes-{set}.txt"), lines);
            File.WriteAllLines(Path.Combine(folder, $"spots-{set}.txt"), all.Select(s => FormattableString.Invariant($"{s.Place.x:0.0} {s.Place.y:0.0} {s.Place.z:0.0}")));
            AutoTest.Out($"measure end after {clock.Elapsed.TotalSeconds:0} s");
        }

        private sealed class Leap
        {
            public Spot From, To;
            public Leaps.Kind Kind;
            public float Cost;
            public string Gate;
        }

        private static float CostOf(Spot from, Spot to, Leaps.Kind kind) => Vector3.Distance(from.Place, to.Place) * (kind == Leaps.Kind.Jump ? 1.2f : 1.5f) + (kind == Leaps.Kind.Jump ? JumpCosts : FlightCosts)
            + (8 - to.Next.Count) * 3 + (8 - from.Next.Count) * 1.5f; // where there is room it lands better, and doesn't slip off before it takes off

        /// <summary>All points that one can get to from some of them.</summary>
        private static HashSet<Spot> Reached(Dictionary<Spot, Dictionary<Spot, float>> graph, IEnumerable<Spot> from)
        {
            var found = new HashSet<Spot>(from);
            var open = new Stack<Spot>(found);
            while (open.Count > 0) foreach (var next in graph[open.Pop()].Keys) if (found.Add(next)) open.Push(next);
            return found;
        }

        /// <summary>Which of these points hang together, in whatever direction: the first point of its piece for each.</summary>
        private static Dictionary<Spot, Spot> PiecesOf(Dictionary<Spot, Dictionary<Spot, float>> graph, List<Spot> points)
        {
            var next = points.ToDictionary(p => p, p => new List<Spot>());
            foreach (var point in points) foreach (var to in graph[point].Keys.Where(next.ContainsKey)) { next[point].Add(to); next[to].Add(point); }
            var pieces = new Dictionary<Spot, Spot>();
            var open = new Stack<Spot>();
            foreach (var first in points.Where(p => !pieces.ContainsKey(p)))
            {
                pieces.Add(first, first);
                open.Push(first);
                while (open.Count > 0) foreach (var to in next[open.Pop()].Where(to => !pieces.ContainsKey(to))) { pieces.Add(to, first); open.Push(to); }
            }
            return pieces;
        }

        /// <summary>Whether something is against it or missing on one side, so that it may be worth a leap.</summary>
        private static bool IsRim(Spot spot) => spot.Next.Count < 8;

        /// <summary>Where one could stand all around here, as far away as one may get.</summary>
        /// <param name="which">Of all the ground there.</param>
        private static IEnumerable<Vector3> Targets(Spot spot, Leaps.Kind kind, Func<Vector3, bool> which)
        {
            var from = spot.Place;
            int column = Mathf.RoundToInt(from.x / 0.75f), row = Mathf.RoundToInt(from.z / 0.75f);
            if (kind == Leaps.Kind.Jump ? (column + row) % 2 != 0 : column % 3 != 0 || row % 3 != 0) yield break; // the places in between hardly get anywhere else
            float furthest = kind == Leaps.Kind.Jump ? 16 : Leaps.Furthest, step = kind == Leaps.Kind.Jump ? 0.75f : 1.5f, up = kind == Leaps.Kind.Jump ? 1.7f : Leaps.Highest;
            for (int side = 0; side < 16; side++)
            {
                var way = Quaternion.Euler(0, side * 22.5f, 0) * Vector3.forward;
                for (float distance = 1.5f; distance <= furthest; distance += step)
                {
                    foreach (var ground in Paths.SurfacesBelow(from + way * distance + Vector3.up * up, up + Leaps.Deepest))
                    {
                        if (which(ground) && Paths.StandAt(ground, out var place) && Mathf.Abs(place.y - ground.y) < 0.3f && !Paths.IsInRock(place)) yield return place;
                    }
                }
            }
        }

        /// <summary>How long the way round has to be for a leap to be worth it.</summary>
        private static float WorthLeaping(Leaps.Kind kind, float distance) => distance * 2.4f + (kind == Leaps.Kind.Jump ? DetourOfJump : DetourOfFlight);

        /// <summary>The pieces of ground within which one can walk from everywhere to everywhere: strongly connected components, by Tarjan's algorithm.</summary>
        private static List<List<Spot>> Pieces(List<Spot> all)
        {
            var pieces = new List<List<Spot>>();
            var numbers = new Dictionary<Spot, int>(all.Count);
            var lowest = new Dictionary<Spot, int>(all.Count);
            var pending = new Stack<Spot>();
            var trail = new Stack<KeyValuePair<Spot, int>>(); // a place and which of its neighbours is next
            foreach (var first in all)
            {
                if (numbers.ContainsKey(first)) continue;
                trail.Push(new KeyValuePair<Spot, int>(first, 0));
                while (trail.Count > 0)
                {
                    var top = trail.Pop();
                    var spot = top.Key;
                    if (top.Value == 0)
                    {
                        numbers[spot] = lowest[spot] = numbers.Count;
                        pending.Push(spot);
                    }
                    else
                    {
                        lowest[spot] = Math.Min(lowest[spot], lowest[spot.Next[top.Value - 1].Key]);
                    }
                    int i = top.Value;
                    for (; i < spot.Next.Count; i++)
                    {
                        var next = spot.Next[i].Key;
                        if (!numbers.ContainsKey(next)) break;
                        if (next.Patch < 0) lowest[spot] = Math.Min(lowest[spot], numbers[next]);
                    }
                    if (i < spot.Next.Count)
                    {
                        trail.Push(new KeyValuePair<Spot, int>(spot, i + 1));
                        trail.Push(new KeyValuePair<Spot, int>(spot.Next[i].Key, 0));
                        continue;
                    }
                    if (lowest[spot] != numbers[spot]) continue;
                    var piece = new List<Spot>();
                    Spot member;
                    do
                    {
                        member = pending.Pop();
                        member.Patch = pieces.Count;
                        piece.Add(member);
                    }
                    while (member != spot);
                    pieces.Add(piece);
                }
            }
            return pieces;
        }

        /// <summary>Everything within this many metres of way from here.</summary>
        private static HashSet<Spot> Within(Spot start, float reach)
        {
            var found = new HashSet<Spot>() { start };
            var last = new List<Spot>() { start };
            for (float at = 0; at < reach && last.Count > 0; at += 0.9f) // a step is 0.75 or 1.06 m
            {
                var next = new List<Spot>();
                foreach (var spot in last) foreach (var step in spot.Next) if (found.Add(step.Key)) next.Add(step.Key);
                last = next;
            }
            return found;
        }

        private static Dictionary<Spot, float> Distances(Dictionary<Spot, Dictionary<Spot, float>> graph, Spot start, float reach)
        {
            var found = new Dictionary<Spot, float>() { { start, 0 } };
            var done = new HashSet<Spot>();
            var open = new Heap<Spot>();
            open.Add(start, 0);
            while (open.Count > 0)
            {
                var spot = open.Take();
                if (!done.Add(spot)) continue;
                foreach (var next in graph[spot])
                {
                    float length = found[spot] + next.Value;
                    if (length > reach || found.TryGetValue(next.Key, out float known) && known <= length) continue;
                    found[next.Key] = length;
                    open.Add(next.Key, length);
                }
            }
            return found;
        }

        /// <summary>What the AI player may have to get to.</summary>
        private static IEnumerable<Component> ThingsIn(Region region) => region.GetComponentsInChildren<SpawnResource>(true).Cast<Component>().Concat(region.GetComponentsInChildren<DirectedActorSpawner>(true)).Concat(region.GetComponentsInChildren<GordoEat>(true))
            .Concat(region.GetComponentsInChildren<TeleportSource>(true)).Concat(region.GetComponentsInChildren<LandPlotLocation>(true));

        private static IEnumerable<Component> Things(RegionRegistry.RegionSetId set) => All<Region>().Where(r => r.setId == set && !r.name.Contains("(Clone)")).SelectMany(ThingsIn);

        /// <summary>How much of what there is in every part of the world is near one of these places.</summary>
        private static void Report(RegionRegistry.RegionSetId set, List<Vector3> places, string what)
        {
            var near = new HashSet<Vector3Int>(places.Select(p => new Vector3Int(Mathf.RoundToInt(p.x / 4), Mathf.RoundToInt(p.y / 4), Mathf.RoundToInt(p.z / 4))));
            bool IsNear(Vector3 at)
            {
                var from = new Vector3Int(Mathf.RoundToInt(at.x / 4), Mathf.RoundToInt(at.y / 4), Mathf.RoundToInt(at.z / 4));
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) if (near.Contains(from + new Vector3Int(x, y, z))) return true;
                return false;
            }
            foreach (var region in All<Region>().Where(r => r.setId == set).OrderBy(r => r.name))
            {
                var things = ThingsIn(region).ToList();
                var missed = things.Where(t => !IsNear(t.transform.position)).ToList();
                AutoTest.Out($"{what} {region.name}: {things.Count - missed.Count} of {things.Count}" + (missed.Count > 0 && missed.Count < things.Count ? ", missed " + string.Join(" ", missed.Take(8).Select(t => t.name + t.transform.position)) : ""));
            }
        }

        /// <summary>All places within this much way from here: the one before on the way there, and how long it is.</summary>
        private static Dictionary<Spot, KeyValuePair<Spot, float>> From(Spot start, float reach)
        {
            var found = new Dictionary<Spot, KeyValuePair<Spot, float>>() { { start, new KeyValuePair<Spot, float>(null, 0) } };
            var done = new HashSet<Spot>();
            var open = new Heap<Spot>();
            open.Add(start, 0);
            while (open.Count > 0)
            {
                var spot = open.Take();
                if (!done.Add(spot)) continue;
                foreach (var next in spot.Next)
                {
                    float length = found[spot].Value + next.Value;
                    if (length > reach || found.TryGetValue(next.Key, out var known) && known.Value <= length) continue;
                    found[next.Key] = new KeyValuePair<Spot, float>(spot, length);
                    open.Add(next.Key, length);
                }
            }
            return found;
        }

        /// <summary>In front of the plots at Ogden's, Mochi's and Viktor's.</summary>
        private static IEnumerable<ActivateOnProgressRange> Barriers => All<ActivateOnProgressRange>().Where(x => x.progressType.ToString().EndsWith("_REWARDS"));

        private static void SetGates(bool open)
        {
            foreach (var barrier in Barriers.ToList())
            {
                Scene.ProgressDirector.SetProgress(barrier.progressType, open ? barrier.maxProgress + 1 : 0);
                barrier.gameObject.SetActive(!open); // if it has never been awake, it doesn't know yet
            }
            foreach (var x in Scene.GameModel.AllSwitches().Values.Where(x => x.state == (open ? SwitchHandler.State.UP : SwitchHandler.State.DOWN)).ToList()) x.gameObj.GetComponent<WorldStateMasterSwitch>().Activate();
            foreach (var gate in Scene.GameModel.AllDoors().Values.ToList()) gate.gameObj.GetComponent<AccessDoor>().CurrState = open ? AccessDoor.State.OPEN : AccessDoor.State.LOCKED;
        }
    }
}
#endif
