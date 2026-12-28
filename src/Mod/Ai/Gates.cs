using System;
using System.Linq;
using MonomiPark.SlimeRancher.Regions;
using UnityEngine;
using Progress = ProgressDirector.ProgressType;

namespace SRMultiplayer.Ai
{
    /// <summary>
    /// The gates in the middle of an area and on the ranch, and what lies behind them: with a jetpack one could get around some of them, but the AI
    /// player doesn't go where the players haven't opened the way. Whether they can get to an area at all, the game knows: ZoneDirector.HasAccessToZone.
    /// </summary>
    internal static class Gates
    {
        private sealed class Gate
        {
            private readonly Func<bool> m_IsOpen;
            private readonly Func<Vector3, bool> m_IsBehind;
            private readonly string[] m_Parts;
            private Region[] m_Regions = new Region[0];

            /// <param name="isBehind">Within those parts, as some of them begin in front of the gate and others reach over there.</param>
            /// <param name="parts">The parts of the world that are behind it, by the names of their cells.</param>
            public Gate(Func<bool> isOpen, Func<Vector3, bool> isBehind, params string[] parts)
            {
                m_IsOpen = isOpen;
                m_IsBehind = isBehind;
                m_Parts = parts;
            }

            public bool Bars(Vector3 place) => !m_IsOpen() && m_IsBehind(place) && Regions.Any(region => region.bounds.Contains(place));

            private Region[] Regions
            {
                get
                {
                    if (m_Regions.Length == 0 || m_Regions[0] == null) // another world has been loaded since
                        m_Regions = ZoneDirector.zones.Values.SelectMany(zone => zone.GetComponentsInChildren<CellDirector>(true)).Where(cell => m_Parts.Contains(cell.name)).Select(cell => cell.GetComponent<Region>()).ToArray();
                    return m_Regions;
                }
            }
        }

        private static readonly Gate[] s_Gates =
        {
            // The ranch
            new Gate(() => Has(Progress.UNLOCK_OVERGROWTH), at => 0.9f * (at.x - 46.9f) - 0.3f * (at.z + 102.2f) < 0, "cellRanch_PassageOvergrowth", "cellRanch_Overgrowth"),
            new Gate(() => Has(Progress.UNLOCK_GROTTO), at => -0.9f * (at.x - 162.3f) + 0.5f * (at.z + 133.9f) < 0, "cellRanch_PassageGrotto", "cellRanch_Grotto"),
            new Gate(() => Has(Progress.UNLOCK_LAB), at => -0.3f * (at.x - 130.1f) + 0.9f * (at.z + 216.7f) < 0, "cellRanch_PassageLab", "cellRanch_Lab"),
            new Gate(() => Has(Progress.UNLOCK_DOCKS), at => 0.4f * (at.x + 67.9f) + 0.9f * (at.z + 235.6f) < 0, "cellRanch_PassageDocks", "cellRanch_Docks"),

            // The Dry Reef: the beach, from which a teleporter goes to Ring Island. The Overgrowth leads there too
            new Gate(() => IsOpen("door1089650386") || Has(Progress.UNLOCK_OVERGROWTH), at => at.z < 14.6f, "cellReef_SandTrap", "cellReef_Beach", "cellReef_RingIsland"),

            // The Ancient Ruins: all but the terrace where the switch is, and the end of the temple
            new Gate(() => IsPressed("switch0397448800"), at => at.y < 14 || at.x > 85 || at.z > (at.x < 57 ? 583.1f : 611.2f),
                "cellRuins_SwitchGate", "cellRuins_CollapsedPlazaEntrance", "cellRuins_CollapsedPlazaGarden", "cellRuins_WaterHall", "cellRuins_Undergrove", "cellRuins_ShatteredBridge", "cellRuins_Overpass",
                "cellRuins_Outflow", "cellRuins_ArchTower", "cellRuins_BeaconTower", "cellRuins_Canal", "cellRuins_CanalBridge", "cellRuins_WaystationBridge", "cellRuins_WaystationTemple", "cellRuins_TempleExitTeleporter"),
            new Gate(() => IsOpen("door0268859430"), at => at.z > 980.2f, "cellRuins_WaystationTemple", "cellRuins_TempleExitTeleporter"),

            // The Glass Desert: either of two gates leads to its southern half, and a switch from there to its end
            new Gate(() => IsOpen("door0093257359") || IsOpen("door1605973474"), at => at.x > -60 || at.z < 451.4f,
                "cellDesert_Bridges", "cellDesert_SandBridge", "cellDesert_MountainPass", "cellDesert_AshSink", "cellDesert_WindingValley", "cellDesert_ValleyEnd", "cellDesert_SnakingPassage", "cellDesert_Tower", "cellDesert_TitanicValley",
                "cellDesert_RuinsEntrance", "cellDesert_RuinsEnd", "cellDesert_SunkenCourt", "cellDesert_SunkenTunnel", "cellDesert_SunkenTunnelExit", "cellDesert_LastBridge", "cellDesert_EndSteps", "cellDesert_HobsonEndTemple"),
            new Gate(() => IsPressed("switch1897603446"), at => at.z < -49.3f, "cellDesert_EndSteps", "cellDesert_HobsonEndTemple")
        };

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;

        /// <summary>Whether no closed gate is between this place and the players.</summary>
        public static bool AreOpenTo(Vector3 place) => !s_Gates.Any(gate => gate.Bars(place));

        private static bool Has(Progress progress) => Scene.ProgressDirector.HasProgress(progress);

        // Three rewards from Ogden, Mochi or Viktor open the plots at their place
        private const int RewardsForPlots = 3;

        /// <param name="id">Of a door, of the switch that opens one, or whose rewards do.</param>
        public static bool IsOpen(string id) => id.StartsWith("switch") ? IsPressed(id) : id.EndsWith("_REWARDS") ? Scene.ProgressDirector.GetProgress((Progress)Enum.Parse(typeof(Progress), id)) >= RewardsForPlots : Scene.GameModel.AllDoors().TryGetValue(id, out var model) && model.state == AccessDoor.State.OPEN;

        private static bool IsPressed(string id) => Scene.GameModel.AllSwitches().TryGetValue(id, out var model) && model.state == SwitchHandler.State.DOWN;
    }
}
