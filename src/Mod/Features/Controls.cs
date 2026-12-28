using System;
using System.Collections.Generic;
using System.Linq;
using InControl;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SRMultiplayer.Features
{
    /// <summary>
    /// The mod's own actions. They are among the game's: its controls menus show them, for the keyboard, the mouse and controllers, and it keeps
    /// what the player chose with its own keys. Without the mod the game skips them.
    /// </summary>
    public static class Controls
    {
        /// <summary>The second extra vacpack slot, and the water slot. The first extra slot is on the game's key for slot 5.</summary>
        public static PlayerAction Slot6 { get; private set; }
        public static PlayerAction Slot7 { get; private set; }
        public static PlayerAction Chat { get; private set; }
        public static PlayerAction Storage { get; private set; }
        public static PlayerAction Ping { get; private set; }
        public static PlayerAction AiPlayer { get; private set; }
        public static PlayerAction MapPin { get; private set; }
        public static PlayerAction TeleportHome { get; private set; }
        public static PlayerAction TeleportToFriend { get; private set; }

        /// <summary>
        /// The actions that only do something while the map is open. In a set of their own, they can be on a button that does something else
        /// outside of it: the game takes a button from every other action of the set when the player chooses it.
        /// </summary>
        private class MapActions : PlayerActionSet { }

        private static MapActions s_Map;

        private static readonly Dictionary<PlayerAction, string> s_Labels = new Dictionary<PlayerAction, string>();
        private static readonly Dictionary<PlayerAction, InputControlType> s_Buttons = new Dictionary<PlayerAction, InputControlType>(); // the first of an action's default buttons on controllers
        private static readonly Dictionary<PlayerAction, KeyState> s_States = new Dictionary<PlayerAction, KeyState>();

        private class KeyState
        {
            public int Frame;
            public bool IsDown, WasDown;
        }

        internal static void Create()
        {
            s_Map = new MapActions() { ListenOptions = SRInput.Actions.ListenOptions }; // the controls menu listens to these
            Slot6 = Add("SlimesTogetherSlot6", null, SRInput.Actions, new KeyBindingSource(Key.Key6));
            Slot7 = Add("SlimesTogetherSlot7", null, SRInput.Actions, new KeyBindingSource(Key.Key7));
            Chat = Add("SlimesTogetherChat", "Chat", SRInput.Actions, new KeyBindingSource(Key.Return));
            Storage = Add("SlimesTogetherStorage", "Storage Overview", SRInput.Actions, new KeyBindingSource(Key.Tab), InputControlType.Back, InputControlType.Select, InputControlType.TouchPadButton); // the same button on different controllers
            Ping = Add("SlimesTogetherPing", "Ping", SRInput.Actions, new KeyBindingSource(Key.V), InputControlType.DPadLeft);
            AiPlayer = Add("SlimesTogetherAiPlayer", "AI Player", SRInput.Actions, new KeyBindingSource(Key.C)); // on a controller every button is taken: it's in the pause menu, or on a button the player chooses
            MapPin = Add("SlimesTogetherMapPin", "Map Pin", s_Map, new MouseBindingSource(Mouse.RightButton), InputControlType.Action1);
            TeleportHome = Add("SlimesTogetherTeleportHome", "Teleport Home (Map)", s_Map, new KeyBindingSource(Key.H), InputControlType.Action3);
            TeleportToFriend = Add("SlimesTogetherTeleportToFriend", "Teleport to Friend (Map)", s_Map, new KeyBindingSource(Key.F), InputControlType.Action4);
        }

        private static PlayerAction Add(string name, string label, PlayerActionSet set, BindingSource key, params InputControlType[] buttons)
        {
            var action = new PlayerAction(name, set);
            action.AddDefaultBinding(key);
            foreach (var button in buttons) action.AddDefaultBinding(button);
            if (buttons.Length > 0) s_Buttons.Add(action, buttons[0]);
            s_Labels.Add(action, label);
            return action;
        }

        /// <summary>
        /// Adds the mod's lines to a controls menu while the game makes its own: the slots after the game's last one, the others at the end.
        /// </summary>
        internal static void AddLines(string after, MessageBundle texts, Action<string, PlayerAction> addLine)
        {
            if (after == "key.slot_5")
            {
                addLine(MessageUtil.Taint(texts.Get(after).Replace("5", "6")), Slot6);
                addLine(MessageUtil.Taint(texts.Get(after).Replace("5", "7")), Slot7);
            }
            else if (after == "key.pedia")
            {
                foreach (var action in s_Labels.Where(a => a.Value != null)) addLine(MessageUtil.Taint(action.Value), action.Key);
            }
        }

        /// <summary>The map's actions, to be saved with the game's own.</summary>
        internal static IEnumerable<PlayerAction> OnMap => s_Map.Actions;

        internal static PlayerAction Find(string name) => s_Labels.Keys.FirstOrDefault(a => a.Name == name);

        internal static void ResetOnMap(params BindingSourceType[] types) => s_Map.ResetForTypes(types);

        /// <summary>
        /// The player's keys have been loaded. Where they never chose a key for one of the mod's actions, its default must not take a key that
        /// they already use for something else.
        /// </summary>
        internal static void OnKeysLoaded(ICollection<string> chosen)
        {
            foreach (var action in s_Labels.Keys.Where(a => !chosen.Contains(a.Name)))
            {
                foreach (var binding in action.Bindings.ToList())
                {
                    if (action.Owner.Actions.Any(other => other != action && other != SRInput.Actions.accept && other.HasBinding(binding))) action.RemoveBinding(binding); // accept: does nothing in this game
                }
            }
        }

        /// <summary>Whether it was pressed in this frame, also in a menu, where the game only looks at its own menu keys. Ask in every frame.</summary>
        public static bool WasPressed(PlayerAction action) => Read(action, out var state) && state.IsDown && !state.WasDown;

        /// <summary>Whether it was let go of in this frame, see WasPressed.</summary>
        public static bool WasReleased(PlayerAction action) => Read(action, out var state) && !state.IsDown && state.WasDown;

        public static bool IsHeld(PlayerAction action)
        {
            Read(action, out var state);
            return state.IsDown;
        }

        /// <summary>Whether what the player pressed or let go of in this frame does something in every menu, such as moving on to the next button.</summary>
        internal static bool IsForMenus()
        {
            var menus = SRInput.PauseActions;
            return new[] { menus.submit, menus.cancel, menus.menuUp, menus.menuDown, menus.menuLeft, menus.menuRight }.Any(action => action.WasPressed || action.WasReleased);
        }

        private static bool IsTyping
        {
            get
            {
                var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                return selected != null && ((selected.TryGetComponent(out TMP_InputField field) && field.isFocused) || (selected.TryGetComponent(out InputField old) && old.isFocused));
            }
        }

        private static bool Read(PlayerAction action, out KeyState state)
        {
            if (!s_States.TryGetValue(action, out state)) s_States.Add(action, state = new KeyState() { Frame = -1 });
            if (state.Frame != Time.frameCount)
            {
                bool isDown = false, defaultButtons = false, seenButton = false;
                foreach (var binding in action.Bindings)
                {
                    if (binding is DeviceBindingSource button)
                    {
                        // The game only knows an action's first button. Once the player has chosen another one, the rest of the defaults no longer count
                        if (!seenButton) defaultButtons = s_Buttons.TryGetValue(action, out var first) && button.Control == first;
                        else if (!defaultButtons) continue;
                        seenButton = true;
                    }
                    isDown |= binding.GetState(InputManager.ActiveDevice) && !IsForOthers(binding);
                }
                state.WasDown = state.Frame == Time.frameCount - 1 ? state.IsDown : isDown;
                state.IsDown = isDown;
                state.Frame = Time.frameCount;
            }
            return !TabByMenuKeys.disabledForBinding && !IsTyping; // disabledForBinding: the player is choosing a key
        }

        /// <summary>Tab together with Alt changes the window, and together with Shift it opens Steam's overlay.</summary>
        private static bool IsForOthers(BindingSource binding) =>
            binding is KeyBindingSource key && key.Control.GetInclude(0) == Key.Tab &&
            (Input.GetKey(KeyCode.LeftAlt) || ((Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && SteamManager.Initialized && Steamworks.SteamUtils.IsOverlayEnabled()));

        /// <summary>What the player has to press, as the game writes it, or null if they chose none.</summary>
        public static string KeyName(PlayerAction action)
        {
            string key = InputDirector.UsingGamepad() ? SRInput.GetButtonKey(action, SRInput.ButtonType.GAMEPAD) : null;
            key = key ?? SRInput.GetButtonKey(action, SRInput.ButtonType.PRIMARY) ?? SRInput.GetButtonKey(action, SRInput.ButtonType.SECONDARY);
            return key == null ? null : XlateKeyText.XlateKey(key);
        }
    }
}
