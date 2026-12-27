using SRMultiplayer.Packets;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// A place where slimes ambush a player who walks in. The host rolls the dice and keeps the time until the next one, so two players
    /// meet it only once. The game that runs the area makes the slimes: no other may.
    /// </summary>
    public class NetworkSpawnerTrigger : MonoBehaviour
    {
        public int ID;
        public SpawnerTrigger Trigger;
        public NetworkRegion Region;

        /// <summary>The player here walked in.</summary>
        public void Enter()
        {
            if (!Trigger.spawner.CanSpawnSomething()) return;

            if (Globals.IsServer) SetOff();
            else new PacketSpawnerTrigger() { ID = ID }.Send();
        }

        /// <summary>Host only: what the game does then.</summary>
        public void SetOff()
        {
            var time = SRSingleton<SceneContext>.Instance.TimeDirector;
            if (!time.HasReached(Trigger.model.nextTriggerTime)) return;

            if (Randoms.SHARED.GetProbability(Trigger.chanceOfTrigger))
            {
                float factor = Trigger.spawner is DirectedSlimeSpawner ? SRSingleton<SceneContext>.Instance.ModDirector.SlimeCountFactor() : 1f;
                int count = Mathf.RoundToInt(Randoms.SHARED.GetInRange(Trigger.minSpawn, Trigger.maxSpawn + 1) * factor);
                if (Region.IsLocal) Spawn(count);
                else if (Globals.Players.TryGetValue(Region.Owner, out var owner)) new PacketSpawnerTrigger() { ID = ID, Count = count }.Send(owner);
            }
            Trigger.model.nextTriggerTime = time.HoursFromNow(Randoms.SHARED.GetInRange(0.5f, 1.5f) * Trigger.avgGameHoursBetweenTrigger);
        }

        public void Spawn(int count)
        {
            if (isActiveAndEnabled) StartCoroutine(Trigger.spawner.Spawn(count, Randoms.SHARED));
        }
    }
}
