using MonomiPark.SlimeRancher.DataModel;
using System.Linq;
using UnityEngine;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// The gordos of late December that burst by themselves when a player comes near. Everyone near sees that happen at the same time,
    /// but only the host gives what is inside. In an area that isn't loaded the animation can't run, so there it is only told the end.
    /// </summary>
    internal static class EchoNoteGordos
    {
        /// <summary>This gordo if this world has it now, or null.</summary>
        public static EchoNoteGordo Find(string id)
        {
            var world = SRSingleton<SceneContext>.Instance.GameModel;
            return world.GetHolidayModel().eventEchoNoteGordos.Any(e => e.objectId == id) ? world.GetEchoNoteGordoModel(id)?.gameObject.GetComponent<EchoNoteGordo>() : null;
        }

        public static bool IsBursting(EchoNoteGordo gordo) =>
            gordo.model.state == EchoNoteGordoModel.State.POPPING_1 || gordo.model.state == EchoNoteGordoModel.State.POPPING_2;

        /// <summary>Another player came near.</summary>
        public static void Start(EchoNoteGordo gordo)
        {
            if (!gordo.isActiveAndEnabled || gordo.model.state != EchoNoteGordoModel.State.NOT_POPPED) return;

            gordo.model.state = EchoNoteGordoModel.State.POPPING_1;
            gordo.animator.SetBool("ACTIVATED", true);
        }

        /// <summary>Guests only: it has burst. What was inside comes from the host.</summary>
        public static void Finish(EchoNoteGordo gordo)
        {
            if (gordo.model.state == EchoNoteGordoModel.State.POPPED) return;

            bool bursting = IsBursting(gordo);
            gordo.model.state = EchoNoteGordoModel.State.POPPED;
            Show(gordo, bursting);
        }

        /// <summary>Host only: gives what is inside, unless it already has.</summary>
        public static void Give(EchoNoteGordo gordo)
        {
            if (gordo.model.state == EchoNoteGordoModel.State.POPPED) return;

            bool bursting = IsBursting(gordo);
            gordo.model.state = EchoNoteGordoModel.State.POPPING_2;
            Globals.Announce(gordo.OnAnimationEvent_Popped);
            Show(gordo, bursting);
        }

        /// <summary>Opens the way back to the ranch. The end of its animation hides the gordo, or this does if it has none here.</summary>
        public static void Show(EchoNoteGordo gordo, bool bursting)
        {
            if (bursting)
            {
                gordo.teleporter.waitForExternalActivation = false;
                gordo.ring.SetActive(true);
            }
            else if (gordo.isActiveAndEnabled)
            {
                gordo.OnDisable();
                gordo.OnEnable();
            }
            foreach (var teleporter in Object.FindObjectsOfType<EchoNoteGordoRanchTeleporter>()) // the game only looks when its area loads
            {
                teleporter.OnEnable();
            }
        }
    }
}
