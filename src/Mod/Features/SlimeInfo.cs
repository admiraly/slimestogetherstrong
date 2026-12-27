using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Features
{
    /// <summary>Below the name and diet of the slime the player looks at: its favourite food, its plorts and how hungry it is.</summary>
    public static class SlimeInfo
    {
        private static GameObject s_Target;
        private static SlimeEmotions s_Emotions;
        private static string s_Fixed, s_Text;
        private static int s_Hunger;

        /// <summary>To be called after the game has updated what it shows, which it only does for a new target.</summary>
        internal static void Update(TargetingUI ui)
        {
            var target = ui.currentTarget;
            if (target == null)
            {
                s_Target = null;
                return;
            }

            bool isNew = target != s_Target || ui.infoText.text != s_Text;
            if (isNew) Read(target, ui.infoText.text);
            int hunger = Hunger();
            if (!isNew && hunger == s_Hunger) return;
            s_Hunger = hunger;
            ui.infoText.text = s_Text = hunger < 0 ? s_Fixed : $"{s_Fixed}\nHunger: {hunger}%";
        }

        private static void Read(GameObject target, string byTheGame)
        {
            s_Target = target;
            s_Fixed = byTheGame;
            s_Emotions = null;
            var id = Identifiable.GetId(target);
            if (!Identifiable.IsSlime(id)) return;

            var diet = SRSingleton<GameContext>.Instance.SlimeDefinitions.GetSlimeByIdentifiableId(id)?.Diet;
            if (diet == null) return;
            s_Fixed += Line("Favorite", diet.Favorites) + Line("Plorts", diet.Produces.Where(Identifiable.IsPlort));
            var emotions = target.GetComponent<SlimeEmotions>();
            if (emotions != null && !Identifiable.IsTarr(id) && emotions.model.emotionHunger.enabled) s_Emotions = emotions;
        }

        private static string Line(string label, IEnumerable<Identifiable.Id> ids)
        {
            string names = string.Join(", ", ids.Select(id => Identifiable.GetName(id)));
            return names == "" ? "" : $"\n{label}: {names}";
        }

        // In tens: the other player's slimes tell how hungry they are when it has changed by a tenth
        private static int Hunger() => s_Emotions == null ? -1 : Mathf.RoundToInt(s_Emotions.GetCurr(SlimeEmotions.Emotion.HUNGER) * 10) * 10;
    }
}
