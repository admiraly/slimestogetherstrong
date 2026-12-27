using UnityEngine;
using SRMultiplayer;
using SRMultiplayer.Features;
using UnityEngine.SceneManagement;
using System.Globalization;
using SRMultiplayer.Networking;

/// <summary>
/// Shows connection errors in the game's own dialogs, hosts a save picked on the main menu once it loads,
/// and draws a small fallback panel (F4, unless changed in the controls) with the username, IP and port, in case the Multiplayer screen
/// in the menus can't be used.
/// </summary>
public class MultiplayerUI : SRSingleton<MultiplayerUI>
{
    private Rect windowRect = new Rect(Screen.width - 320, 20, 300, 380);
    private Vector2 playersScroll = Vector2.zero;
    private bool visible; // the Multiplayer screen in the menus replaces this panel; a key shows it
    private float hostAt = -1;
    private ConnectError error;
    private string errorMessage;

    private string username, ipaddress, joinPort, joinCode, hostPort;

    public enum ConnectError
    {
        None,
        Kicked,
        Message
    }

    public override void Awake()
    {
        base.Awake();

        Globals.Username = Settings.Username;
        if (!Settings.IsValidUsername(Globals.Username))
        {
            Globals.Username = NativeMultiplayerMenu.DefaultUsername();
            Settings.Username = Globals.Username;
        }
        username = Globals.Username;
        ipaddress = Settings.JoinHost;
        joinPort = Settings.JoinPort.ToString(CultureInfo.InvariantCulture);
        joinCode = JoinCode.Format(Settings.JoinCode);
        hostPort = Settings.HostPort.ToString(CultureInfo.InvariantCulture);
    }

    private void Update()
    {
        ShowPendingError();
        HostPickedSave();

        if (Controls.WasPressed(Controls.Panel))
        {
            visible = !visible;
            username = Globals.Username;
        }
    }

    private void OnGUI()
    {
        if (!visible || SceneManager.GetActiveScene().buildIndex < 2) return;
        windowRect.x = Mathf.Clamp(windowRect.x, 0, Mathf.Max(0, Screen.width - windowRect.width));
        windowRect.y = Mathf.Clamp(windowRect.y, 0, Mathf.Max(0, Screen.height - windowRect.height));
        windowRect = GUILayout.Window(0x4D53, windowRect, Window, "Slimes Together Strong " + Globals.Version + (Controls.KeyName(Controls.Panel) is string key ? $" ({key})" : ""));
    }

    private void Window(int id)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("Username", GUILayout.Width(70));
        username = GUILayout.TextField(username ?? "", Settings.MaxUsernameLength);
        GUILayout.EndHorizontal();
        if (username != Globals.Username && !Settings.TrySetUsername(username))
            GUILayout.Label(Settings.UsernameRules);

        GUILayout.Space(10);
        if (Globals.IsServer)
        {
            GUILayout.Label("Hosting on UDP port " + NetworkServer.Instance.Port);
            GUILayout.Label("Join code: " + JoinCode.Format(Settings.HostCode));
            foreach (var ip in NativeMultiplayerMenu.LocalAddresses()) GUILayout.Label("  LAN: " + ip + ":" + NetworkServer.Instance.Port);
            if (NetworkServer.Instance.PublicAddress != null) GUILayout.Label("  Internet (UPnP): " + NetworkServer.Instance.PublicAddress + ":" + NetworkServer.Instance.Port);
            PlayersGUI(true);
            if (GUILayout.Button("Stop hosting")) NetworkServer.Instance.StopHosting();
        }
        else if (Globals.IsClient)
        {
            GUILayout.Label("Connected as a guest");
            PlayersGUI(false);
        }
        else if (Levels.isMainMenu())
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("IP", GUILayout.Width(70));
            ipaddress = GUILayout.TextField(ipaddress ?? "", 255);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Port", GUILayout.Width(70));
            joinPort = GUILayout.TextField(joinPort ?? "", 5);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Join code", GUILayout.Width(70));
            joinCode = GUILayout.TextField(joinCode ?? "", 16);
            GUILayout.EndHorizontal();

