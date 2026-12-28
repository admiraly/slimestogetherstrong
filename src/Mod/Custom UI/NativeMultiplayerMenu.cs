using Lidgren.Network;
using SRMultiplayer.Networking;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SRMultiplayer
{
    /// <summary>
    /// The Multiplayer screen in the game's own main and pause menus. Built from a copy of the
    /// Options screen so it gets the game's panel, fonts, sounds and controller navigation.
    /// </summary>
    public static class NativeMultiplayerMenu
    {
        public const string Label = "Multiplayer";
        public const string InternetPlayHelp = "https://github.com/admiraly/slimestogetherstrong#playing-over-the-internet";

        /// <summary>Set when a save is picked from the main menu's Host list; MultiplayerUI hosts once it loads.</summary>
        public static bool HostWhenLoaded;

        /// <summary>A hidden copy of the game's own text field (the New Game name box), kept for every menu.</summary>
        public static GameObject FieldTemplate { get; private set; }

        public static string PortInUse(int port) =>
            $"Couldn't host on port {port}: another program (or another copy of the game) is using it. Pick another port.";

        public static Button CloneButton(Button template, Transform parent, string label, UnityAction onClick)
        {
            var go = Object.Instantiate(template.gameObject, parent, false);
            go.name = "SRMP_" + label;
            go.SetActive(true);
            foreach (var x in go.GetComponentsInChildren<XlateText>(true)) Object.DestroyImmediate(x);
            foreach (var x in go.GetComponentsInChildren<InitSelected>(true)) Object.DestroyImmediate(x);
            var b = go.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(onClick);
            var text = go.GetComponentInChildren<TMP_Text>();
            text.richText = false; // game and player names come from the network
            text.text = label;
            return b;
        }

        /// <summary>Links each active selectable to the one above and below, as the game's OptionsUI.SetupVertNav does.</summary>
        public static void LinkVertically(IList<Selectable> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var nav = items[i].navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = i > 0 ? items[i - 1] : null;
                nav.selectOnDown = i < items.Count - 1 ? items[i + 1] : null;
                items[i].navigation = nav;
            }
        }

        public static void LinkColumn(Transform column) =>
            LinkVertically(column.GetComponentsInChildren<Selectable>(false).Where(s => s.IsActive()).ToList());

        /// <summary>
        /// Keeps a hidden copy of the game's text field so the Multiplayer screen can show text fields in the
        /// pause menu too, where the game has none to copy. Called from the main menu, which every game passes.
        /// </summary>
        public static void CacheFieldTemplate(GameObject source)
        {
            if (FieldTemplate != null || source == null) return;
            var holder = new GameObject("SlimesTogetherStrong_Templates");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            FieldTemplate = Object.Instantiate(source, holder.transform, false);
            FieldTemplate.name = "SRMP_FieldTemplate";
            foreach (var x in FieldTemplate.GetComponentsInChildren<InitSelected>(true)) Object.DestroyImmediate(x);
            foreach (var x in FieldTemplate.GetComponentsInChildren<XlateText>(true)) Object.DestroyImmediate(x);
        }

        public static MultiplayerScreen Open(GameObject optionsPrefab) => ColumnScreen.Open<MultiplayerScreen>(optionsPrefab, Label);

        public static void ShowError(string text)
        {
            var dialog = SRSingleton<GameContext>.Instance.UITemplates.CreateErrorDialog(MessageUtil.Taint(text));
            var pause = SRSingleton<PauseMenu>.Instance;
            if (pause != null && pause.gameObject.activeInHierarchy && !ColumnScreen.IsOpen) pause.WaitFor(dialog);
        }

        public static void Confirm(string text, Action onConfirm) =>
            SRSingleton<GameContext>.Instance.UITemplates.CreateConfirmDialog(MessageUtil.Taint(text), () => onConfirm());

        public static void HostSave(GameData.Summary save)
        {
            HostWhenLoaded = true;
            SRSingleton<GameContext>.Instance.AutoSaveDirector.BeginLoad(save.name, save.saveName, () =>
            {
                HostWhenLoaded = false;
                ShowError("Couldn't load that save.");
            });
        }

        public static string DefaultUsername() => "Rancher" + UnityEngine.Random.Range(1000, 10000);

        /// <summary>This computer's IPv4 addresses on its networks (LAN, and VPNs such as Tailscale or Radmin), best first.</summary>
        public static List<string> LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                var routed = NetUtility.GetMyAddress(out IPAddress mask);
                if (routed != null && !IPAddress.IsLoopback(routed)) list.Add(routed.ToString());
            }
            catch (Exception) { }
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (Directory.Exists($"/sys/class/net/{ni.Name}/bridge")) continue; // for containers and virtual machines on this PC
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        var a = ua.Address;
                        if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a)) continue;
                        var s = a.ToString();
                        if (s.StartsWith("169.254.") || list.Contains(s)) continue; // link-local: no one can reach it
                        list.Add(s);
                    }
                }
            }
            catch (Exception) { }
            return list;
        }
    }

    /// <summary>The last few hosts this player joined, so they can join again with one press.</summary>
    public static class RecentHosts
    {
        private const string Key = "SRMP_RecentHosts";
        private const int Max = 5;

        public struct Host { public string Name, Address, Code; }

        public static List<Host> All() =>
            PlayerPrefs.GetString(Key, "").Split('\n').Select(l => l.Split('|')).Where(p => p.Length == 3)
                .Select(p => new Host { Name = p[0], Address = p[1], Code = p[2] }).ToList();

        public static void Remember(string name, string address, string code)
        {
            if (string.IsNullOrEmpty(address)) return;
            name = (name ?? address).Replace("|", "").Replace("\n", "");
            // One entry per host: the same game reached at another address replaces the old one.
            var list = All().Where(h => h.Address != address && h.Name != name).Take(Max - 1).ToList();
            list.Insert(0, new Host { Name = name, Address = address, Code = code });
            PlayerPrefs.SetString(Key, string.Join("\n", list.Select(h => h.Name + "|" + h.Address + "|" + h.Code)));
        }
    }

    public class MultiplayerScreen : ColumnScreen
    {
        public static MultiplayerScreen Current { get; private set; }

        private enum Page { Home, Host, Join }

        private Page m_Page;
        private bool m_ShowAddress;

        // What's typed in each field. Kept here so a page rebuild doesn't lose it.
        private string m_NameText, m_HostText, m_JoinPortText, m_CodeText, m_HostPortText;
        private TMP_Text m_NameHint, m_JoinHint, m_HostPortHint;

        protected override void Prepare()
        {
            Current = this;
            m_NameText = Globals.Username;
            m_HostText = Settings.JoinHost;
            m_JoinPortText = Settings.JoinPort.ToString(CultureInfo.InvariantCulture);
            m_CodeText = JoinCode.Format(Settings.JoinCode);
            m_HostPortText = Settings.HostPort.ToString(CultureInfo.InvariantCulture);

            if (Levels.isMainMenu()) SRSingleton<NetworkClient>.Instance.SendDiscoverMessage();
        }

        public override bool Closeable() => SRSingleton<SceneContext>.Instance == null || base.Closeable();

        public override void OnCancelPressed()
        {
            if (OtherDialogOpen()) return;
            if (m_Page != Page.Home) { Show(Page.Home); return; }
            base.OnCancelPressed();
        }

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            base.OnDestroy();
        }

        // ErrorUI isn't a BaseUI, so it's looked up on its own.
        private bool OtherDialogOpen() => FindObjectsOfType<ErrorUI>().Length > 0 || FindObjectsOfType<ConfirmUI>().Any(b => b != this);

        /// <summary>Everything the page shows apart from typed text; the page is rebuilt when it changes.</summary>
        protected override string StateKey()
        {
            var client = SRSingleton<NetworkClient>.Instance;
            var server = NetworkServer.Instance;
            bool home = m_Page == Page.Home && Levels.isMainMenu();
            return string.Join("|", m_Page, Globals.IsServer, server.OnlyHere, Globals.IsClient, home ? client.LocalGames.Count : 0, client.IsJoining,
                string.Join(",", Globals.Players.Values.Select(p => p?.Username)), server.PortMapping, server.PublicAddress,
                server.Port, m_ShowAddress, NetworkServer.UPnPEnabled);
        }

        /// <summary>Switches page; Update rebuilds next frame, so a button never destroys itself mid-click.</summary>
        private void Show(Page page)
        {
            m_Page = page;
            Deselect();
        }

        protected override void Fill()
        {
            m_NameHint = m_JoinHint = m_HostPortHint = null;

            if (Levels.isMainMenu())
            {
                if (m_Page == Page.Host) HostPage();
                else if (m_Page == Page.Join) JoinPage();
                else HomePage();
            }
            else if (Globals.IsServer && !NetworkServer.Instance.OnlyHere) HostingPage();
            else if (Globals.IsClient) GuestPage();
            else NotHostingPage();
            // Both players need the same build; this is where they compare it.
            if (m_Page == Page.Home) Text("Slimes Together Strong " + Globals.Version);
        }

        // ---------------------------------------------------------------- pages

        private void HomePage()
        {
            UsernameField();
            Button("Host a game", () => Show(Page.Host));
            Button("Join a game", () => Show(Page.Join));

            Text("Games on your network");
            var client = SRSingleton<NetworkClient>.Instance;
            if (client.IsJoining)
            {
                Text("Joining...");
                return;
            }
            foreach (var game in client.LocalGames.Take(4))
                Button($"{game.Name} ({Settings.FormatAddress(game.IP, game.Port)})", () => JoinKnown(game.IP, game.Port, game.Name, RecentHosts.All().FirstOrDefault(h => h.Address == Settings.FormatAddress(game.IP, game.Port)).Code ?? Settings.JoinCode));
            if (client.LocalGames.Count == 0) Text("No games found on your network.");
            Button("Search again", client.SendDiscoverMessage);

            var recent = RecentHosts.All();
            if (recent.Count > 0) Text("Recent games");
            foreach (var host in recent) Button($"{host.Name} ({host.Address})", () => JoinRecent(host));
        }

        private void JoinPage()
        {
            var client = SRSingleton<NetworkClient>.Instance;
            Text("Joining as " + Globals.Username);
            Text("Host's IP address");
            Field("SRMP_Address", m_HostText, "e.g. 192.168.1.20", s => m_HostText = s, InputField.ContentType.Standard, 255);
            Text("Port");
            Field("SRMP_Port", m_JoinPortText, Settings.DefaultPort.ToString(CultureInfo.InvariantCulture), s => m_JoinPortText = s, InputField.ContentType.IntegerNumber, 5);
            Text("Join code (the host sees it on their Multiplayer screen)");
            Field("SRMP_Code", m_CodeText, "ABCD-EFGH", s => m_CodeText = s, InputField.ContentType.Standard, 16);
            if (client.IsJoining) Text("Joining...");
            else Button("Join", Join).name = "SRMP_Join";
            m_JoinHint = Text("");
            Button("Back", () => Show(Page.Home));
        }

        private void HostPage()
        {
            Text("Hosting as " + Globals.Username);
            HostPortField();
            UPnPButton();
            var saves = SRSingleton<GameContext>.Instance.AutoSaveDirector.AvailableGamesByGameName()
                .Select(g => g.Value.OrderByDescending(s => s.saveTimestamp).First())
                .Where(s => !s.isInvalid)
                .OrderByDescending(s => s.saveTimestamp).Take(8).ToList();
            if (saves.Count == 0) Text("You have no saves yet. Start a new game first, then host it from the pause menu.");
            else Text("Pick a save to host. Friends can join once it loads.");
            foreach (var save in saves) Button($"{save.displayName}, day {save.day + 1}", () =>
            {
                if (!EnsureUsername() || !HostPortValid()) return;
                NativeMultiplayerMenu.HostSave(save);
            });
            Button("Back", () => Show(Page.Home));
        }

        private void NotHostingPage()
        {
            UsernameField();
            HostPortField();
            Button("Host this game", StartHosting);
            UPnPButton();
        }

        private void HostingPage()
        {
            var server = NetworkServer.Instance;
            string port = server.Port.ToString(CultureInfo.InvariantCulture);
            Text($"You're hosting as {Globals.Username} on UDP port {port}.");
            Text($"Join code: {JoinCode.Format(Settings.HostCode)}");

            var lan = NativeMultiplayerMenu.LocalAddresses();
            if (lan.Count > 0)
            {
                Text("Friends on your network (or the same VPN) join with:");
                foreach (var ip in lan.Take(3)) Text($"    IP {ip}    port {port}");
            }

            switch (server.PortMapping)
            {
                case PortMapper.MappingStatus.Trying:
                    Text("Asking your router to open the port for the internet (UPnP)...");
                    break;
                case PortMapper.MappingStatus.Open:
                    Text("Your router opened the port: friends can join over the internet.");
                    if (server.PublicAddress != null)
                    {
                        if (m_ShowAddress) Text($"    IP {server.PublicAddress}    port {port}");
                        Button(m_ShowAddress ? "Hide public IP" : "Show public IP", () => m_ShowAddress = !m_ShowAddress).name = "SRMP_ShowAddress";
                    }
                    break;
                default:
                    Text(server.PortMapping == PortMapper.MappingStatus.Off
                        ? $"UPnP is off. For friends over the internet, forward UDP port {port} on your router to this PC, or use a VPN like Tailscale."
                        : $"Your router didn't open the port. If this PC has a firewall, let UDP port {port} in and host again. Otherwise, for friends over the internet, forward that port on your router to this PC, or use a VPN like Tailscale.");
                    Button("Playing over the internet (help)", () => Application.OpenURL(NativeMultiplayerMenu.InternetPlayHelp));
                    break;
            }

            Text("Players");
            var guests = Globals.Players.Values.Where(p => p != null && !p.IsLocal && p.UUID != Ai.AiHost.PlayerId).ToList(); // the AI player has a menu of its own
            if (guests.Count == 0) Text("No one has joined yet.");
            foreach (var player in guests)
                Button("Kick " + player.Username, () => NativeMultiplayerMenu.Confirm($"Kick {player.Username} from the game?",
                    () => player.Connection?.Disconnect("kicked")));
            Button("Stop hosting", () => NativeMultiplayerMenu.Confirm("Stop hosting? Everyone else goes back to the main menu.",
                Ai.AiHost.Instance.StopHosting));
        }

        private void GuestPage()
        {
            Text($"You're playing as {Globals.Username} in someone else's game.");
            Text("Players");
            foreach (var player in Globals.Players.Values.Where(p => p != null && !p.IsLocal)) Text(player.Username);
            Button("Leave game", () =>
            {
                Close();
                SRSingleton<PauseMenu>.Instance.Quit();
            });
        }

        // ---------------------------------------------------------------- shared rows

        private void UsernameField()
        {
            Text("Your username (shown over your head and in chat)");
            Field("SRMP_Username", m_NameText, "Username", s =>
            {
                m_NameText = s;
                bool ok = Settings.TrySetUsername(s);
                if (m_NameHint != null) m_NameHint.text = ok ? "" : Settings.UsernameRules;
            }, InputField.ContentType.Standard, Settings.MaxUsernameLength);
            m_NameHint = Text(Settings.IsValidUsername(m_NameText?.Trim()) ? "" : Settings.UsernameRules);
        }

        private void HostPortField()
        {
            Text("Port to host on (UDP)");
            Field("SRMP_HostPort", m_HostPortText, Settings.DefaultPort.ToString(CultureInfo.InvariantCulture), s =>
            {
                m_HostPortText = s;
                bool ok = Settings.TryParsePort(s, out int port);
                if (ok) Settings.HostPort = port;
                if (m_HostPortHint != null) m_HostPortHint.text = ok ? "" : "The port must be a number from 1 to 65535.";
            }, InputField.ContentType.IntegerNumber, 5);
            m_HostPortHint = Text("");
        }

        private void UPnPButton() =>
            Button("Open the port on my router (UPnP): " + (NetworkServer.UPnPEnabled ? "On" : "Off"), () => NetworkServer.UPnPEnabled = !NetworkServer.UPnPEnabled).name = "SRMP_UPnP";

        // ---------------------------------------------------------------- actions

        private bool EnsureUsername()
        {
            if (Settings.IsValidUsername(Globals.Username)) return true;
            NativeMultiplayerMenu.ShowError("Pick a username first. " + Settings.UsernameRules);
            Show(Page.Home);
            return false;
        }

        private bool HostPortValid()
        {
            if (Settings.TryParsePort(m_HostPortText, out int port)) { Settings.HostPort = port; return true; }
            NativeMultiplayerMenu.ShowError("The port must be a number from 1 to 65535.");
            return false;
        }

        private void StartHosting()
        {
            if (!EnsureUsername() || !HostPortValid()) return;
            m_ShowAddress = false;
            if (!NetworkServer.Instance.StartServer(Settings.HostPort))
                NativeMultiplayerMenu.ShowError(NativeMultiplayerMenu.PortInUse(Settings.HostPort));
        }

        private void Join()
        {
            if (!EnsureUsername()) return;
            if (!Settings.TryParsePort(m_JoinPortText, out int fieldPort))
            {
                if (m_JoinHint != null) m_JoinHint.text = "The port must be a number from 1 to 65535.";
                return;
            }
            // "host:port" typed in the address box wins over the port box.
            if (!Settings.TryParseAddress(m_HostText, fieldPort, out string host, out int port))
            {
                if (m_JoinHint != null) m_JoinHint.text = "Type the host's IP address, for example 192.168.1.20.";
                return;
            }
            string code = JoinCode.Normalize(m_CodeText);
            if (!JoinCode.IsValid(code))
            {
                if (m_JoinHint != null) m_JoinHint.text = $"Type the host's {JoinCode.Length}-character join code.";
                return;
            }
            Settings.JoinHost = host;
            Settings.JoinPort = port;
            SRSingleton<NetworkClient>.Instance.Join(host, port, code);
        }

        private void JoinRecent(RecentHosts.Host recent)
        {
            if (Settings.TryParseAddress(recent.Address, Settings.DefaultPort, out string host, out int port))
                JoinKnown(host, port, recent.Name, recent.Code);
        }

        /// <summary>Joins right away if the code is known. Either way the Join page opens filled in, so a missing or changed code can be typed there.</summary>
        private void JoinKnown(string host, int port, string name, string code)
        {
            if (!EnsureUsername()) return;
            m_HostText = host;
            m_JoinPortText = port.ToString(CultureInfo.InvariantCulture);
            m_CodeText = JoinCode.Format(code ?? "");
            Show(Page.Join);
            if (JoinCode.IsValid(code)) SRSingleton<NetworkClient>.Instance.Join(host, port, code, name);
        }

        // ---------------------------------------------------------------- building blocks

        /// <summary>A text field: a copy of the game's own (from the New Game screen), or a plain one if that's missing.</summary>
        private InputField Field(string name, string value, string placeholder, Action<string> onChanged, InputField.ContentType type, int limit)
        {
            InputField field = NativeMultiplayerMenu.FieldTemplate != null
                ? Instantiate(NativeMultiplayerMenu.FieldTemplate, m_Column).GetComponent<InputField>()
                : PlainField();
            field.gameObject.name = name;
            Size(field.transform, ButtonSize.x, ButtonSize.y * 1.3f);
            field.onValueChanged = new InputField.OnChangeEvent();
            field.onEndEdit = new InputField.SubmitEvent();
            field.onValidateInput = null;
            field.contentType = type;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = limit;
            field.gameObject.SetActive(true);
            field.text = value ?? "";
            if (field.placeholder is Text legacy) legacy.text = placeholder;
            else if (field.placeholder is TMP_Text tmp) tmp.text = placeholder;
            if (field.textComponent != null) field.textComponent.supportRichText = false;
            field.onValueChanged.AddListener(s => onChanged(s));
            return field;
        }

        /// <summary>Fallback text field built from scratch, used only if the game's field couldn't be copied.</summary>
        private InputField PlainField()
        {
            var go = new GameObject("SRMP_PlainField", typeof(RectTransform), typeof(Image), typeof(InputField), typeof(LayoutElement));
            go.transform.SetParent(m_Column, false);
            go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.9f);
            var font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            Text MakeText(string childName, Color color)
            {
                var child = new GameObject(childName, typeof(RectTransform), typeof(Text));
                child.transform.SetParent(go.transform, false);
                var r = (RectTransform)child.transform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = new Vector2(12, 6);
                r.offsetMax = new Vector2(-12, -6);
                var t = child.GetComponent<Text>();
                t.font = font;
                t.fontSize = 26;
                t.color = color;
                t.alignment = TextAnchor.MiddleLeft;
                t.supportRichText = false;
                return t;
            }

            var field = go.GetComponent<InputField>();
            field.textComponent = MakeText("Text", Color.black);
            field.placeholder = MakeText("Placeholder", new Color(0f, 0f, 0f, 0.4f));
            return field;
        }
    }
}
