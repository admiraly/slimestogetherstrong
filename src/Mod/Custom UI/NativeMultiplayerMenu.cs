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

        public static MultiplayerScreen Open(GameObject optionsPrefab)
        {
            var go = Object.Instantiate(optionsPrefab);
            go.name = "SRMP_MultiplayerUI";
            // Immediately, so PauseMenu.WaitFor finds our BaseUI and not the one being removed.
            Object.DestroyImmediate(go.GetComponent<OptionsUI>());
            var main = go.transform.Find("MainPanel");
            Object.DestroyImmediate(main.Find("TabsPanel").gameObject);
            var content = main.Find("ContentPanel");
            var other = content.Find("OtherPanel");
            foreach (var child in content.Cast<Transform>().Where(c => c != other).ToList()) Object.DestroyImmediate(child.gameObject);
            other.gameObject.SetActive(true);
            // The tab area is gone: let the content fill the window under the title.
            Stretch(content, MultiplayerScreen.Margin, MultiplayerScreen.TitleSpace);
            Stretch(other, 0, 0);
            Stretch(other.Find("MiscPanel"), 0, 0);

            var close = main.Find("CloseButton").GetComponent<Button>();
            var screen = go.AddComponent<MultiplayerScreen>();
            close.onClick = new Button.ButtonClickedEvent();
            close.onClick.AddListener(screen.Close);
            screen.Init(main.Find("Title").GetComponent<TMP_Text>(), other.Find("MiscPanel"));
            return screen;
        }

        private static void Stretch(Transform t, float margin, float top)
        {
            var r = (RectTransform)t;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(margin, margin);
            r.offsetMax = new Vector2(-margin, -top);
        }

        public static void ShowError(string text)
        {
            var dialog = SRSingleton<GameContext>.Instance.UITemplates.CreateErrorDialog(MessageUtil.Taint(text));
            var pause = SRSingleton<PauseMenu>.Instance;
            if (pause != null && pause.gameObject.activeInHierarchy && MultiplayerScreen.Current == null) pause.WaitFor(dialog);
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

    public class MultiplayerScreen : BaseUI
    {
        public static MultiplayerScreen Current { get; private set; }

        // Canvas units: space kept for the title, and the margin round the content.
        public const float TitleSpace = 90, Margin = 30;
        private const float MinWidth = 640, ColumnPadding = 24;

        private enum Page { Home, Host, Join }

        private Page m_Page;
        private Transform m_Column, m_Templates;
        private Button m_ButtonTemplate;
        private TMP_Text m_LabelTemplate;
        private string m_State;
        private bool m_ShowAddress;

        // What's typed in each field. Kept here so a page rebuild doesn't lose it.
        private string m_NameText, m_HostText, m_JoinPortText, m_CodeText, m_HostPortText;
        private TMP_Text m_NameHint, m_JoinHint, m_HostPortHint;

        public void Init(TMP_Text title, Transform column)
        {
            Current = this;
            foreach (var x in title.GetComponents<XlateText>()) DestroyImmediate(x);
            title.text = NativeMultiplayerMenu.Label;
            m_Column = column;
            var layout = column.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.padding = new RectOffset((int)ColumnPadding, (int)ColumnPadding, (int)ColumnPadding, (int)ColumnPadding);

            // Keep one button and one label to copy from, then clear the column.
            m_Templates = new GameObject("SRMP_Templates").transform;
            m_Templates.SetParent(transform, false);
            m_Templates.gameObject.SetActive(false);
            m_ButtonTemplate = Instantiate(column.Find("ResetProfileButton").gameObject, m_Templates).GetComponent<Button>();
            m_LabelTemplate = Instantiate(column.Find("TutorialsRow/Text").gameObject, m_Templates).GetComponent<TMP_Text>();
            foreach (var x in m_LabelTemplate.GetComponents<XlateText>()) DestroyImmediate(x);
            m_LabelTemplate.alignment = TextAlignmentOptions.Left;
            m_LabelTemplate.enableWordWrapping = true;

            m_NameText = Globals.Username;
            m_HostText = Settings.JoinHost;
            m_JoinPortText = Settings.JoinPort.ToString(CultureInfo.InvariantCulture);
            m_CodeText = JoinCode.Format(Settings.JoinCode);
            m_HostPortText = Settings.HostPort.ToString(CultureInfo.InvariantCulture);

            if (Levels.isMainMenu()) SRSingleton<NetworkClient>.Instance.SendDiscoverMessage();
            Rebuild();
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

        public override void Update()
        {
            base.Update();
            // Never rebuild under a player who is typing: the field (and its caret) would be destroyed.
            if (StateKey() != m_State && !Typing()) Rebuild();
        }

        private bool Typing() => m_Column.GetComponentsInChildren<InputField>().Any(f => f.isFocused);

        /// <summary>Everything the page shows apart from typed text; the page is rebuilt when it changes.</summary>
        private string StateKey()
        {
            var client = SRSingleton<NetworkClient>.Instance;
            var server = NetworkServer.Instance;
            bool home = m_Page == Page.Home && Levels.isMainMenu();
            return string.Join("|", m_Page, Globals.IsServer, Globals.IsClient, home ? client.LocalGames.Count : 0, client.IsJoining,
                string.Join(",", Globals.Players.Values.Select(p => p?.Username)), server.PortMapping, server.PublicAddress,
                server.Port, m_ShowAddress, NetworkServer.UPnPEnabled);
        }

        /// <summary>Switches page; Update rebuilds next frame, so a button never destroys itself mid-click.</summary>
        private void Show(Page page)
        {
            m_Page = page;
        }

        private void Rebuild()
        {
            m_State = StateKey();
            var selected = EventSystem.current?.currentSelectedGameObject;
            string selectedName = selected != null && selected.transform.IsChildOf(m_Column) ? selected.name : null;
            foreach (var child in m_Column.Cast<Transform>().ToList()) DestroyImmediate(child.gameObject);
            m_NameHint = m_JoinHint = m_HostPortHint = null;

            if (Levels.isMainMenu())
            {
                if (m_Page == Page.Host) HostPage();
                else if (m_Page == Page.Join) JoinPage();
                else HomePage();
            }
            else if (Globals.IsServer) HostingPage();
            else if (Globals.IsClient) GuestPage();
            else NotHostingPage();
            // Both players need the same build; this is where they compare it.
            if (m_Page == Page.Home) Text("Slimes Together Strong " + Globals.Version);

            LinkPage();
            var keep = selectedName == null ? null : m_Column.GetComponentsInChildren<Selectable>().FirstOrDefault(s => s.name == selectedName);
            // As in the game's own screens: with a pad, the input module selects InitSelected.Current when nothing is selected.
            var first = m_Column.GetComponentsInChildren<Selectable>().FirstOrDefault(s => s.IsActive());
            if (first != null) first.gameObject.AddComponent<InitSelected>();
            if (keep != null) EventSystem.current?.SetSelectedGameObject(keep.gameObject);
            FitWindow();
        }

        /// <summary>Sizes the window to the page, like the game's own small dialogs, instead of the Options screen's size.</summary>
        private void FitWindow()
        {
            var column = (RectTransform)m_Column;
            LayoutRebuilder.ForceRebuildLayoutImmediate(column);
            var main = (RectTransform)column.parent.parent.parent; // MiscPanel / OtherPanel / ContentPanel / MainPanel
            main.anchorMin = main.anchorMax = new Vector2(0.5f, 0.5f);
            float width = Mathf.Max(MinWidth, LayoutUtility.GetPreferredWidth(column) + 2 * Margin);
            float height = TitleSpace + LayoutUtility.GetPreferredHeight(column) + Margin;
            var canvas = (RectTransform)main.root;
            if (canvas != null && canvas.rect.height > 0) height = Mathf.Min(height, canvas.rect.height - 20);
            main.sizeDelta = new Vector2(width, height);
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
            var guests = Globals.Players.Values.Where(p => p != null && !p.IsLocal).ToList();
            if (guests.Count == 0) Text("No one has joined yet.");
            foreach (var player in guests)
                Button("Kick " + player.Username, () => NativeMultiplayerMenu.Confirm($"Kick {player.Username} from the game?",
                    () => player.Connection?.Disconnect("kicked")));
            Button("Stop hosting", () => NativeMultiplayerMenu.Confirm("Stop hosting? Everyone else goes back to the main menu.",
                () => NetworkServer.Instance.StopHosting()));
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

        /// <summary>
        /// Up and down move between the column's items; rows with several controls keep left and right inside the row.
        /// </summary>
        private void LinkPage()
        {
            var groups = m_Column.Cast<Transform>()
                .Select(c => c.GetComponentsInChildren<Selectable>(false).Where(s => s.IsActive()).ToList())
                .Where(g => g.Count > 0).ToList();
            for (int i = 0; i < groups.Count; i++)
            {
                var above = i > 0 ? groups[i - 1][0] : null;
                foreach (var s in groups[i])
                {
                    var nav = s.navigation;
                    nav.mode = Navigation.Mode.Explicit;
                    nav.selectOnUp = above;
                    nav.selectOnDown = i < groups.Count - 1 ? groups[i + 1][0] : null;
                    nav.selectOnLeft = nav.selectOnRight = null;
                    s.navigation = nav;
                }
            }
        }

        private Button Button(string label, UnityAction onClick) =>
            NativeMultiplayerMenu.CloneButton(m_ButtonTemplate, m_Column, label, onClick);

        private TMP_Text Text(string text)
        {
            var t = Instantiate(m_LabelTemplate.gameObject, m_Column).GetComponent<TMP_Text>();
            t.gameObject.SetActive(true);
            t.richText = false;
            t.text = text;
            return t;
        }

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

        private Vector2 ButtonSize => ((RectTransform)m_ButtonTemplate.transform).rect.size;

        /// <summary>The column doesn't size its children, so anything new gets its size set here.</summary>
        private static void Size(Transform t, float width, float height)
        {
            ((RectTransform)t).sizeDelta = new Vector2(width, height);
            var le = t.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            le.flexibleHeight = 0;
        }
    }
}
