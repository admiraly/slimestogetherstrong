#if DEBUG
using MonomiPark.SlimeRancher.DataModel;
using MonomiPark.SlimeRancher.Regions;
using Newtonsoft.Json;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test builds only, for tests/join.sh: writes the world out as text, so two games (or one game at two times) can be compared,
    /// sends packets no real guest would, and breaks parts of the host's world to see what a joining guest still gets.
    /// </summary>
    public static class WorldProbe
    {
        private static GameModel World => SRSingleton<SceneContext>.Instance.GameModel;

        /// <summary>One line for each part of the world a guest is sent when joining.</summary>
        public static void Report()
        {
            var scene = SRSingleton<SceneContext>.Instance;
            var gadgets = scene.GadgetDirector.model;
            Part("money", new[] { $"{World.player.currency}", $"keys={World.player.keys}" });
            Part("progress", scene.ProgressDirector.model.progressDict.Select(p => $"{p.Key}={p.Value}"));
            Part("upgrades", World.player.upgrades.Select(u => $"{u}"));
            Part("offeredUpgrades", World.player.availUpgrades.Select(u => $"{u}"));
            Part("maps", World.player.unlockedZoneMaps.Select(z => $"{z}"));
            Part("pins", Features.MapPins.All.Select(p => $"{p.Key}={p.Value.X}/{p.Value.Y}/{p.Value.Player}"));
            Part("palettes", World.ranch.selectedPalettes.Select(p => $"{p.Key}={p.Value}"));
            Part("looks", World.GetAppearancesModel().unlocks.Select(l => $"{l.Key}={World.GetAppearancesModel().selections[l.Key]}/{string.Join("+", l.Value.OrderBy(s => s))}"));
            Part("blueprints", gadgets.blueprints.Select(g => $"{g}"));
            Part("gadgets", gadgets.gadgets.Select(g => $"{g.Key}={g.Value}"));
            Part("refinery", gadgets.craftMatCounts.Select(g => $"{g.Key}={g.Value}"));
            Part("pedia", scene.PediaDirector.pediaModel.unlocked.Select(p => $"{p}"));
            Part("mail", scene.MailDirector.model.allMail.Select(m => $"{m.type}/{m.key}={m.read}"));
            Part("plots", World.AllLandPlots().Select(p => $"{p.Key}={Describe(p.Value)}"));
            Part("sites", World.AllGadgetSites().Where(s => s.Value.HasAttached()).Select(s => $"{s.Key}={Describe(s.Value.attached)}"));
            Part("gordos", World.AllGordos().Where(g => g.Value.HasPopped() || g.Value.gameObj.activeSelf).Select(g => $"{g.Key}={g.Value.gordoEatenCount}/{string.Join("+", g.Value.fashions)}"));
            Part("holidays", World.GetHolidayModel().eventGordos.Select(e => e.id).Concat(World.GetHolidayModel().eventEchoNoteGordos.Select(e => e.id)).Concat(World.AllEchoNoteGordos().Where(g => g.Value.gameObject.activeSelf).Select(g => $"{g.Key}={g.Value.state}")));
            Part("instruments", World.GetInstrumentModel().GetUnlockedInstruments().Select(i => $"{i}").Concat(new[] { "chosen=" + World.GetInstrumentModel().GetCurrentlySelectedInstrument() }));
            Part("sold", scene.AchievementsDirector.GetGameIdDictStat(AchievementsDirector.GameIdDictStat.PLORT_TYPES_SOLD).Select(p => $"{p.Key}={p.Value}"));
            Part("doors", World.AllDoors().Select(d => $"{d.Key}={d.Value.state}"));
            Part("puzzles", World.AllSlots().Select(p => $"{p.Key}={p.Value.filled}"));
            Part("switches", World.AllSwitches().Select(s => $"{s.Key}={s.Value.state}"));
            Part("pods", World.AllPods().Select(p => $"{p.Key}={p.Value.state}"));
            Part("oases", World.AllOases().Select(o => $"{o.Key}={o.Value.isLive}"));
            Part("decorizer", World.decorizer.contents.Select(c => $"{c.Key}={c.Value}").Concat(World.decorizer.settings.Select(s => $"{s.Key}={s.Value.selected}")));
            Part("offers", scene.ExchangeDirector.worldModel.currOffers.Select(o => $"{o.Key}={o.Value.offerId}"));
            Part("owners", Globals.Regions.Values.Where(r => r.Owner != 0).Select(r => $"{r.ID}={r.Owner}"));
        }

        private static void Part(string name, IEnumerable<string> entries) =>
            AutoTest.Out($"world {name}: {string.Join(" ", entries.OrderBy(e => e, StringComparer.Ordinal))}");

        // The amounts in a feeder and a plort collector change by themselves while a test runs, so they are left out.
        private static string Describe(LandPlotModel plot) =>
            $"{plot.typeId}/{string.Join("+", plot.upgrades.OrderBy(u => u))}/{plot.attachedId}/{plot.ashUnits:0.0}/{plot.feederCycleSpeed}/{string.Join("+", plot.siloStorageIndices)}/{string.Join("+", plot.siloAmmo.OrderBy(s => s.Key).Select(s => $"{s.Key}:{Describe(s.Value.slots, s.Key != SiloStorage.StorageType.FOOD && s.Key != SiloStorage.StorageType.PLORT)}"))}";

        private static string Describe(GadgetModel gadget) =>
            $"{gadget.ident}/{gadget.transform.localEulerAngles.y:0}/{(gadget is DroneModel d ? string.Join("+", d.programs.Select(p => p.target + ">" + p.source + ">" + p.destination)) : gadget is SnareModel s ? $"{s.baitTypeId}+{s.gordoTypeId}+{s.gordoEatenCount}" : gadget is WarpDepotModel w ? $"{w.isPrimary}+{Describe(w.ammo.slots)}" : "")}";

        private static string Describe(Ammo.Slot[] slots, bool amounts = true) => string.Join(",", slots.Select(s => s == null ? "-" : $"{s.id}{(amounts ? "x" + s.count : "")}~{(s.emotions == null ? "" : string.Join("~", s.emotions.OrderBy(e => e.Key).Select(e => $"{e.Value:0.00}")))}"));

        /// <summary>Each ranch cell: who is in it, who runs it, since when it sleeps, and its gadget sites.</summary>
        public static void Ranches()
        {
            foreach (var cell in Globals.Regions.Values.Where(r => r.FastForwarder != null))
                AutoTest.Out($"ranch {cell.name} id={cell.ID} players={string.Join(",", cell.Players.Select(p => p.ID).OrderBy(id => id))} owner={cell.Owner} asleep={cell.FastForwarder.model.hibernationTime?.ToString("0") ?? "no"} sites={string.Join(",", Globals.GadgetSites.Values.Where(g => g.Region == cell).Select(g => g.Site.id))}");
        }

        /// <summary>Every player this game knows: how fast its character's animations run, and where it stands.</summary>
        public static void Players()
        {
            AutoTest.Out("players " + string.Join(" ", Globals.Players.Values.OrderBy(p => p.Username, StringComparer.Ordinal).Select(p =>
                p == null ? "GONE" : p.PlayerObj == null ? $"{p.Username}=loading" : $"{p.Username}={(p.IsLocal ? "me" : $"{p.GetComponentInChildren<Animator>().speed:0.00}")}")));
            AutoTest.Out("places " + string.Join(" ", Globals.Players.Values.OrderBy(p => p.Username, StringComparer.Ordinal).Select(p =>
            {
                var at = p.IsLocal ? SRSingleton<SceneContext>.Instance.Player.transform.position : p.transform.position;
                return $"{p.Username}={at.x:0},{at.z:0}";
            })));
        }

        private static readonly SortedSet<string> s_SentEarly = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>Notes what this guest sends before it has the host's world, when anything about the world is about its own.</summary>
        public static void Sent(Packet packet)
        {
            if (!Globals.ClientLoaded) s_SentEarly.Add(packet.GetPacketType().ToString());
        }

        public static string SentEarly => string.Join(" ", s_SentEarly);

        /// <summary>Sends any packet with any content, past the checks a real guest's game does before sending.</summary>
        public static void Send(string name, string json)
        {
            var packet = (Packet)JsonConvert.DeserializeObject(json, Type.GetType("SRMultiplayer.Packets.Packet" + name, true));
            NetworkClient.Instance.Send(packet, Lidgren.Network.NetDeliveryMethod.ReliableOrdered, 0);
        }

        /// <summary>Moves the player to another part of the world with its own regions, as a teleporter does.</summary>
        public static void GoTo(string regionSet, Vector3 position)
        {
            SRSingleton<SceneContext>.Instance.Player.transform.position = position;
            World.player.SetCurrRegionSet((RegionRegistry.RegionSetId)Enum.Parse(typeof(RegionRegistry.RegionSetId), regionSet));
        }

        private static LandPlot.Id s_PlotType;

        /// <summary>Makes one part of the snapshot impossible to build and one land plot impossible to apply, or mends them again.</summary>
        public static void Break(bool broken)
        {
            if (broken) Globals.TreasurePods.Add("broken", null);
            else Globals.TreasurePods.Remove("broken");
            var plot = Globals.LandPlots.Values.First(l => l.Plot.model != null).Plot.model;
            if (broken) s_PlotType = plot.typeId;
            plot.typeId = broken ? (LandPlot.Id)99 : s_PlotType;
        }

        /// <summary>Gives the last item in a silo a mood, as a stored slime has.</summary>
        public static void GiveMood()
        {
            var slots = World.AllLandPlots().Values.SelectMany(p => p.siloAmmo.Values).First(s => s.slots.Any(slot => slot != null)).slots;
            slots.Last(s => s != null).emotions = new SlimeEmotionData() { { SlimeEmotions.Emotion.HUNGER, 0.5f } };
        }
    }
}
#endif
