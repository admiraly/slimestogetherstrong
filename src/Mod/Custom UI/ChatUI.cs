using SRMultiplayer;
using SRMultiplayer.Features;
using SRMultiplayer.Packets;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The chat: a player types with the chat key and sends with Enter. A new message stays on the screen for a while.</summary>
public class ChatUI : SRSingleton<ChatUI>
{
    public const int MaxInputLength = 200;
    private const int MaxLineLength = Settings.MaxUsernameLength + 2 + MaxInputLength; // "name: message"
    private const int MaxMessages = 100;
    private const float ShowSeconds = 10f, FadeSeconds = 5f; // it fades during the last of them
    private const int LinesOnScreen = 60; // the text's size: this many lines would fill the screen, whatever its resolution
    private const int Width = 24, Height = 25; // of the chat, in lines

    private class Message
    {
        public string Text;
        public float ShownUntil;
    }

    private readonly List<Message> m_Messages = new List<Message>();
    private string m_Typed = "";
    private Vector2 m_Scroll;
    private GUIStyle m_Line, m_Input;

    /// <summary>Whether the player is typing. No key does anything else then.</summary>
    public bool IsOpen { get; private set; }

    private void Update()
    {
        if (!Globals.IsMultiplayer)
        {
            Close();
            useGUILayout = false;
            return;
        }
        if (Controls.WasReleased(Controls.Chat)) // once it's let go of, so that it isn't typed
        {
            if (!IsOpen && Globals.PauseState == PauseState.Playing) StartCoroutine(Open());
            else if (IsOpen && InputDirector.UsingGamepad()) Close();
        }
        //laying out costs time in every frame, so only while there is something to show
        useGUILayout = IsOpen || m_Messages.Exists(m => m.ShownUntil > Time.unscaledTime);
    }

    private IEnumerator Open()
    {
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        IsOpen = true;
    }

    /// <summary>Closes the chat without sending what was typed.</summary>
    public void Close()
    {
        IsOpen = false;
        m_Typed = "";
    }

    private void OnGUI()
    {
        if (!Globals.IsMultiplayer || !useGUILayout) return;

        int size = Screen.height / LinesOnScreen;
        if (m_Line == null || m_Line.fontSize != size)
        {
            m_Line = new GUIStyle(GUI.skin.box) { wordWrap = true, alignment = TextAnchor.MiddleLeft, fontSize = size };
            m_Input = new GUIStyle(GUI.skin.textField) { fontSize = size };
        }

        GUILayout.BeginArea(new Rect(size, Screen.height / 2, Width * size, Height * size), IsOpen ? GUI.skin.box : GUIStyle.none);
        m_Scroll = GUILayout.BeginScrollView(m_Scroll);
        var color = GUI.color;
        foreach (var message in m_Messages)
        {
            float left = message.ShownUntil - Time.unscaledTime;
            if (!IsOpen && left <= 0f) continue;
            GUI.color = new Color(color.r, color.g, color.b, IsOpen ? 1f : Mathf.Clamp01(left / FadeSeconds));
            GUILayout.Label(message.Text, m_Line);
        }
        GUI.color = color;
        GUILayout.EndScrollView();
        if (IsOpen) TypingGUI();
        GUILayout.EndArea();
    }

    private void TypingGUI()
    {
        GUI.SetNextControlName("ChatInput");
        m_Typed = GUILayout.TextField(m_Typed, MaxInputLength, m_Input);
        GUI.FocusControl("ChatInput");

        // Once they are let go of: the game sees a key that is still down when nothing is being typed anymore
        if (Event.current.rawType != EventType.KeyUp) return;
        switch (Event.current.keyCode)
        {
            case KeyCode.Return:
            case KeyCode.KeypadEnter:
                if (!string.IsNullOrWhiteSpace(m_Typed)) Say(m_Typed);
                Close();
                break;
            case KeyCode.Escape:
                Close();
                break;
        }
    }

    /// <summary>Sends a message to everyone. The host puts the guests' names in front of theirs.</summary>
    public void Say(string text)
    {
        if (Globals.IsServer)
        {
            text = Globals.Username + ": " + text;
            AddChatMessage(text);
        }
        new PacketPlayerChat() { message = text }.Send();
    }

    /// <summary>Shows a message to this player.</summary>
    public void AddChatMessage(string message)
    {
        m_Messages.Add(new Message() { Text = Shorten(message, MaxLineLength), ShownUntil = Time.unscaledTime + ShowSeconds });
        if (m_Messages.Count > MaxMessages) m_Messages.RemoveAt(0);
        m_Scroll = new Vector2(0, float.MaxValue);
    }

    public static string Shorten(string text, int maxLength) => text.Length <= maxLength ? text : text.Substring(0, maxLength);

    public void Clear()
    {
        m_Messages.Clear();
    }

#if DEBUG
    internal string LastMessageForTests() => m_Messages[m_Messages.Count - 1].Text;
    internal bool HasForTests(string end) => m_Messages.Exists(m => m.Text.EndsWith(end));
    internal string ForTests() => (IsOpen ? "open" : "closed") + $" shown={m_Messages.FindAll(m => m.ShownUntil > Time.unscaledTime).Count}";
#endif
}
