using UnityEngine;
using SRMultiplayer;
using SRMultiplayer.Networking;

/// <summary>
/// Shows connection errors in the game's own dialogs, and hosts a save picked on the main menu once it loads.
/// </summary>
public class MultiplayerUI : SRSingleton<MultiplayerUI>
{
    private float hostAt = -1;
    private ConnectError error;
    private string errorMessage;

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
    }

    private void Update()
    {
        ShowPendingError();
        HostPickedSave();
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
        if (!Globals.IsMultiplayer || (Globals.IsServer && SRMultiplayer.Networking.NetworkServer.Instance.OnlyHere)) Host(); // the AI player may have been called already
    }

    /// <summary>
    /// Handles connection responses, shown when the connection fails or is lost
    /// </summary>
    public void ConnectResponse(ConnectError connectError, string message = "")
    {
        error = SRMultiplayer.Ai.AiGame.Active ? ConnectError.None : connectError; // no one is there to read it
        errorMessage = message;
        if (connectError != ConnectError.None) SRMP.Log("Connection message: " + (connectError == ConnectError.Kicked ? "kicked" : message));
    }
}
