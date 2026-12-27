#if DEBUG
using SRMultiplayer.Networking;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test builds only: AutoTest's commands for Viktor's Slimulation (tests/slimulation.sh).
    /// </summary>
    public static class SlimulationTests
    {
        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        private static GlitchRegionHelper Area => SRSingleton<GlitchRegionHelper>.Instance;
        private static GlitchTerminalActivator Terminal => SRSingleton<GlitchRegionHelper_Viktor>.Instance.activator;
        private static IEnumerable<GlitchImposto> Disguises => Area.impostoDirectors.SelectMany(c => c.registered);
        private static IEnumerable<NetworkActor> Slimes => Globals.Actors.Values.Where(a => a != null && a.SlimeEat != null);

        /// <summary>Runs the command and returns true, or returns false if it isn't one of these.</summary>
        public static bool Run(string[] a)
        {
            switch (a[0].ToLower())
            {
                case "lab": // to Viktor's lab, with all it takes to use the terminal there
                    Scene.ProgressDirector.model.progressDict[ProgressDirector.ProgressType.UNLOCK_SLIMULATIONS] = 1;
                    Scene.PlayerState.Ammo.Clear(slot => slot != Features.SlotOrder.Water);
                    WorldProbe.GoTo("VIKTOR_LAB", Terminal.destinationTransform.position);
                    break;
                case "terminal": // press its button
                    AutoTest.Out("terminal was " + Terminal.GetLinkState());
                    Terminal.Activate();
                    break;
                case "wayout": // walk into an open exit
                    GlitchTerminalAnimator.OnExit(null, null, 1);
                    break;
                case "inside": // whether this player is, at which exit, and the slimes there
                    {
                        var at = Scene.Player.transform.position;
                        var nearest = Area.destinations.OrderBy(d => Vector3.Distance(d.destinationTransform.position, at)).First();
                        AutoTest.Out($"inside {Slimulation.IsHere} exit={(Vector3.Distance(nearest.destinationTransform.position, at) < 5f ? nearest.id : "none")} slimes={Slimes.Count(s => s.RegionSet == 4)}");
                        break;
                    }
                case "made": // how it is made up
                    AutoTest.Out($"made exits={string.Join(",", Area.destinations.Where(d => d.model.activationTime.HasValue).Select(d => $"{d.id}@{d.model.activationTime:F0}").OrderBy(x => x))}" +
                        $" nodes={Hash(Area.nodes.Select(n => $"{n.id}@{n.model.activationTime:F0}{n.gameObject.activeSelf}"))}" +
                        $" used={string.Join(",", Area.stations.Where(s => !s.Available()).Select(s => s.id).OrderBy(x => x))}" +
                        $" disguises={Disguises.Count(d => d.gameObject.activeSelf)}of{Disguises.Count()}#{Hash(Disguises.Where(d => d.gameObject.activeSelf).Select(d => d.id))}");
                    break;
                case "exithere": // the exit where today's players arrive is the one that is open; not announced
                    foreach (var exit in Area.destinations) exit.Reset(null);
                    Terminal.destinations[(Scene.TimeDirector.CurrDay() - Scene.ProgressDirector.GetProgress(ProgressDirector.ProgressType.ENTER_ZONE_SLIMULATION)) % Terminal.destinations.Length].Reset(Scene.TimeDirector.WorldTime());
                    break;
                case "usestation": // take what the first full spray station has
                    {
                        var station = Area.stations.First(s => s.Available());
                        station.ConsumeLiquid();
                        AutoTest.Out("usestation " + station.id);
                        break;
                    }
                case "spray": // the first disguise in a loaded part
                    Disguises.First(d => d.gameObject.activeInHierarchy).AddLiquid(Identifiable.Id.GLITCH_DEBUG_SPRAY_LIQUID, 1f);
                    break;
                case "toolate": // look at the first disguise in a loaded part again after too long
                    {
                        var disguise = Disguises.First(d => d.gameObject.activeInHierarchy);
                        disguise.StartCoroutine(disguise.OnFailedExposedCoroutine());
                        break;
                    }
                case "ditto": // a pink slime in front of the player that is a glitch slime in disguise; prints its actor ID
                    {
                        var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Identifiable.Id.PINK_SLIME);
                        var player = Scene.Player.transform;
                        var slime = SRBehaviour.InstantiateActor(prefab, Scene.RegionRegistry.GetCurrentRegionSetId(), player.position + player.forward * 3f + Vector3.up, Quaternion.identity);
                        slime.GetComponent<GlitchSlime>().enabled = true;
                        AutoTest.Out("ditto " + slime.GetComponent<NetworkActor>().ID);
                        break;
                    }
                case "isditto": // isditto ACTOR: whether this slime is known to be in disguise here, or gone
                    AutoTest.Out("isditto " + (Globals.Actors.TryGetValue(int.Parse(a[1]), out var known) && known != null ? known.GetComponent<GlitchSlime>().model.isGlitch.ToString() : "gone"));
                    break;
                default:
                    return false;
            }
            return true;
        }

        private static string Hash(IEnumerable<string> lines) => string.Join("|", lines.OrderBy(x => x, System.StringComparer.Ordinal)).GetHashCode().ToString("x");
    }
}
#endif