            var client = SRSingleton<NetworkClient>.Instance;
            if (client.IsJoining) GUILayout.Label("Joining...");
            else if (GUILayout.Button("Join"))
            {
                string code = JoinCode.Normalize(joinCode);
                if (!JoinCode.IsValid(code)) ConnectResponse(ConnectError.Message, $"Type the host's {JoinCode.Length}-character join code.");
                else if (Settings.TryParsePort(joinPort, out int port) && Settings.TryParseAddress(ipaddress, port, out string host, out port))
                {
                    Settings.JoinHost = host;
                    Settings.JoinPort = port;
                    client.Join(host, port, code);
                }
                else ConnectResponse(ConnectError.Message, "Type the host's IP address and a port from 1 to 65535.");
            }
        }
        else
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Host port", GUILayout.Width(70));
            hostPort = GUILayout.TextField(hostPort ?? "", 5);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Open the port with UPnP: " + (NetworkServer.UPnPEnabled ? "On" : "Off")))
                NetworkServer.UPnPEnabled = !NetworkServer.UPnPEnabled;
            if (GUILayout.Button("Host this game"))
            {
                if (Settings.TryParsePort(hostPort, out int port)) { Settings.HostPort = port; Host(); }
                else ConnectResponse(ConnectError.Message, "The port must be a number from 1 to 65535.");
            }
        }

        GUI.DragWindow(new Rect(0, 0, 10000, 10000));
    }

    private void PlayersGUI(bool canKick)
    {
        GUILayout.Label("Players");
        playersScroll = GUILayout.BeginScrollView(playersScroll, GUI.skin.box, GUILayout.Height(120));
        foreach (var player in Globals.Players.Values)
        {
            if (player == null || player.IsLocal) continue;
            GUILayout.BeginHorizontal();
            GUILayout.Label(player.Username);
            if (canKick && GUILayout.Button("Kick", GUILayout.Width(50))) player.Connection?.Disconnect("kicked");
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
    }

    /// <summary>Hosts on the port from the settings (the Multiplayer screen or -sts-port).</summary>
    private void Host()
    {
        if (!NetworkServer.Instance.StartServer(Settings.HostPort))
        {
            NativeMultiplayerMenu.ShowError(NativeMultiplayerMenu.PortInUse(Settings.HostPort));
        }
    }

    /// <summary>
    /// Shows a connection error in the game's own dialog once a menu is on screen, so one raised
    /// just before the guest is sent back to the main menu isn't lost in the scene change.
    /// </summary>
    private void ShowPendingError()
    {
        if (error == ConnectError.None || SRSingleton<GameContext>.Instance.AutoSaveDirector.IsLoadingGame()) return; // the menu behind the loading screen is about to go
        if (MultiplayerScreen.Current == null && FindObjectOfType<MainMenuUI>() == null) return;
        string text = error == ConnectError.Kicked ? "The host removed you from the game." : errorMessage;
        error = ConnectError.None;
        NativeMultiplayerMenu.ShowError(text);
    }

    /// <summary>Hosts the save picked on the main menu's Host page, shortly after it has loaded.</summary>
    private void HostPickedSave()
    {
        if (!NativeMultiplayerMenu.HostWhenLoaded || !Globals.GameLoaded) { hostAt = -1; return; }
        if (hostAt < 0) hostAt = Time.realtimeSinceStartup + 2f;
        if (Time.realtimeSinceStartup < hostAt) return;
        NativeMultiplayerMenu.HostWhenLoaded = false;
        if (!Globals.IsMultiplayer) Host();
    }

    /// <summary>
    /// Handles connection responses, shown when the connection fails or is lost
    /// </summary>
    public void ConnectResponse(ConnectError connectError, string message = "")
    {
        error = connectError;
        errorMessage = message;
        if (connectError != ConnectError.None) SRMP.Log("Connection message: " + (connectError == ConnectError.Kicked ? "kicked" : message));
    }
}
