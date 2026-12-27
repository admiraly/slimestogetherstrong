using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    public class NetworkAmmo : Ammo
    {
        public static Dictionary<string, NetworkAmmo> All = new Dictionary<string, NetworkAmmo>();

        public string ID;
        public SiloStorage Silo;

        public NetworkAmmo(SiloStorage silo, HashSet<Identifiable.Id> potentialAmmo, int numSlots, int usableSlots, Predicate<Identifiable.Id>[] slotPreds, Func<Identifiable.Id, int, int> slotMaxCountFunction) : base(potentialAmmo, numSlots, usableSlots, slotPreds, slotMaxCountFunction)
        {
            Silo = silo;
            var landplotLocation = GetInParent<LandPlotLocation>(silo.gameObject);
            if (landplotLocation != null)
            {
                ID = landplotLocation.id;
            }
            else
            {
                ID = GetInParent<GadgetSite>(silo.gameObject).id;
            }
            ID += "-" + silo.name;

            All[ID] = this;
        }

        /// <summary>Host only: tells a guest what the slot holds. The guest changed its own copy before it knew what others had done to the slot.</summary>
        public void SendSlot(int slot, NetworkPlayer player)
        {
            new PacketLandPlotSiloAmmoClear()
            {
                ID = ID,
                Type = (byte)Silo.type,
                Slot = slot
            }.Send(player);
            if (Slots[slot] != null)
            {
                new PacketLandPlotSiloAmmoAdd()
                {
                    ID = ID,
                    Type = (byte)Silo.type,
                    Ident = (ushort)Slots[slot].id,
                    Slot = slot,
                    Count = Slots[slot].count,
                    Overflow = true,
                    Emotions = Slots[slot].emotions
                }.Send(player);
            }
        }

        /// <summary>Host only: puts items that didn't fit back into the world, in front of the storage.</summary>
        public void GiveBack(Identifiable.Id id, int slot, int count)
        {
            GiveBack(id, Silo.GetComponentsInChildren<SiloCatcher>(true).OrderByDescending(c => c.slotIdx == slot).First().transform, count);
        }

        /// <summary>Host only: puts items that didn't fit back into the world, in front of this opening of a storage.</summary>
        public static void GiveBack(Identifiable.Id id, Transform opening, int count)
        {
            var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(id);
            var regionSet = opening.gameObject.GetInParent<Region>().setId;
            Globals.Announce(() =>
            {
                for (int i = 0; i < count; i++)
                {
                    SRBehaviour.InstantiateActor(prefab, regionSet, opening.position + opening.forward * 2f, opening.rotation);
                }
            });
        }

        private T GetInParent<T>(GameObject obj)
        {
            var cmp = obj.GetComponent<T>();
            if(cmp != null)
            {
                return cmp;
            }
            if(obj.transform.parent != null)
            {
                return GetInParent<T>(obj.transform.parent.gameObject);
            }
            return default(T);
        }
    }
}
