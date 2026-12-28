using System;
using System.Collections.Generic;
using Assets.Script.Util.Extensions;
using UnityEngine;

namespace SRMultiplayer.Features
{
    /// <summary>The areas with land plots, each known by its number here.</summary>
    public static class RanchParts
    {
        // By the name of their cell. The game has these names in every language
        private static readonly KeyValuePair<string, PediaDirector.Id>[] s_Parts =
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

        /// <summary>How many there are. As the number of a part it stands for any other place.</summary>
        public static int Count => s_Parts.Length;

        /// <summary>The part this object belongs to, which may be asleep.</summary>
        public static int Of(GameObject obj)
        {
            string cell = obj.GetComponentInParent<CellDirector>(true)?.name;
            int part = Array.FindIndex(s_Parts, p => p.Key == cell);
            return part >= 0 ? part : Count;
        }

        /// <summary>Whether the players can go there: they have opened its gate, or it is on their side of it.</summary>
        public static bool IsOpen(int part)
        {
            var progress = SRSingleton<SceneContext>.Instance.ProgressDirector;
            switch (part < Count ? s_Parts[part].Value : PediaDirector.Id.LOCKED)
            {
                case PediaDirector.Id.THE_RANCH: return true;
                case PediaDirector.Id.OVERGROWTH: return progress.HasProgress(ProgressDirector.ProgressType.UNLOCK_OVERGROWTH);
                case PediaDirector.Id.GROTTO: return progress.HasProgress(ProgressDirector.ProgressType.UNLOCK_GROTTO);
                case PediaDirector.Id.DOCKS: return progress.HasProgress(ProgressDirector.ProgressType.UNLOCK_DOCKS);
                case PediaDirector.Id.LAB: return progress.HasProgress(ProgressDirector.ProgressType.UNLOCK_LAB);
                default: return false; // others have gates of their own
            }
        }

        public static string NameOf(int part) => part == Count
            ? SRSingleton<GameContext>.Instance.MessageDirector.GetBundle("ui").Get("t.unknown_location")
            : NameOf(s_Parts[part].Value);

        public static string NameOf(PediaDirector.Id place) =>
            SRSingleton<GameContext>.Instance.MessageDirector.GetBundle("pedia").Get("t." + place.ToString().ToLowerInvariant());
    }
}
