using System;
using System.Collections.Generic;
using System.Linq;
using SRMultiplayer.Packets;
using Achievement = AchievementsDirector.Achievement;
using IntStat = AchievementsDirector.IntStat;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// What counts for achievements happens in one player's game only: in the host's, which opens the gates and gives the rewards, or in the
    /// one that simulates the slime. So the games tell each other what they count in the shared world, and it counts for every player. What
    /// concerns a single player stays theirs: where they have been, what they carry and buy for themselves, and their sleep.
    /// </summary>
    internal static class AchievementCounts
    {
        private const int Most = 1000000; // in one packet; far more than anyone earns at once

        private static readonly HashSet<IntStat> s_Sums = new HashSet<IntStat>()
        {
            IntStat.PLORTS_SOLD, IntStat.CURRENCY, IntStat.DAY_CURRENCY, IntStat.CHICKENS_FED_SLIMES, IntStat.FED_FAVORITE, IntStat.FED_AIRBORNE,
            IntStat.GOLD_SLIME_TRIPLE_PLORT, IntStat.LAUNCHED_BOOM_EXPLODE, IntStat.INCINERATED_ELDER_CHICKENS, IntStat.INCINERATED_CHICKS,
            IntStat.FILLED_SILO, IntStat.BURST_GORDOS, IntStat.SNARED_HUNTER_GORDOS, IntStat.OPENED_SLIME_GATES, IntStat.FULFILL_EXCHANGE_EARLY,
            IntStat.SLIME_STAGE_TARRS, IntStat.ACTIVATED_OASES, IntStat.REWARD_LEVELS
        };

        private static readonly HashSet<IntStat> s_Records = new HashSet<IntStat>()
        {
            IntStat.CORRAL_SLIME_TYPES, IntStat.CORRAL_LARGO_TYPES, IntStat.POND_SLIME_TYPES, IntStat.RANCH_LARGO_TYPES, IntStat.SLIMEBALL_SCORE, IntStat.FINISH_ADVENTURE
        };

        // How many kinds of slimes live together, which every game sees again whenever it loads the place
        private static readonly Dictionary<IntStat, Achievement> s_Lasting = new Dictionary<IntStat, Achievement>()
        {
            { IntStat.CORRAL_SLIME_TYPES, Achievement.CORRAL_SLIME_TYPES }, { IntStat.CORRAL_LARGO_TYPES, Achievement.CORRAL_LARGO_TYPES },
            { IntStat.POND_SLIME_TYPES, Achievement.POND_SLIME_TYPES }, { IntStat.RANCH_LARGO_TYPES, Achievement.RANCH_LARGO_TYPES }
        };

        // For which the game looks at the whole world
        private static readonly Achievement[] s_OfTheWorld =
        {
            Achievement.FRUIT_TREE_TYPES, Achievement.VEGGIE_PATCH_TYPES, Achievement.RANCH_UPGRADED_STORAGE,
            Achievement.FABRICATE_GADGETS_A, Achievement.FABRICATE_GADGETS_B, Achievement.FABRICATE_GADGETS_C
        };

        // A guest's: what the world had reached before they came
        private static readonly HashSet<IntStat> s_OldRecords = new HashSet<IntStat>();
        private static readonly HashSet<Achievement> s_OldDeeds = new HashSet<Achievement>();

        private static readonly Dictionary<ushort, int> s_Told = new Dictionary<ushort, int>(); // the records that everyone here knows
        private static PacketAchievementCounts s_News = new PacketAchievementCounts();
        private static bool s_Applying, s_Paused;

        private static AchievementsDirector Director => SRSingleton<SceneContext>.Instance.AchievementsDirector;

        /// <summary>Whether what happens now counts for the player here. Not while a guest takes over the host's world: that was done without them.</summary>
        public static bool Counts => !s_Paused && !(Globals.IsClient && !Globals.ClientLoaded);

        public static bool CountsRecord(IntStat stat) => Counts && !(Globals.IsClient && s_OldRecords.Contains(stat));

        private static bool Shares => Counts && !s_Applying && Globals.IsMultiplayer;

        public static void OnAdded(IntStat stat, int amount)
        {
            if (!Shares || !s_Sums.Contains(stat) || amount <= 0) return;
            s_News.Sums.TryGetValue((ushort)stat, out int before);
            s_News.Sums[(ushort)stat] = before + amount;
        }

        public static void OnRecord(IntStat stat, int value)
        {
            if (!Shares || !CountsRecord(stat) || !s_Records.Contains(stat) || value <= 0 || (s_Told.TryGetValue((ushort)stat, out int told) && value <= told)) return;
            s_Told[(ushort)stat] = value;
            s_News.Records[(ushort)stat] = value;
        }

        public static void OnNew(AchievementsDirector.EnumStat stat, Enum value)
        {
            if (Shares && stat == AchievementsDirector.EnumStat.PINK_SLIMES_FOOD_TYPES) s_News.PinkSlimeFoods.Add((ushort)(Identifiable.Id)value);
        }

        /// <summary>Tells the others at the end of every frame in which something counted.</summary>
        public static void Send()
        {
            if (s_News.Sums.Count == 0 && s_News.Records.Count == 0 && s_News.PinkSlimeFoods.Count == 0) return;
            var news = s_News;
            s_News = new PacketAchievementCounts();
            if (Globals.IsMultiplayer) news.Send();
        }

        /// <summary>Host only.</summary>
        public static void Check(PacketAchievementCounts packet)
        {
            foreach (var sum in packet.Sums)
            {
                Require.That(s_Sums.Contains((IntStat)sum.Key), $"{(IntStat)sum.Key} isn't counted for everyone");
                Require.Between(sum.Value, 1, Most);
            }
            foreach (var record in packet.Records)
            {
                Require.That(s_Records.Contains((IntStat)record.Key), $"{(IntStat)record.Key} isn't a record for everyone");
                Require.Between(record.Value, 1, Most);
            }
            foreach (ushort food in packet.PinkSlimeFoods) Require.That(Identifiable.IsFood((Identifiable.Id)food), $"{(Identifiable.Id)food} isn't food");
        }

        public static void Apply(PacketAchievementCounts packet)
        {
            s_Applying = true;
            try
            {
                foreach (var sum in packet.Sums) Director.AddToStat((IntStat)sum.Key, Math.Min(sum.Value, int.MaxValue - (Director.GetStat((IntStat)sum.Key) ?? 0)));
                foreach (var record in packet.Records) Director.MaybeUpdateMaxStat((IntStat)record.Key, record.Value);
                foreach (ushort food in packet.PinkSlimeFoods) Director.AddToStat(AchievementsDirector.EnumStat.PINK_SLIMES_FOOD_TYPES, (Identifiable.Id)food);
            }
            finally
            {
                s_Applying = false;
            }
        }

        /// <summary>For what the game would count, but nobody did.</summary>
        public static void WithoutCounting(Action action)
        {
            bool before = s_Paused;
            s_Paused = true;
            try
            {
                action();
            }
            finally
            {
                s_Paused = before;
            }
        }

        /// <summary>Someone who has just come doesn't know the records.</summary>
        public static void OnPlayerCame() => s_Told.Clear();

        /// <summary>Host only: of the kinds of slimes that live together, what the world has reached by now.</summary>
        public static List<ushort> Reached()
        {
            var slimes = Globals.Actors.Values.Where(actor => actor != null && Identifiable.EATERS_CLASS.Contains((Identifiable.Id)actor.Ident)).ToList();
            var plots = SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().Values.Where(plot => plot.gameObj != null).Select(plot => plot.gameObj.GetComponentInChildren<LandPlot>(true)).Where(plot => plot != null).ToList();
            int Kinds(IEnumerable<NetworkActor> those, bool onlyLargos) => those.Select(slime => (Identifiable.Id)slime.Ident).Where(kind => !onlyLargos || Identifiable.IsLargo(kind)).Distinct().Count();
            int Together(LandPlot.Id type, bool onlyLargos) => plots.Where(plot => plot.typeId == type).Select(plot => Kinds(slimes.Where(slime => Ai.Ranch.IsOn(plot, slime.transform.position)), onlyLargos)).DefaultIfEmpty(0).Max();
            int Now(IntStat stat)
            {
                switch (stat)
                {
                    case IntStat.CORRAL_SLIME_TYPES: return Together(LandPlot.Id.CORRAL, false);
                    case IntStat.CORRAL_LARGO_TYPES: return Together(LandPlot.Id.CORRAL, true);
                    case IntStat.POND_SLIME_TYPES: return Together(LandPlot.Id.POND, false);
                    default: return Kinds(slimes.Where(Ai.Wild.IsOnRanch), true);
                }
            }
            return s_Lasting.Where(record => Now(record.Key) >= ((AchievementsDirector.CountTracker)Director.trackers[record.Value]).count).Select(record => (ushort)record.Key).ToList();
        }

        /// <summary>Guests only.</summary>
        /// <param name="reached">What the host has found with Reached().</param>
        public static void OnWorld(IEnumerable<ushort> reached)
        {
            s_OldRecords.Clear();
            s_OldRecords.UnionWith(reached.Select(stat => (IntStat)stat));
        }

        /// <summary>Takes out of what may just have been achieved what was already so before this guest came.</summary>
        public static void LeaveOutOld(HashSet<Achievement> achievements)
        {
            if (Globals.IsClient && achievements.Count > 0) achievements.ExceptWith(s_OldDeeds);
        }

        /// <summary>This guest has the host's world now. What the players did there before doesn't become this one's achievements, and their time there begins now.</summary>
        public static void OnJoined()
        {
            Director.postUpdateAchievementChecks.Clear();
            s_OldDeeds.Clear();
            s_OldDeeds.UnionWith(s_OfTheWorld.Where(achievement => Director.trackers[achievement].Reached()));
            var times = Director.gameAchievesModel.gameDoubleStatDict;
            times.Clear();
            double now = SRSingleton<SceneContext>.Instance.TimeDirector.WorldTime();
            times[AchievementsDirector.GameDoubleStat.LAST_LEFT_RANCH] = now; // counts when they come in from outside
            times[AchievementsDirector.GameDoubleStat.LAST_SLEPT] = now - 1;
            times[AchievementsDirector.GameDoubleStat.LAST_AWOKE] = now;
        }
    }
}
