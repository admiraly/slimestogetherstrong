#if DEBUG
using System;
using System.Collections;
using System.Linq;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>Test builds only: AutoTest's commands for what counts for achievements (tests/achievements.sh).</summary>
    public static class AchievementTests
    {
        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        private static AchievementsDirector Director => Scene.AchievementsDirector;

        private static T Parse<T>(string s) => (T)Enum.Parse(typeof(T), s, true);

        /// <summary>Runs the command and returns true, or returns false if it isn't one of these.</summary>
        public static bool Run(string[] a)
        {
            switch (a[0].ToLower())
            {
                case "earned": // the achievements this player has
                    AutoTest.Out("earned " + (Director.profileAchievesModel.earnedAchievements.Count == 0 ? "none" : string.Join(",", Director.profileAchievesModel.earnedAchievements.OrderBy(x => x.ToString(), StringComparer.Ordinal))));
                    break;
                case "counted": // counted STAT...: this player's counts
                    AutoTest.Out("counted " + string.Join(" ", a.Skip(1).Select(stat => Enum.TryParse(stat, out AchievementsDirector.EnumStat kinds)
                        ? $"{stat}={(Director.profileAchievesModel.enumStatDict.TryGetValue(kinds, out var set) ? set.Count : 0)}"
                        : $"{stat}={Director.GetStat(Parse<AchievementsDirector.IntStat>(stat)) ?? 0}")));
                    break;
                case "deposit": // deposit TYPE COUNT: sell these on the plort market
                    Resources.FindObjectsOfTypeAll<ScorePlort>().First(m => m.gameObject.scene.IsValid() && m.scoreAudio != null).Deposit(Parse<Identifiable.Id>(a[1]), int.Parse(a[2]));
                    break;
                case "fabricated": // as if another gadget was made in this world
                    Director.AddToStat(AchievementsDirector.GameIntStat.FABRICATED_GADGETS, 1);
                    break;
                case "finished": // the host: a world in which everything is done
                    Scene.PediaDirector.Unlock(Enum.GetValues(typeof(PediaDirector.Id)).Cast<PediaDirector.Id>().ToArray());
                    Scene.ProgressDirector.SetProgress(ProgressDirector.ProgressType.HOBSON_END, 1);
                    Director.AddToStat(AchievementsDirector.GameIntStat.FABRICATED_GADGETS, 100);
                    break;
                case "catch": // catch SLIME FOOD: the nearest of these slimes, up in the air, gets this food, the actor with this ID or a new one of this type, into its mouth
                    SRMP.Instance.StartCoroutine(Catch(Nearest(Parse<Identifiable.Id>(a[1])), a[2]));
                    break;
                case "thrown": // thrown FOOD: the actor ID of the one that another player shot last, and how long ago
                    {
                        var food = Globals.Actors.Values.Where(x => x != null && (Identifiable.Id)x.Ident == Parse<Identifiable.Id>(a[1])).OrderByDescending(x => x.ThrownAt).FirstOrDefault();
                        AutoTest.Out(food == null || float.IsInfinity(food.ThrownAt) ? "thrown none" : FormattableString.Invariant($"thrown {food.ID} {Time.time - food.ThrownAt:0.0}"));
                        break;
                    }
                case "pounce": // pounce SLIME: the nearest of these pounces on this player
                    {
                        var stalker = Nearest(Parse<Identifiable.Id>(a[1])).GetComponent<StalkConsumable>();
                        stalker.target = Scene.Player;
                        stalker.pounceFromPivot = true;
                        stalker.endModeTime = Time.fixedTime + 1;
                        stalker.SetMode(StalkConsumable.Mode.POUNCE);
                        stalker.Action();
                        AutoTest.Out($"pounce {stalker.GetComponent<NetworkActor>().ID} {stalker.pouncing}");
                        break;
                    }
                case "pounces": // pounces ACTOR: whether it does as far as this game knows
                    AutoTest.Out($"pounces {Globals.Actors[int.Parse(a[1])].GetComponent<StalkConsumable>().pouncing}");
                    break;
                default:
                    return false;
            }
            return true;
        }

        private static NetworkActor Nearest(Identifiable.Id type) => Globals.Actors.Values.Where(x => x != null && (Identifiable.Id)x.Ident == type && x.gameObject.activeInHierarchy)
            .OrderBy(x => Vector3.Distance(x.transform.position, Scene.Player.transform.position)).First();

        private static IEnumerator Catch(NetworkActor slime, string what)
        {
            var food = int.TryParse(what, out int id) ? Globals.Actors[id].gameObject
                : SRBehaviour.InstantiateActor(SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Parse<Identifiable.Id>(what)), Scene.GameModel.player.currRegionSetId, slime.transform.position + Vector3.up * 13, Quaternion.identity);
            slime.transform.position += Vector3.up * 12;
            yield return new WaitForFixedUpdate();
            bool bites = slime.SlimeEat.MaybeSpinAndChomp(food, true);
            AutoTest.Out($"catch {slime.ID} bites={bites} launched={slime.GetComponent<Chomper>().metadata?.isLaunched}");
        }
    }
}
#endif
