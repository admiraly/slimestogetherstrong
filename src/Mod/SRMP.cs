using MonomiPark.SlimeRancher.Persist;
using MonomiPark.SlimeRancher.Regions;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SRMultiplayer
{
    public class SRMP : SRSingleton<SRMP>
    {
        /// <summary>The mod's folder next to the game's executable: userdata.json, logs, save backups and guests' data.</summary>
        public static string ModDataPath { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "SlimesTogetherStrong")); } }

        private float m_LastTimeSync;

        /// <summary>
        /// Acts as the initializer for the Mod
        /// </summary>
        public override void Awake()
        {
            base.Awake();

            //attach scene manager to trigger event when in a menu or loading up a game
            SceneManager.activeSceneChanged += SceneManager_activeSceneChanged;
            //attach log messager to log all game errors and exceptions into the SRMP Logs
            Application.logMessageReceived += Application_logMessageReceived;

            //load up mod specific resources 
            var myLoadedAssetBundle = AssetBundle.LoadFromMemory(Utils.ExtractResource("SRMultiplayer.srmultiplayer.dat"));
            if (myLoadedAssetBundle == null)
            {
                SRMP.Log("Failed to load AssetBundle!");
                return;
            }
            //load up the Player moment animator for the Beatrix model
            Globals.BeatrixController = myLoadedAssetBundle.LoadAsset<RuntimeAnimatorController>("Controller");

            //unused prefab menus, these menus functions are handled in the floating gui
            //Globals.IngameMultiplayerMenuPrefab = myLoadedAssetBundle.LoadAsset<GameObject>("IngameMultiplayerMenu");
            //Globals.MainMultiplayerMenuPrefab = myLoadedAssetBundle.LoadAsset<GameObject>("MainMultiplayerMenu");
        }
        /// <summary>
        /// Subscriber to the Applicaiton log and process it on to the Mods console
        /// </summary>
        /// <param name="condition">Log condition</param>
        /// <param name="stackTrace">Stack trace of log strigger (if applicable)</param>
        /// <param name="type">Log Type</param>
        private void Application_logMessageReceived(string condition, string stackTrace, LogType type)
        {
            //if Error or Exception hand the error of to the Mods log/console to display
            if(type == LogType.Error || type == LogType.Exception)
            {
                SRMP.Log(condition);
                if (!string.IsNullOrEmpty(stackTrace))
                    SRMP.Log(stackTrace);
            }
        }

        private void Start()
        {
            //var menuObj = Instantiate(Globals.MainMultiplayerMenuPrefab, null, false);
            //menuObj.AddComponent<NetworkClientUI>();
        }

        /// <summary>
        /// After triggering base destroy
        /// trigger disconnect and shut down the server
        /// </summary>
        public override void OnDestroy()
        {
            base.OnDestroy();

            NetworkClient.Instance.Disconnect();
            NetworkServer.Instance.Disconnect();
        }

        /// <summary>
        /// On Game quit trigger disconnect and shut down the server
        /// </summary>
        private void OnApplicationQuit()
        {
            NetworkClient.Instance.Disconnect();
            NetworkServer.Instance.Disconnect();
        }

        /// <summary>
        /// On Update triggered sync up game time
        /// </summary>
        private void Update()
        {
            if(Globals.GameLoaded)
            {
                if(Globals.IsServer)
                {
                    //every 30 seconds  send a time updater out to all clients 
                    if(Time.time - m_LastTimeSync > 30)
                    {
                        m_LastTimeSync = Time.time;
                        new PacketWorldTime()
                        {
                            Time = SRSingleton<SceneContext>.Instance.TimeDirector.WorldTime()
                        }.Send();
                    }
                }

                //if(Time.time - m_LastActorTime > 0.5f)
                //{
                //    foreach(var actor in Globals.Actors.Values.ToList())
                //    {
                //        if(actor.IsLocal && !actor.gameObject.activeInHierarchy)
                //        {
                //            actor.DropOwnership();
                //            //SRMP.Log($"Dropping actor {actor.name} ({actor.ID}) as it's unloaded");
                //        }
                //    }
                //}
            }
        }

        /// <summary>
        /// Handle scene changed events triggered by the game
        /// </summary>
        /// <param name="from">Scene previously</param>
        /// <param name="to">New Scene</param>
        private void SceneManager_activeSceneChanged(Scene from, Scene to)
        {
            //trigger handlers for returning or going to the main menu
            if (to.buildIndex == 2) OnMainMenuLoaded();
            //trigger handlers for loading the game
            else if (to.buildIndex == 3) OnGameLoaded();
        }

        /// <summary>
        /// Handle user changing to the main menu, whether it is start up or from saving/ being kicked out of the game
        /// </summary>
        private void OnMainMenuLoaded()
        {
            //var menuObj = Instantiate(Globals.MainMultiplayerMenuPrefab, null, false);
            //menuObj.AddComponent<NetworkClientUI>();

            //innitialize all necessary global variables
            Globals.LocalID = 0;
            Globals.DisableAchievements = false;
            Globals.GameLoaded = false;
            Globals.ClientLoaded = false;
            Globals.LocalPlayer = null;
            Globals.Audios.Clear();
            Globals.Actors.Clear();
            Globals.Regions.Clear();
            Globals.LandPlots.Clear();
            Globals.SpawnResources.Clear();
            Globals.FXPrefabs.Clear();
            Globals.AccessDoors.Clear();
            Globals.Gordos.Clear();
            Globals.PuzzleSlots.Clear();
            Globals.Switches.Clear();
            Globals.GadgetSites.Clear();
            Globals.Spawners.Clear();
            Globals.TreasurePods.Clear();
            Globals.ExchangeAcceptors.Clear();
            Globals.FireColumns.Clear();
            Globals.Kookadobas.Clear();
            Globals.LemonTrees.Clear();
            Globals.Nutcrackers.Clear();
            Globals.RaceTriggers.Clear();
            NetworkAmmo.All.Clear();
            NetworkPlayer.Unsaved.Clear();
            Features.MapPins.Clear();

            //clean up any lingering players in the global list
            foreach (var player in Globals.Players.Values.ToList())
            {
                if(player != null && player.gameObject != null)
                {
                    Destroy(player.gameObject);
                }
            }
            Globals.Players.Clear();


            //reset the chat 
            ChatUI.Instance.Clear();
        }

        /// <summary>
        /// Leaves the world for the main menu, once the game is done loading it. Leaving earlier breaks off the game's own loading
        /// halfway: it then thinks it is loading for good and never loads another save.
        /// </summary>
        public void ReturnToMainMenu() => StartCoroutine(ReturnToMainMenuWhenLoaded());

        private static IEnumerator ReturnToMainMenuWhenLoaded()
        {
            yield return new WaitWhile(SRSingleton<GameContext>.Instance.AutoSaveDirector.IsLoadingGame);
            if (SceneManager.GetActiveScene().buildIndex == 3) SceneManager.LoadScene(2);
        }

        /// <summary>
        /// Handle the user loading into the multiplayer game
        /// </summary>
        private void OnGameLoaded()
        {
            if (!Globals.IsClient && Patches.AutoSaveDirector_SaveGame.IsGuestWorld(SRSingleton<GameContext>.Instance.AutoSaveDirector))
            {
                // The connection dropped during the loading screen. This empty world is never saved, so don't let anyone play in it.
                SRMP.Log("Lost the host while loading: back to the main menu");
                ReturnToMainMenu();
                return;
            }

            System.Diagnostics.Stopwatch stopwatch = new System.Diagnostics.Stopwatch();
            stopwatch.Start();

            var ranchui = Resources.FindObjectsOfTypeAll<RanchHouseUI>().FirstOrDefault();
            if (ranchui != null)
            {
                Globals.BeatrixModel = Instantiate(ranchui.beatrixPrefab.transform.GetChild(1).GetChild(0).gameObject);
                Globals.BeatrixModel.transform.localScale *= 0.75f;
                Globals.BeatrixModel.SetActive(false);

                Utils.SetLayer(Globals.BeatrixModel, 0);
            }

            foreach (var audio in Resources.FindObjectsOfTypeAll<SECTR_AudioCue>())
            {
                Globals.Audios[audio.name] = audio;
            }

            var splashOnTrigger = GameObject.FindObjectOfType<SplashOnTrigger>();
            Globals.FXPrefabs[splashOnTrigger.playerSplashFX.name] = splashOnTrigger.playerSplashFX;
            Globals.FXPrefabs[splashOnTrigger.splashFX.name] = splashOnTrigger.splashFX;


            if (Globals.IsClient)
            {
                Globals.DisableAchievements = true;
                Globals.LocalPlayer.transform.SetParent(SRSingleton<SceneContext>.Instance.Player.transform, false);
                Globals.LocalPlayer.HasLoaded = true;
                foreach (var player in Globals.Players.Values.ToList())
                {
                    if (player.HasLoaded)
                    {
                        player.Spawn();
                    }
                }
                new PacketPlayerLoaded().Send();
            }
            else
            {
                //var hostMenuObj = Instantiate(Globals.IngameMultiplayerMenuPrefab, SRSingleton<PauseMenu>.Instance.transform, true);
                //hostMenuObj.AddComponent<NetworkHostUI>();
                //hostMenuObj.SetActive(false);
            }

            Globals.PauseState = PauseState.Playing;
            Globals.GameLoaded = true;

            stopwatch.Stop();
            SRMP.Log($"Loaded the game in {stopwatch.ElapsedMilliseconds}ms");
        }

        private const int KeepLogs = 20;
        private static readonly object s_LogLock = new object();
        private static StreamWriter s_LogWriter;

        /// <summary>
        /// Writes a line to the game's log and the mod's own log file. Safe to call from any thread.
        /// </summary>
        /// <param name="msg">Main message to be logged</param>
        /// <param name="prefix">Shown in [] between the time and the message</param>
        public static void Log(string msg, string prefix = null)
        {
            var now = DateTime.Now;
            string line = $"[{now:HH:mm:ss}]{(prefix != null ? "[" + prefix + "]" : "")} {msg}";
            Debug.Log("[SRMP]" + line);
            WriteToFile(now, line);
        }

        private static void WriteToFile(DateTime now, string line)
        {
            lock (s_LogLock)
            {
                try
                {
                    if (s_LogWriter == null)
                    {
                        // The process id keeps two copies of the game started in the same second from sharing a file.
                        var folder = Path.Combine(ModDataPath, "Logs");
                        Directory.CreateDirectory(folder);
                        foreach (var old in new DirectoryInfo(folder).GetFiles("log-*.txt").OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(KeepLogs - 1)) old.Delete();
                        s_LogWriter = new StreamWriter(Path.Combine(folder, $"log-{now:yyyy-MM-dd_HH-mm-ss}-{System.Diagnostics.Process.GetCurrentProcess().Id}.txt"));
                    }
                    s_LogWriter.WriteLine(line);
                    s_LogWriter.Flush();
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // A full disk must not break off whatever is being logged. The game's own log has the line.
                }
            }
        }
    }
}
