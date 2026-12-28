using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InControl;
using SRMultiplayer.Networking;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>
    /// The AI player's hands: they press the buttons a player would, so everything it does goes through the game's own rules and everyone sees
    /// it. One thing is easier for it: its vacpack only takes what it wants, however much else is in front of it.
    /// </summary>
    public static class Hands
    {
        private const float GrabSeconds = 4, ShootSeconds = 2, FillSeconds = 20, SpraySeconds = 15, ChaseSeconds = 30;
        internal const float GrabFrom = 5, ItemSize = 0.4f; // metres
        private const float SprayFrom = 8, AtOpening = 3, BesideIt = 0.7f; // metres
        private const int Sides = 3; // from which it tries to get at something
        private const float ButtonSeconds = 0.45f; // a silo's button doesn't take more than one press in that time
        private const Identifiable.Id WaterId = Identifiable.Id.WATER_LIQUID;
        public const int EnoughWater = 10;

        /// <summary>A button of the game, pressed as far as Value says. It is among the action's keys like a real one.</summary>
        private class Button : BindingSource
        {
            public float Value;
            public override string Name => "AI player";
            public override string DeviceName => "AI player";
            public override InputDeviceClass DeviceClass => InputDeviceClass.Keyboard;
            public override InputDeviceStyle DeviceStyle => InputDeviceStyle.Unknown;
            public override BindingSourceType BindingSourceType => BindingSourceType.KeyBindingSource;
            public override float GetValue(InputDevice device) => Value;
            public override bool GetState(InputDevice device) => Value > 0;
            public override bool Equals(BindingSource other) => ReferenceEquals(this, other);
            public override void Save(BinaryWriter writer) { }
            public override void Load(BinaryReader reader, ushort version) { }
        }

        private static readonly Dictionary<PlayerAction, Button> s_Buttons = new Dictionary<PlayerAction, Button>();
        private static Func<GameObject, bool> s_Wants; // what the vacpack may take, or null

        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        internal static WeaponVacuum Vacpack => Scene.Player.GetComponentInChildren<WeaponVacuum>();
        public static Ammo Ammo => Scene.PlayerState.Ammo;

        public static int Water => Ammo.GetCount(WaterId);

        /// <summary>Whether the last of these did what it should.</summary>
        public static bool Done { get; private set; }

        public static void Press(PlayerAction action, float value = 1)
        {
            if (!s_Buttons.TryGetValue(action, out var button)) s_Buttons.Add(action, button = new Button());
            button.Value = value;
            if (value > 0 && !action.Bindings.Contains(button)) action.AddBinding(button); // loading the settings takes it out again
        }

        public static void Release(PlayerAction action) => Press(action, 0);

        public static void ReleaseAll()
        {
            foreach (var button in s_Buttons.Values) button.Value = 0;
            SwitchOff();
        }

        /// <summary>For silos and the like: whether they give things out when the vacpack is on in front of them.</summary>
        internal static bool Pulls { get; private set; }

        /// <summary>For the vacpack: whether it may take this.</summary>
        internal static bool Wants(GameObject item) => s_Wants != null && s_Wants(item);

        /// <summary>Whether the vacpack has room for one more of these.</summary>
        public static bool HasRoomFor(Identifiable.Id id) => RoomFor(id) > 0;

        /// <summary>How many more of these the vacpack takes. It has one slot for each kind.</summary>
        public static int RoomFor(Identifiable.Id id)
        {
            int slot = Ammo.GetAmmoIdx(id) ?? Enumerable.Range(0, Ammo.GetUsableSlotCount()).Where(i => Ammo.CouldAddToSlot(id, i, false)).DefaultIfEmpty(-1).First();
            return slot < 0 ? 0 : Ammo.GetSlotMaxCount(id, slot) - Ammo.GetSlotCount(slot);
        }

        /// <summary>What is in the vacpack, water aside.</summary>
        public static IEnumerable<Identifiable.Id> Carried => Ammo.Slots.Where(s => s != null && s.count > 0 && !Identifiable.IsLiquid(s.id)).Select(s => s.id);

        private static void SwitchOff()
        {
            Release(SRInput.Actions.vac);
            Pulls = false;
            s_Wants = null;
            var vacpack = Scene != null && Scene.Player != null ? Vacpack : null;
            if (vacpack != null && vacpack.held != null) vacpack.DropAllVacced(); // it would go on holding what is too large for it
        }

        /// <summary>Where this is, or null: someone has removed it.</summary>
        private static Vector3? PlaceOf(Component thing) => thing != null ? thing.transform.position : (Vector3?)null;

        private static readonly List<GameObject> s_Shot = new List<GameObject>(); // the last time it shot

        public static void OnShot(GameObject thing) => s_Shot.Add(thing);

        /// <summary>How many things it has ever taken with the vacpack.</summary>
        public static int Taken { get; private set; }

        /// <summary>Everything it carries, water aside.</summary>
        public static int Load => Ammo.Slots.Where(s => s != null && !Identifiable.IsLiquid(s.id)).Sum(s => s.count);

        /// <summary>Takes these, the nearest first, as long as there are any and it has room. What it can't walk to or doesn't get, it tries from another side.</summary>
        /// <param name="find">Looks for them again after each.</param>
        /// <param name="wanted">How many more it should take.</param>
        internal static IEnumerator TakeAll(Func<IEnumerable<NetworkActor>> find, Func<int> wanted)
        {
            for (int most = wanted(); most > 0; most = wanted())
            {
                var all = find().Where(actor => HasRoomFor((Identifiable.Id)actor.Ident)).ToList();
                var next = Surroundings.Nearest(all);
                if (next == null) yield break;
#if DEBUG
                SRMP.Log($"takes {next.name} at {next.transform.position}, has {Load}, wants {all.Count}", "AI");
#endif
                var also = new HashSet<GameObject>(all.Where(actor => actor != next && !Grows(actor)).OrderBy(actor => Vector3.Distance(actor.transform.position, next.transform.position)).Take(most - 1).Select(actor => actor.gameObject));
                yield return Take(next.gameObject, Never, also.Contains);
                var ends = new HashSet<Ways.Spot>();
                for (int side = 1; !Done && next != null && side < Sides; side++)
                {
                    var other = Body.Arrived ? OtherSideOf(next.gameObject) : null;
                    if (other != null) yield return Body.WalkTo(() => other.Value, BesideIt);
                    else if (!Body.Arrived) yield return Travel.To(next.transform.position, Ranch.RegionSetOf(next), ends); // there may be a way that isn't straight
                    else break;
                    if (next == null || !Body.Arrived) break; // there is nowhere to get at it from
                    yield return Take(next.gameObject, Never, also.Contains);
                }
                if (!Done && next != null) Surroundings.Avoid(next.gameObject);
            }
        }

        private static Vector3? OtherSideOf(GameObject item) => Paths.PlaceFor(item.transform.position, GrabFrom, Body.Position, ItemSize);

        /// <summary>Goes to where it can get at this from another side than it is standing at now, if there is such a place.</summary>
        internal static IEnumerator ChangeSides(GameObject item)
        {
            var other = item != null ? OtherSideOf(item) : null;
            if (other != null) yield return Body.WalkTo(() => other.Value, BesideIt);
        }

        private static bool Never() => false;

        // Pulled loose together with others, it would roll away
        private static bool Grows(NetworkActor actor) => actor.ResourceCycle != null && actor.ResourceCycle.model.state == ResourceCycle.State.RIPE;

        /// <summary>Walks up to the item and takes it with the vacpack.</summary>
        /// <param name="giveUp">Whether something else is more important now.</param>
        /// <param name="also">What else it takes if the vacpack catches it at the same time.</param>
        public static IEnumerator Take(GameObject item, Func<bool> giveUp, Func<GameObject, bool> also = null)
        {
            Done = false;
            float late = Time.time + ChaseSeconds;
            yield return Body.WalkTo(() => item != null ? item.transform.position : Body.Position, GrabFrom, () => item == null || giveUp() || Time.time > late, ItemSize);
            if (item == null || !Body.Arrived) yield break;

            var id = Identifiable.GetId(item);
            int had = Ammo.GetCount(id), load = Load;
            var caught = new HashSet<GameObject>();
            s_Wants = thing =>
            {
                if (thing != item && (also == null || !also(thing))) return false;
                caught.Add(thing);
                return true;
            };
            for (float until = Time.time + GrabSeconds; Time.time < until && HasRoomFor(id) && !giveUp();)
            {
                // What it has caught besides would be flung away if it stopped now
                var next = item != null ? item : caught.FirstOrDefault(thing => thing != null && thing.GetComponent<Vacuumable>().isCaptive());
                if (next == null) break;
                Body.LookAt(next.transform.position);
                if (Body.IsLookingAt(next.transform.position, 15)) Press(SRInput.Actions.vac);
                yield return null;
            }
            SwitchOff();
            yield return null;
            yield return null; // by then the vacpack has let go of everything else it caught
            var vacpack = Vacpack;
            for (float until = Time.time + 1; vacpack.animatingConsume.Any(thing => thing != null) && Time.time < until;) yield return null; // it still swallows the last
            Done = Ammo.GetCount(id) > had;
            Taken += Mathf.Max(0, Load - load);
#if DEBUG
            if (!Done && item != null)
            {
                var from = vacpack.vacOrigin.transform.position;
                var vac = item.GetComponent<Vacuumable>();
                SRMP.Log($"vacpack at {from} sees {(Physics.Raycast(from, item.transform.position - from, out var hit, vacpack.maxVacDist, -536887557) ? $"{hit.collider.name}/{LayerMask.LayerToName(hit.collider.gameObject.layer)} at {hit.distance:0.0} of {Vector3.Distance(from, item.transform.position):0.0}" : "nothing")}, enabled={vac.enabled} can={vac.canCapture()} captive={vac.isCaptive()} pending={vac.Pending} kinematic={item.GetComponent<Rigidbody>().isKinematic} caught={caught.Count} room={HasRoomFor(id)}", "AI");
            }
#endif
            if (!Done && item != null) SRMP.Log($"Couldn't take {item.name} at {item.transform.position} from {Body.Position}, looking {Vector3.Angle(Body.Forward, item.transform.position - Body.EyePosition):0} degrees past it", "AI");
        }

        /// <summary>Shoots some of what it carries at a place, which should be close.</summary>
        /// <param name="at">Null once there is nothing to shoot at any more.</param>
        public static IEnumerator Shoot(Identifiable.Id id, int count, Func<Vector3?> at)
        {
            Done = false;
            s_Shot.Clear();
            yield return Body.StandStill(); // or they would fly in the direction it's moving
            for (float until = Time.time + ShootSeconds; at() is Vector3 place && !Body.IsLookingAt(place, 4) && Time.time < until;)
            {
                Body.LookAt(place);
                yield return null;
            }
            int target = Mathf.Max(0, Ammo.GetCount(id) - count);
            for (float until = Time.time + ShootSeconds + count; at() is Vector3 place && Ammo.GetCount(id) > target && Time.time < until;)
            {
                Body.LookAt(place);
                if (Ammo.GetSelectedId() != id) Ammo.SetAmmoSlot(Ammo.GetAmmoIdx(id).Value);
                Press(SRInput.Actions.attack, Body.IsLookingAt(place, 10) ? 1 : 0);
                yield return null;
            }
            Release(SRInput.Actions.attack);
            Done = Ammo.GetCount(id) <= target;
            yield return null; // so that the button has been let go before it's pressed again
        }

        /// <summary>Goes to where it can shoot into the opening of a market or a refinery, which stand about in the open, and does so. If that goes wrong it tries from other places.</summary>
        private static IEnumerator ShootIntoOpen(Identifiable.Id id, int count, Component opening)
        {
            int rest = Ammo.GetCount(id) - count;
            var tried = new List<Vector3>();
            for (int side = 0; side < Sides && opening != null && Ammo.GetCount(id) > rest; side++)
            {
                var place = Paths.PlaceToShootFrom(opening.transform.position, GrabFrom, opening.GetComponent<Collider>().bounds.extents.y, tried);
                if (place != null) yield return Body.WalkAndStop(() => place.Value, BesideIt);
                else if (side == 0) yield return Body.WalkAndStop(() => PlaceOf(opening) ?? Body.Position, GrabFrom, Paths.ThingSize);
                else break;
                if (Body.Arrived && opening != null) yield return ShootInto(id, Ammo.GetCount(id) - rest, opening);
                if (place != null) tried.Add(place.Value);
            }
        }

        /// <summary>Shoots some of what it carries into an opening and takes up again what misses it: one that bounces off can lie in the way of the next ones.</summary>
        private static IEnumerator ShootInto(Identifiable.Id id, int count, Component opening)
        {
            var place = opening.transform.position;
            IEnumerable<NetworkActor> Missed() => s_Shot.Where(thing => thing != null).Select(thing => thing.GetComponent<NetworkActor>()).Where(Errands.IsFree);
            yield return Shoot(id, count, () => PlaceOf(opening));
            yield return 0.5f;
            var missed = Missed().ToList();
            if (missed.Count == 0) yield break;
            SRMP.Log($"{missed.Count} of {count} {id} missed {opening.name} at {place}: at {Body.Position}, looking {Vector3.Angle(Body.Forward, place - Body.EyePosition):0} degrees past it, they lie at {string.Join(" ", missed.Select(actor => actor.transform.position))}", "AI");
            yield return TakeAll(Missed, () => int.MaxValue);
        }

        /// <summary>Goes after a Tarr and shoots water at it until it is gone or the water is.</summary>
        public static IEnumerator Spray(GameObject tarr, Func<bool> giveUp)
        {
            for (float until = Time.time + SpraySeconds; tarr != null && Water > 0 && Time.time < until && !giveUp();)
            {
                yield return Body.WalkTo(() => tarr != null ? tarr.transform.position : Body.Position, SprayFrom, () => tarr == null || giveUp(), Paths.ThingSize);
                if (tarr == null || !Body.Arrived) break;
                yield return Shoot(WaterId, 1, () => tarr != null ? tarr.transform.position : (Vector3?)null);
            }
            Done = tarr == null;
        }

        /// <summary>The point of some water that is nearest to a place.</summary>
        internal static Vector3 PlaceIn(LiquidSource water, Vector3 to) =>
            water.TryGetComponent(out Collider collider) ? collider.bounds.ClosestPoint(to) : water.transform.position;

        /// <summary>Fills up the vacpack at some water.</summary>
        public static IEnumerator Fill(LiquidSource water, Func<bool> giveUp)
        {
            Done = false;
            yield return Body.WalkTo(() => water != null ? PlaceIn(water, Body.Position) : Body.Position, GrabFrom, () => water == null || giveUp());
            if (!Body.Arrived) yield break;

            int had = Water;
            var source = water.gameObject;
            s_Wants = thing => thing == source;
            for (float until = Time.time + FillSeconds; water != null && HasRoomFor(WaterId) && Time.time < until && !giveUp();)
            {
                var place = PlaceIn(water, Body.Position);
                Body.LookAt(place);
                if (Body.IsLookingAt(place, 15)) Press(SRInput.Actions.vac);
                yield return null;
            }
            SwitchOff();
            Done = Water > had;
        }

        // On the ground: some openings are as high as its head
        private static Vector3 InFrontOf(Transform opening) => Paths.Below(opening.position + opening.forward * AtOpening);

        /// <summary>Goes to a silo or something like it and presses its button until it's the turn of this slot. Done: it is.</summary>
        private static IEnumerator Open(DroneNetwork.StorageMetadata slot)
        {
            Done = false;
            if (slot.catcher == null) yield break;
            var opening = slot.catcher.transform;
            yield return Body.WalkAndStop(() => opening != null ? InFrontOf(opening) : Body.Position, 1.5f);
            if (!Body.Arrived || opening == null) yield break;
            var button = slot.storage.GetComponentsInChildren<SiloStorageActivator>().FirstOrDefault(b => b.siloCatcher == slot.catcher);
            for (int presses = 0; button != null && slot.catcher != null && slot.catcher.slotIdx != slot.index && presses < button.siloSlotUIs.Count; presses++)
            {
                Body.LookAt(button.transform.position);
                yield return ButtonSeconds;
                button.Activate();
            }
            Done = slot.catcher != null && slot.catcher.slotIdx == slot.index;
        }

        /// <summary>Shoots some of what it carries into a silo or something like it.</summary>
        public static IEnumerator Put(Identifiable.Id id, int count, DroneNetwork.StorageMetadata slot)
        {
            yield return Open(slot);
            if (!Done) yield break;
            int before = slot.count;
            yield return ShootInto(id, count, slot.catcher);
            Done = slot.catcher != null && slot.count > before;
        }

        /// <summary>Shoots some of what it carries into a refinery.</summary>
        public static IEnumerator Refine(Identifiable.Id id, int count, SiloCatcher refinery)
        {
            Done = false;
            int before = Scene.GadgetDirector.GetRefineryCount(id);
            yield return ShootIntoOpen(id, count, refinery);
            Done = Scene.GadgetDirector.GetRefineryCount(id) > before;
        }

        /// <summary>Sells some of what it carries.</summary>
        public static IEnumerator Sell(Identifiable.Id id, int count, ScorePlort market)
        {
            Done = false;
            int had = Ammo.GetCount(id);
            yield return ShootIntoOpen(id, count, market);
            Done = Ammo.GetCount(id) < had; // the money doesn't tell whether it was sold: a player may be spending some
        }

        /// <summary>Shoots some of what it carries over the walls of a corral or a coop, to this place in it.</summary>
        public static IEnumerator Throw(Identifiable.Id id, Vector3 to, float from, int count = 1)
        {
            Done = false;
            yield return Body.WalkTo(() => to, from);
            if (Body.Arrived) yield return Shoot(id, count, () => to + Vector3.up);
        }

        /// <summary>Takes some of what a silo or something like it holds. Done: it got at least one.</summary>
        public static IEnumerator TakeOut(Identifiable.Id id, int count, DroneNetwork.StorageMetadata slot)
        {
            yield return Open(slot);
            if (!Done) yield break;

            var opening = slot.catcher.transform;
            int stock = slot.count, had = Ammo.GetCount(id);
            s_Wants = item => Identifiable.GetId(item) == id;
            for (float until = Time.time + ShootSeconds + count; opening != null && Ammo.GetCount(id) < had + count && HasRoomFor(id) && Time.time < until;)
            {
                Body.LookAt(opening.position);
                if (Pulls && stock - slot.count >= count) until = Time.time + ShootSeconds; // the last ones are on their way
                Pulls = stock - slot.count < count;
                if (Body.IsLookingAt(opening.position, 10)) Press(SRInput.Actions.vac);
                yield return null;
            }
            SwitchOff();
            yield return null;
            Done = Ammo.GetCount(id) > had;
        }

        /// <summary>Takes a slime that is too large for the vacpack, carries it in front of it and shoots it at a place.</summary>
        /// <param name="giveUp">Whether it should leave it alone after all, as long as it doesn't have it.</param>
        public static IEnumerator Carry(GameObject slime, Vector3 to, float from, Func<bool> giveUp)
        {
            Done = false;
            yield return Body.WalkTo(() => slime != null ? slime.transform.position : Body.Position, GrabFrom, () => slime == null || giveUp(), Paths.ThingSize);
            if (slime == null || !Body.Arrived || giveUp())
            {
                if (slime != null) SRMP.Log($"Couldn't get to {slime.name} at {slime.transform.position}: at {Body.Position}, arrived={Body.Arrived}, no longer needed={giveUp()}", "AI");
                yield break;
            }

            var vacpack = Vacpack;
            s_Wants = item => item == slime;
            for (float until = Time.time + GrabSeconds; slime != null && vacpack.held != slime && Time.time < until;)
            {
                Body.LookAt(slime.transform.position);
                if (Body.IsLookingAt(slime.transform.position, 15)) Press(SRInput.Actions.vac);
                yield return null;
            }
            if (slime != null && vacpack.held == slime)
            {
                yield return Body.WalkTo(() => to, from, () => slime == null || vacpack.held != slime);
                for (float until = Time.time + ShootSeconds; Body.Arrived && vacpack.held == slime && Time.time < until;)
                {
                    Body.LookAt(to + Vector3.up);
                    if (Body.IsLookingAt(to + Vector3.up, 4)) Press(SRInput.Actions.attack);
                    yield return null;
                }
                Done = Body.Arrived && slime != null && vacpack.held != slime;
            }
            if (!Done && slime != null) SRMP.Log($"Couldn't carry {slime.name} to {to}: it is at {slime.transform.position}, at {Body.Position}, arrived={Body.Arrived}, held={vacpack.held == slime}", "AI");
            Release(SRInput.Actions.attack);
            SwitchOff();
            yield return null;
        }
    }
}
