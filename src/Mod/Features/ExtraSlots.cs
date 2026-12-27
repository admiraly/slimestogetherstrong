using System;
using System.Linq;
using InControl;
using UnityEngine;
using UnityEngine.UI;

namespace SRMultiplayer.Features
{
    /// <summary>The two extra slots of the vacpack, which work like the four normal ones. See SlotOrder for where they are.</summary>
    public static class ExtraSlots
    {
        /// <summary>What each slot takes: no liquid, and only liquid in the last one.</summary>
        public static readonly Predicate<Identifiable.Id>[] Accepted =
            Enumerable.Repeat(PlayerState.PLAYER_AMMO_PREDS.First(), SlotOrder.Water).Concat(new[] { PlayerState.PLAYER_AMMO_PREDS.Last() }).ToArray();

        /// <summary>Shows them: copies of the fourth slot, before the one for water.</summary>
        internal static void AddTo(AmmoSlotUI ui)
        {
            var fourth = ui.slots[SlotOrder.Normal - 1];
            var water = ui.slots.Last();
            var slots = ui.slots.ToList();
            for (int i = SlotOrder.Normal; i < SlotOrder.Water; i++) slots.Insert(i, Copy(fourth, i));
            ui.slots = slots.ToArray();

            var row = (RectTransform)ui.transform; // it only centres what fits into it
            float width = fourth.label.transform.parent.GetComponent<LayoutElement>().preferredWidth + ui.GetComponent<HorizontalLayoutGroup>().spacing;
            row.sizeDelta += new Vector2(SlotOrder.Extra * width, 0f);

            SetKey(water, Controls.Slot7);
            SetKey(slots[SlotOrder.Normal], SRInput.Actions.slot5);
            SetKey(slots[SlotOrder.Normal + 1], Controls.Slot6);

            ui.lastSlotCounts = new int[slots.Count];
            ui.lastSlotMaxAmmos = new int[slots.Count];
            ui.lastSlotIds = new Identifiable.Id[slots.Count];
        }

        private static AmmoSlotUI.Slot Copy(AmmoSlotUI.Slot original, int index)
        {
            var from = original.label.transform.parent; // the whole slot, as for the game
            var to = UnityEngine.Object.Instantiate(from.gameObject, from.parent).transform;
            to.name = "Ammo Slot " + (index + 1);
            to.SetSiblingIndex(from.GetSiblingIndex() + index - SlotOrder.Normal + 1);

            Transform Same(Transform part) => part == from ? to : Same(part.parent).GetChild(part.GetSiblingIndex());
            T SamePart<T>(T part) where T : Component => Same(part.transform).GetComponent<T>();
            return new AmmoSlotUI.Slot()
            {
                icon = SamePart(original.icon),
                bar = SamePart(original.bar),
                anim = SamePart(original.anim),
                back = SamePart(original.back),
                front = SamePart(original.front),
                label = SamePart(original.label),
                keyBinding = Same(original.keyBinding.transform).gameObject
            };
        }

        private static void SetKey(AmmoSlotUI.Slot slot, PlayerAction action)
        {
            var text = slot.keyBinding.GetComponentInChildren<XlateKeyText>(true);
            text.inputKey = action.Name;
            if (text.bundle != null) text.OnKeysChanged(); // otherwise it does so once it has its texts
        }

        /// <summary>The keys for the slots the game doesn't know. It has just looked at its own.</summary>
        internal static void SelectByKey(WeaponVacuum vacpack)
        {
            int slot = Controls.Slot6.WasPressed ? SlotOrder.Normal + 1 : Controls.Slot7.WasPressed ? SlotOrder.Water : -1;
            if (slot < 0 || !vacpack.player.Ammo.SetAmmoSlot(slot)) return;

            vacpack.PlayTransientAudio(vacpack.vacAmmoSelectCue);
            vacpack.vacAnimator.SetTrigger(vacpack.animSwitchSlotsId);
        }
    }
}
