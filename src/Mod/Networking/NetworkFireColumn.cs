using SRMultiplayer.Packets;
using System.Collections.Generic;
using System.Linq;
using MonomiPark.SlimeRancher.Regions;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>A place in the desert where fire comes out of the ground during a firestorm. The host decides where and when, everyone near sees it.</summary>
    public class NetworkFireColumn : MonoBehaviour
    {
        public int ID;
        public FireColumn Column;
        public NetworkRegion Region;

        private double m_EndTime; // host only: also when the column isn't loaded there

        private static List<Region> s_Found = new List<Region>();

        public bool IsBurning => !SRSingleton<SceneContext>.Instance.TimeDirector.HasReached(m_EndTime);

        /// <summary>Host only: the column starts to burn.</summary>
        public void Announce()
        {
            m_EndTime = SRSingleton<SceneContext>.Instance.TimeDirector.HoursFromNow(Column.lifetimeHrs);
            new PacketFireColumnActivate() { ID = ID, EndTime = m_EndTime }.Send();
        }

        /// <summary>Host only: this player has come near a burning column.</summary>
        public void ShowTo(NetworkPlayer player)
        {
            if (player.IsLocal) Burn(m_EndTime);
            else new PacketFireColumnActivate() { ID = ID, EndTime = m_EndTime }.Send(player);
        }

        public void Burn(double endTime)
        {
            if (SRSingleton<SceneContext>.Instance.TimeDirector.HasReached(endTime)) return;

            Column.ActivateFire();
            Column.endOfLifeTime = endTime;
        }

        /// <summary>
        /// Host only: the game has let a column near the host burn. This does the same for the guests in other parts of the desert, once for
        /// those who are in the same one, so everyone meets as much fire as alone.
        /// </summary>
        public static void BurnNearGuests(FirestormActivator storm)
        {
            var regions = SRSingleton<SceneContext>.Instance.RegionRegistry;
            var served = new HashSet<Region>(storm.member.regions);
            foreach (var guest in Globals.Players.Values)
            {
                if (guest.IsLocal || !guest.HasLoaded || !regions.regionsTrees.ContainsKey(guest.CurrentRegionSet)) continue;

                var position = guest.transform.position;
                regions.GetContaining(guest.CurrentRegionSet, ref s_Found, position);
                s_Found.RemoveAll(r => r.GetComponent<FirestormController>() == null);
                if (s_Found.Any(served.Contains)) continue;

                served.UnionWith(s_Found);
                var near = Globals.FireColumns.Values.Where(c => s_Found.Contains(c.Region.Region) && !c.Column.IsInOasis() && !c.IsBurning)
                    .ToDictionary(c => c, c => 1f / Mathf.Max(0.1f, (c.transform.position - position).sqrMagnitude)); // as the game weighs them
                var column = Randoms.SHARED.Pick(near, null);
                if (column == null) continue;

                if (column.Column.isActiveAndEnabled) column.Column.ActivateFire();
                else column.Announce();
            }
        }
    }
}
