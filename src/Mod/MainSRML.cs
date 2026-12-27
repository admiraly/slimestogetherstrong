using HarmonyLib;
using Newtonsoft.Json;
using SRML;
using SRMultiplayer.Networking;
using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace SRMultiplayer
{
    /// <summary>
    /// SRML entry point. This is an ordinary SRML mod, so other SRML mods load next to it.
    /// </summary>
    public class MainSRML : ModEntryPoint
    {
        public const string ModId = "slimestogetherstrong";

        private static GameObject m_GameObject;

        // Called at the start of GameContext.Awake, before any menu exists. The mod's objects are made first
        // and the game patched after, so patched game code always finds them (as in SRMP's own loader).
        public override void PreLoad()
        {
            base.PreLoad();
            if (m_GameObject != null) return;
            Globals.Version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            SRMP.Log("Slimes Together Strong " + Globals.Version + " loading (SRML)");

            LoadUserData();

            m_GameObject = new GameObject("SlimesTogetherStrong");
            m_GameObject.AddComponent<SRMP>();
            m_GameObject.AddComponent<NetworkClient>();
            m_GameObject.AddComponent<NetworkServer>();
            m_GameObject.AddComponent<MultiplayerUI>();
            m_GameObject.AddComponent<ChatUI>();
            if (LaunchOptions.ShowConsole && Application.platform == RuntimePlatform.WindowsPlayer)
                m_GameObject.AddComponent<SRMPConsole>();
            m_GameObject.AddComponent<UpgradeResync>();
            m_GameObject.AddComponent<LaunchOptions>();
            m_GameObject.AddComponent<AutoTest>(); // test harness: only active with -srmp-* options
            GameObject.DontDestroyOnLoad(m_GameObject);

            HarmonyPatcher.GetInstance().PatchAll(Assembly.GetExecutingAssembly());
            Patches.ApplicationQuitGuard.Install();

            // Keep the game (and hosting) running while its window isn't focused.
            Application.runInBackground = true;
        }

        public override void Load()
        {
        }

        public override void PostLoad()
        {
        }

        private static void LoadUserData()
        {
            Directory.CreateDirectory(SRMP.ModDataPath);
            string file = Path.Combine(SRMP.ModDataPath, "userdata.json");
            try
            {
                if (File.Exists(file))
                {
                    Globals.UserData = JsonConvert.DeserializeObject<UserData>(File.ReadAllText(file));
                    if (Globals.UserData.IgnoredMods == null) Globals.UserData.IgnoredMods = new System.Collections.Generic.List<string>();
                    if (Globals.UserData.UUID == Guid.Empty) throw new InvalidDataException("userdata.json has no UUID");
                    SRMP.Log("Loaded userdata with UUID " + Globals.UserData.UUID);
                    return;
                }
            }
            catch (Exception e)
            {
                SRMP.Log("Couldn't read userdata.json, making a new one: " + e.Message);
            }

            Globals.UserData = new UserData()
            {
                UUID = Guid.NewGuid(),
                CheckDLC = true,
                IgnoredMods = new System.Collections.Generic.List<string>()
            };
            File.WriteAllText(file, JsonConvert.SerializeObject(Globals.UserData, Formatting.Indented));
            SRMP.Log("Created userdata with UUID " + Globals.UserData.UUID);
        }
    }
}
