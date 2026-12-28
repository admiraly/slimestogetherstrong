using HarmonyLib;
using SRML;
using SRML.SR.SaveSystem;
using SRMultiplayer.Networking;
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

            Directory.CreateDirectory(SRMP.ModDataPath);
            Globals.UserData = UserDataFile.Load(Path.Combine(SRMP.ModDataPath, "userdata.json"), message => SRMP.Log(message));

            m_GameObject = new GameObject("SlimesTogetherStrong");
            m_GameObject.AddComponent<SRMP>();
            m_GameObject.AddComponent<NetworkClient>();
            m_GameObject.AddComponent<NetworkServer>();
            m_GameObject.AddComponent<MultiplayerUI>();
            m_GameObject.AddComponent<ChatUI>();
            m_GameObject.AddComponent<Features.StorageOverview>();
            m_GameObject.AddComponent<Features.RanchAlerts>();
            m_GameObject.AddComponent<ActorPositionSender>();
            m_GameObject.AddComponent<LaunchOptions>();
            m_GameObject.AddComponent<Ai.AiHost>();
            m_GameObject.AddComponent<Ai.AiGame>();
            m_GameObject.AddComponent<Ai.AiPlayer>();
            m_GameObject.AddComponent<Ai.AiMenu>();
#if DEBUG
            m_GameObject.AddComponent<AutoTest>();
#endif
            GameObject.DontDestroyOnLoad(m_GameObject);

            Features.Controls.Create();
            SaveRegistry.RegisterWorldDataPreLoadDelegate(Features.MapPins.Load);
            SaveRegistry.RegisterWorldDataSaveDelegate(Features.MapPins.Save);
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
    }
}
