using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Script.Util.Extensions;
using MonomiPark.SlimeRancher.DataModel;

namespace SRMultiplayer.Features
{
    /// <summary>What lies in all silos and in the refinery, and in which part of the ranch.</summary>
    public static class Storage
    {
        public class Item
        {
            public Identifiable.Id Id;
            public string Name;
            public int Total;
            public List<KeyValuePair<string, int>> Places; // name and how many of it are there: the parts of the ranch in the order of Parts, the refinery last
        }

        // The areas with land plots, by the name of their cell. The game has these names in every language
        private static readonly List<KeyValuePair<string, PediaDirector.Id>> Parts = new List<KeyValuePair<string, PediaDirector.Id>>
        {
            new KeyValuePair<string, PediaDirector.Id>("cellRanch_Home", PediaDirector.Id.THE_RANCH),
            new KeyValuePair<string, PediaDirector.Id>("cellRanch_Overgrowth", PediaDirector.Id.OVERGROWTH),
            new KeyValuePair<string, PediaDirector.Id>("cellRanch_Grotto", PediaDirector.Id.GROTTO),
            new KeyValuePair<string, PediaDirector.Id>("cellRanch_Docks", PediaDirector.Id.DOCKS),
            new KeyValuePair<string, PediaDirector.Id>("cellRanch_Lab", PediaDirector.Id.LAB),
            new KeyValuePair<string, PediaDirector.Id>("cellWilds_OgdensOutpost", PediaDirector.Id.OGDEN_RETREAT),
            new KeyValuePair<string, PediaDirector.Id>("cellVALLEY_MochiEstate", PediaDirector.Id.MOCHI_MANOR),
            new KeyValuePair<string, PediaDirector.Id>("cellVIKTOR_ViktorLab", PediaDirector.Id.VIKTOR_LAB)
        };

        /// <summary>Everything that is stored, by kind (plorts, fruits, vegetables, meat, crafting materials, the rest) and then by name.</summary>
        public static List<Item> Count()
        {
            var game = SRSingleton<SceneContext>.Instance.GameModel;
            var counts = new Dictionary<Identifiable.Id, int[]>(Identifiable.idComparer); // for each part of the ranch, then one for other places, then the refinery
            void Add(Identifiable.Id id, int place, int count)
            {
                if (id == Identifiable.Id.NONE || count <= 0) return;
                if (!counts.TryGetValue(id, out var places)) counts.Add(id, places = new int[Parts.Count + 2]);
                places[place] += count;
            }

            foreach (var plot in game.AllLandPlots().Values.Where(p => p.typeId == LandPlot.Id.SILO))
            {
                int part = PartOf(plot);
                foreach (var slot in plot.siloAmmo.Values.SelectMany(a => a.slots).Where(s => s != null)) Add(slot.id, part, slot.count);
            }
            foreach (var item in game.GetGadgetsModel().craftMatCounts) Add(item.Key, Parts.Count + 1, item.Value);

            return counts.Select(c => new Item()
            {
                Id = c.Key,
                Name = Identifiable.GetName(c.Key),
                Total = c.Value.Sum(),
                Places = c.Value.Select((count, place) => new KeyValuePair<string, int>(NameOf(place), count)).Where(p => p.Value > 0).ToList()
            }).OrderBy(i => Kind(i.Id)).ThenBy(i => i.Name, StringComparer.CurrentCulture).ToList();
        }

        private static int PartOf(LandPlotModel plot)
        {
            string cell = plot.gameObj.GetComponentInParent<CellDirector>(true)?.name;
            int part = Parts.FindIndex(p => p.Key == cell);
            return part >= 0 ? part : Parts.Count;
        }

        private static string NameOf(int place)
        {
            var messages = SRSingleton<GameContext>.Instance.MessageDirector;
            if (place == Parts.Count) return messages.GetBundle("ui").Get("t.unknown_location");
            var name = place < Parts.Count ? Parts[place].Value : PediaDirector.Id.REFINERY;
            return messages.GetBundle("pedia").Get("t." + name.ToString().ToLowerInvariant());
        }

        private static int Kind(Identifiable.Id id) =>
            Identifiable.IsPlort(id) ? 0 :
            Identifiable.IsFruit(id) ? 1 :
            Identifiable.IsVeggie(id) ? 2 :
            Identifiable.MEAT_CLASS.Contains(id) || Identifiable.IsChick(id) ? 3 :
            Identifiable.IsCraft(id) ? 4 : 5;
    }
}
