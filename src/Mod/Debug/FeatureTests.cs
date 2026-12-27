#if DEBUG
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InControl;
using MonomiPark.SlimeRancher.Persist;
using SRMultiplayer.Features;
using TMPro;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test builds only: AutoTest's commands for what the mod adds to the game, and for its keys.
    /// </summary>
    public static class FeatureTests
    {
        private static SceneContext Scene => SRSingleton<SceneContext>.Instance;
        private static AutoSaveDirector Saves => SRSingleton<GameContext>.Instance.AutoSaveDirector;
        private static readonly Dictionary<HeldKey, PlayerAction> s_Held = new Dictionary<HeldKey, PlayerAction>();

        /// <summary>Runs the command and returns true, or returns false if it isn't one of these.</summary>
        public static bool Run(string[] a)
        {
            switch (a[0].ToLower())
            {
                case "hud": // the vacpack as the player has it: the slot in use, how many can be used, and what the HUD shows of each
                    {
                        var ammo = Scene.PlayerState.Ammo;
                        var ui = SRSingleton<AmmoSlotUI>.Instance;
                        AutoTest.Out($"hud at={ammo.GetSelectedAmmoIdx()} usable={ammo.GetUsableSlotCount()} max={ammo.GetSlotMaxCount(Identifiable.Id.PINK_SLIME, 0)} shown=" + string.Join(" ", ui.slots
                            .Where(s => s.anim.gameObject.activeInHierarchy)
                            .OrderBy(s => s.anim.transform.GetSiblingIndex())
                            .Select(s => $"{s.keyBinding.GetComponentInChildren<TMP_Text>(true).text}:{(s.icon.enabled ? s.label.text.Replace(' ', '_') : "-")}:{s.bar.currValue}/{s.bar.maxValue}")));
                        break;
                    }
                case "stow": // stow ID COUNT: suck this many up; prints how many went in
                    {
                        var id = (Identifiable.Id)System.Enum.Parse(typeof(Identifiable.Id), a[1]);
                        AutoTest.Out($"stow {a[1]} {Enumerable.Range(0, int.Parse(a[2])).Count(i => Scene.PlayerState.Ammo.MaybeAddToSlot(id, null))}");
                        break;
                    }
                case "emptyvac":
                    Scene.PlayerState.Ammo.Clear();
                    break;
                case "savedslots": // the vacpack in the newest file of this world, in the order it has there
                    {
                        string newest = Directory.GetFiles(((FileStorageProvider)Saves.StorageProvider).SavePath(), Saves.SavedGame.GetName() + "_*.sav").OrderBy(File.GetLastWriteTimeUtc).Last();
                        var game = new GameV12();
                        using (var file = File.OpenRead(newest)) game.Load(file);
                        AutoTest.Out("savedslots " + string.Join(" ", game.player.ammo[PlayerState.AmmoMode.DEFAULT].Select(s => s.count == 0 ? "-" : $"{s.id}x{s.count}")));
                        break;
                    }
                case "labstate": // what the terminal in Viktor's lab says to this player
                    AutoTest.Out($"labstate {SRSingleton<GlitchRegionHelper_Viktor>.Instance.activator.GetLinkState()}");
                    break;
                case "hold": // hold ACTION: press its key, a made-up one that takes the same way as a real one
                    {
                        var key = new HeldKey();
                        s_Held.Add(key, SRInput.GetAction(a[1]));
                        s_Held[key].AddBinding(key);
                        break;
                    }
                case "release": // let go of all of them
                    foreach (var key in s_Held) key.Value.RemoveBinding(key.Key);
                    s_Held.Clear();
                    break;
                case "bind": // bind ACTION KEY|none: choose this key for it in the controls menu and close the menu
                    SRInput.AddOrReplaceBinding(SRInput.GetAction(a[1]), new BindingV01() { action = a[1], primKey = (int)System.Enum.Parse(typeof(Key), a[2], true) });
                    Saves.SaveProfile();
                    AutoTest.Out("bind done");
                    break;
                case "firstkeys": // load the player's keys as if they had never played with the mod
                    {
                        var bindings = new BindingsV05();
                        Saves.ProfileManager.PullBindings(bindings, SRInput.Actions.Actions);
                        bindings.bindings.RemoveAll(b => b.action.StartsWith("SlimesTogether"));
                        Saves.ProfileManager.PushBindings(bindings, SRSingleton<GameContext>.Instance.InputDirector);
                        break;
                    }
                case "controls": // every line of the controls menus: what it's for and its keys
                    {
                        var menu = Object.Instantiate(SRSingleton<PauseMenu>.Instance.optionsUI).GetComponent<OptionsUI>();
                        menu.StartCoroutine(PrintKeys(menu));
                        break;
                    }
                default:
                    return false;
            }
            return true;
        }

        private static System.Collections.IEnumerator PrintKeys(OptionsUI menu)
        {
            yield return null;
            for (var part = menu.GetComponentInChildren<GamepadPanel>(true).transform; part != menu.transform; part = part.parent) part.gameObject.SetActive(true); // as its tab does
            yield return null;
            yield return null;
            foreach (var line in menu.GetComponentsInChildren<BindingLineUI>(true))
            {
                line.Refresh();
                AutoTest.Out($"control {(line.leftBtnMode == SRInput.ButtonType.GAMEPAD ? "pad" : "board")} {line.transform.Find("ActionText").GetComponent<TMP_Text>().text} = " +
                    string.Join(", ", new[] { line.leftBtn, line.rightBtn }.Where(b => b != null).Select(b => b.GetComponentInChildren<TMP_Text>(true).text)));
            }
            menu.Close();
            AutoTest.Out("controls done");
        }

        private class HeldKey : BindingSource
        {
            public override string Name => "Test";
            public override string DeviceName => "Test";
            public override InputDeviceClass DeviceClass => InputDeviceClass.Keyboard;
            public override InputDeviceStyle DeviceStyle => InputDeviceStyle.Unknown;
            public override BindingSourceType BindingSourceType => BindingSourceType.KeyBindingSource;
            public override float GetValue(InputDevice device) => 1f;
            public override bool GetState(InputDevice device) => true;
            public override bool Equals(BindingSource other) => ReferenceEquals(this, other);
            public override void Save(BinaryWriter writer) { }
            public override void Load(BinaryReader reader, ushort version) { }
        }
    }
}
#endif
