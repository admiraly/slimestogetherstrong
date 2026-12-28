using System;
using System.Collections.Generic;
using System.Linq;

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
            public List<KeyValuePair<string, int>> Places; // name and how many of it are there: the parts of the ranch in the order of RanchParts, the refinery last
        }

        /// <summary>Everything that is stored, by kind (plorts, fruits, vegetables, meat, crafting materials, the rest) and then by name.</summary>
        public static List<Item> Count()
        {
            var game = SRSingleton<SceneContext>.Instance.GameModel;
            var counts = new Dictionary<Identifiable.Id, int[]>(Identifiable.idComparer); // for each part of the ranch, then one for other places, then the refinery
            void Add(Identifiable.Id id, int place, int count)
            {
                if (id == Identifiable.Id.NONE || count <= 0) return;
                if (!counts.TryGetValue(id, out var places)) counts.Add(id, places = new int[RanchParts.Count + 2]);
                places[place] += count;
            }

            foreach (var plot in game.AllLandPlots().Values.Where(p => p.typeId == LandPlot.Id.SILO))
            {
                int part = RanchParts.Of(plot.gameObj);
                foreach (var slot in plot.siloAmmo.Values.SelectMany(a => a.slots).Where(s => s != null)) Add(slot.id, part, slot.count);
            }
            foreach (var item in game.GetGadgetsModel().craftMatCounts) Add(item.Key, RanchParts.Count + 1, item.Value);

            return counts.Select(c => new Item()
            {
                Id = c.Key,
                Name = Identifiable.GetName(c.Key),
                Total = c.Value.Sum(),
                Places = c.Value.Select((count, place) => new KeyValuePair<string, int>(NameOf(place), count)).Where(p => p.Value > 0).ToList()
            }).OrderBy(i => Kind(i.Id)).ThenBy(i => i.Name, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>How many of each kind lie in the silos, all over the ranch.</summary>
        public static Dictionary<Identifiable.Id, int> InSilos() => SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().Values.Where(p => p.typeId == LandPlot.Id.SILO)
            .SelectMany(p => p.siloAmmo.Values).SelectMany(a => a.slots).Where(s => s != null && s.id != Identifiable.Id.NONE && s.count > 0)
            .GroupBy(s => s.id, Identifiable.idComparer).ToDictionary(kind => kind.Key, kind => kind.Sum(s => s.count), Identifiable.idComparer);

        private static string NameOf(int place) => place <= RanchParts.Count ? RanchParts.NameOf(place) : RanchParts.NameOf(PediaDirector.Id.REFINERY);

        private static int Kind(Identifiable.Id id) =>
            Identifiable.IsPlort(id) ? 0 :
            Identifiable.IsFruit(id) ? 1 :
            Identifiable.IsVeggie(id) ? 2 :
            Identifiable.MEAT_CLASS.Contains(id) || Identifiable.IsChick(id) ? 3 :
            Identifiable.IsCraft(id) ? 4 : 5;
    }
}
