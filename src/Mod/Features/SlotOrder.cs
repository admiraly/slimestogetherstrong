using System;
using System.Collections.Generic;

namespace SRMultiplayer.Features
{
    /// <summary>
    /// Where the vacpack's slots are. The vacpack has two more than in the original game. In memory they come before the slot for water, as the
    /// game takes the last slot for that. In the save they come after it, where the game without the mod ignores them.
    /// </summary>
    public static class SlotOrder
    {
        public const int Normal = 4, Extra = 2;
        public const int Water = Normal + Extra; // also how many can be used without the water slot
        public const int Count = Water + 1;

        /// <summary>The slots of a save, also of one without the extra ones.</summary>
        public static T[] FromSave<T>(IReadOnlyList<T> saved)
        {
            var slots = new T[Count];
            for (int i = 0; i < Math.Min(saved.Count, Count); i++) slots[InMemory(i)] = saved[i];
            return slots;
        }

        public static List<T> ToSave<T>(IReadOnlyList<T> slots)
        {
            var saved = new List<T>(Count);
            for (int i = 0; i < Count; i++) saved.Add(slots[InMemory(i)]);
            return saved;
        }

        private static int InMemory(int saved) => saved < Normal ? saved : saved == Normal ? Water : saved - 1;
    }
}
