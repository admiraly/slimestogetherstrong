using HarmonyLib;
using SRMultiplayer.Networking;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(PauseMenu))]
    [HarmonyPatch("Quit")]
    class PauseMenu_Quit
    {
        static void Postfix()
        {
            if (!Globals.IsMultiplayer) return;

            //only handle the client if the client is the one disconnecting
            NetworkClient.Instance.Disconnect();
            // When the world can't be saved, the game shows an error and stays in it: then the host goes on hosting too.
            if (!Globals.GameLoaded) NetworkServer.Instance.Disconnect();
        }
    }
}
