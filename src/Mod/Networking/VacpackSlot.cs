using System;
using System.Collections.Generic;
using System.Linq;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// One filled vacpack slot of a guest. The host keeps a guest's slots in its save, per guest,
    /// and sends them back when the guest rejoins (Guest progress).
    /// </summary>
    public class VacpackSlot
    {
        public PlayerState.AmmoMode Mode;
        public int Index;
        public Identifiable.Id Id;
        public int Count;
        public Dictionary<SlimeEmotions.Emotion, float> Emotions;

        internal static List<VacpackSlot> Capture(PlayerState state) =>
            state.model.ammoDict
                .SelectMany(mode => mode.Value.slots.Select((slot, i) => slot == null ? null : new VacpackSlot
                {
                    Mode = mode.Key,
                    Index = i,
                    Id = slot.id,
                    Count = slot.count,
                    Emotions = slot.emotions
                }))
                .Where(slot => slot != null)
                .ToList();

        /// <summary>
        /// Whether the vacpack still holds what was captured. Runs every frame, so it makes no garbage.
        /// Emotions are left out: they only change when something is added, which changes the count too.
        /// </summary>
        internal static bool Unchanged(PlayerState state, List<VacpackSlot> captured)
        {
            int next = 0;
            foreach (var mode in state.model.ammoDict)
            {
                var slots = mode.Value.slots;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null) continue;
                    if (next == captured.Count) return false;
                    var was = captured[next++];
                    if (was.Mode != mode.Key || was.Index != i || was.Id != slots[i].id || was.Count != slots[i].count) return false;
                }
            }
            return next == captured.Count;
        }

        internal static void Restore(PlayerState state, List<VacpackSlot> slots)
        {
            if (slots == null) return;

            foreach (var model in state.model.ammoDict.Values)
                for (int i = 0; i < model.slots.Length; i++)
                    model.slots[i] = null;

            foreach (var slot in slots)
            {
                if (slot == null || !state.model.ammoDict.TryGetValue(slot.Mode, out var model) || slot.Index < 0 || slot.Index >= model.slots.Length) continue;

                SlimeEmotionData emotions = null;
                if (slot.Emotions != null)
                {
                    emotions = new SlimeEmotionData();
                    foreach (var emotion in slot.Emotions) emotions[emotion.Key] = emotion.Value;
                }
                model.slots[slot.Index] = new Ammo.Slot(slot.Id, slot.Count) { emotions = emotions };
            }
        }
    }
}
