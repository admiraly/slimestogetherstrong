using UnityEngine;
using System.Collections;
using System;
using System.Collections.Generic;
using SRMultiplayer;
using SRMultiplayer.Features;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;

public class ChatUI : SRSingleton<ChatUI>
{
    public const int MaxInputLength = 200;
    private const int MaxLineLength = Settings.MaxUsernameLength + 2 + MaxInputLength; // "name: message"

    private bool openChat;
    private string message;
    private List<ChatMessage> messages = new List<ChatMessage>();
    private Vector2 chatScroll;
    int maxWidth = 290;
    private const int MaxMessages = 100;

    /// <summary>
    /// create a chat message to be displayed
    /// </summary>
    public class ChatMessage
    {
        public string Text;
        public float FadeTime;
        public DateTime Time;

        public ChatMessage(string msg)
        {
            Text = msg;
            FadeTime = 10f;
            Time = DateTime.Now;
        }
    }
    /// <summary>
    /// On chat ui update triggered, handle it
    /// </summary>
    private void Update()
    {
        //only display chat if in multiplayer mode
        if (!Globals.IsMultiplayer)
        {
            openChat = false;
            message = "";
            useGUILayout = false;
            return;
        }
        //the key for it starts chat typing mode once it's let go of, so that it isn't typed
        if (Controls.WasReleased(Controls.Chat) && !openChat)
        {
            StartCoroutine(FocusChat());
        }
        //laying out costs time in every frame, so only while there is something to show
        useGUILayout = openChat || messages.Exists(m => m.FadeTime > 0f);
    }
    /// <summary>
    /// Crreate the Chat gui
    /// </summary>
    private void OnGUI()
    {
        //only mess with the gui in multiplayer mode
        if (!Globals.IsMultiplayer || !useGUILayout) return;

        if (openChat)
        {
            //draw chat area 
            GUILayout.BeginArea(new Rect(20, Screen.height / 2, maxWidth + 10, 300), GUI.skin.box);
            chatScroll = GUILayout.BeginScrollView(chatScroll);
            var skin = GUI.skin.box;
            skin.wordWrap = true;
            skin.alignment = TextAnchor.MiddleLeft;

            //add each mesage into the chat box scroller
            foreach (var msg in messages)
            {
                GUILayout.Label(msg.Text, skin, GUILayout.MaxWidth(maxWidth));
            }
            GUILayout.EndScrollView();

            //add display for text input area
            GUI.SetNextControlName("ChatInput");
            message = GUILayout.TextField(message, MaxInputLength);
            GUILayout.EndArea();

            //focus the input
            GUI.FocusControl("ChatInput");

            //watch for changes to the text input
            Event e = Event.current;
            if (e.rawType == EventType.KeyUp && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                //on send close chat
                openChat = false;
                if (!string.IsNullOrWhiteSpace(message))
                {
                    //if server send message to all plauers
                    if (Globals.IsServer)
                    {
                        //if server send it to the server
                        AddChatMessage(Globals.Username + ": " + message);
                        new PacketPlayerChat()
                        {
                            message = Globals.Username + ": " + message
                        }.Send();
                    }
                    else
                    {
                        //if player send it to the server
                        new PacketPlayerChat()
                        {
                            message = message
                        }.Send();
                    }
                    message = "";
                }
            }
        }
        else //if chat isnt open yet 
        {
            //draw chat area 
            GUILayout.BeginArea(new Rect(20, Screen.height / 2, maxWidth+ 10, 300));
            chatScroll = GUILayout.BeginScrollView(chatScroll);
            var skin = GUI.skin.box;
            skin.wordWrap = true;
            skin.alignment = TextAnchor.MiddleLeft;

            //add each mesage into the chat box scroller
            foreach (var msg in messages)
            {
                if (msg.FadeTime > 0f)
                {
                    msg.FadeTime -= Time.deltaTime;
                    var c = GUI.color;
                    c.a = (msg.FadeTime / 5f);
                    GUI.color = c;
                    GUILayout.Label(msg.Text, skin, GUILayout.MaxWidth(maxWidth));
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
    /// <summary>
    /// Add a chat message to be displayed
    /// </summary>
    /// <param name="message">Message to display</param>
    public void AddChatMessage(string message)
    {
        messages.Add(new ChatMessage(Shorten(message, MaxLineLength)));
        if (messages.Count > MaxMessages) messages.RemoveAt(0);
        chatScroll = new Vector2(0, 100000);
    }

    public static string Shorten(string text, int maxLength) => text.Length <= maxLength ? text : text.Substring(0, maxLength);

    /// <summary>
    /// Trigger a full clear of the chat
    /// </summary>
    public void Clear()
    {
        messages.Clear();
    }

    /// <summary>
    /// Trigger focus on the chat box for when the user wants to type
    /// </summary>
    private IEnumerator FocusChat()
    {
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        openChat = true;
        GUI.FocusControl("ChatInput");
    }

#if DEBUG
    internal string LastMessageForTests() => messages[messages.Count - 1].Text;
#endif
}
