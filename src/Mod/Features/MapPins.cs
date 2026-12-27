using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using SRML.SR.SaveSystem.Data;
using SRMultiplayer.Packets;
using UnityEngine;

namespace SRMultiplayer.Features
{
    /// <summary>
    /// The pins the players put on the map. Everyone sees all of them, each player's in a color of their own, and they are saved with the world.
    /// The host decides: guests ask for a pin or its removal and hear what came of it.
    /// </summary>
    public static class MapPins
    {
        public class Pin
        {
            public float X, Y; // on the map's picture, from its top left corner
            public int Player; // the number of the one who placed it, which stands for their color
        }

        private class Saved
        {
            public List<Guid> Players = new List<Guid>();
            public List<Pin> Pins = new List<Pin>();
        }

        public static readonly Vector2 MapSize = new Vector2(6144, 3200);
        private const int Most = 500; // far more than anyone finds their way in
        private const string Key = "mapPins";

        private static readonly Dictionary<int, Pin> s_Pins = new Dictionary<int, Pin>();
        private static List<Guid> s_Players = new List<Guid>(); // host only: everyone who ever placed a pin here, in this order. It gives each their number
        private static int s_LastId;

        public static IReadOnlyDictionary<int, Pin> All => s_Pins;

        /// <summary>Goes up with every change.</summary>
        public static int Version { get; private set; }

        /// <summary>The player here places one.</summary>
        public static void Place(Vector2 at)
        {
            if (Globals.IsClient) new PacketMapPin() { X = at.x, Y = at.y }.Send();
            else Place(at, Globals.UserData.UUID);
        }

        /// <summary>The player here takes one away, their own or another's.</summary>
        public static void Remove(int id)
        {
            if (Globals.IsClient) new PacketMapPin() { ID = id, Removed = true }.Send();
            else if (Drop(id) && Globals.IsMultiplayer) new PacketMapPin() { ID = id, Removed = true }.SendToAll();
        }

        /// <summary>Host only.</summary>
        internal static void Place(Vector2 at, Guid player)
        {
            if (s_Pins.Count >= Most) return;
            if (!s_Players.Contains(player)) s_Players.Add(player);
            int id = ++s_LastId;
            Put(id, new Pin() { X = at.x, Y = at.y, Player = s_Players.IndexOf(player) });
            if (Globals.IsMultiplayer) Describe(id).SendToAll();
        }

        internal static void Put(int id, Pin pin)
        {
            s_Pins[id] = pin;
            Version++;
        }

        internal static bool Drop(int id)
        {
            Version++;
            return s_Pins.Remove(id);
        }

        internal static PacketMapPin Describe(int id) => new PacketMapPin() { ID = id, X = s_Pins[id].X, Y = s_Pins[id].Y, Player = s_Pins[id].Player };

        internal static void Clear()
        {
            s_Pins.Clear();
            s_Players.Clear();
            s_LastId = 0;
            Version++;
        }

        internal static void Save(CompoundDataPiece data) => data.SetValue(Key, JsonConvert.SerializeObject(new Saved() { Players = s_Players, Pins = s_Pins.OrderBy(p => p.Key).Select(p => p.Value).ToList() }));

        internal static void Load(CompoundDataPiece data)
        {
            Clear();
            if (!data.HasPiece(Key)) return;
            try
            {
                var saved = JsonConvert.DeserializeObject<Saved>(data.GetValue<string>(Key));
                s_Players = saved.Players;
                foreach (var pin in saved.Pins) Put(++s_LastId, pin);
            }
            catch (Exception ex)
            {
                SRMP.Log("Could not read the map pins of this world: " + ex);
                Clear();
            }
        }
    }
}
