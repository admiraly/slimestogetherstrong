using UnityEngine;
using System.Collections;
using System;

namespace SRMultiplayer.Networking
{
    public class NetworkNutcracker : MonoBehaviour
    {
        public int ID;
        public Nutcracker Cracker;

        /// <summary>What the game's DoCrack shows, for a nut another player owns: that player's game makes the fruit.</summary>
        internal IEnumerator ShowCrack(GameObject toCrack)
        {
            var position = toCrack.transform.position; // the player who put it in destroys it before the wait is over
            var rotation = toCrack.transform.rotation;
            toCrack.GetComponent<Rigidbody>().isKinematic = true;
            toCrack.GetComponent<Collider>().enabled = false;
            Renderer[] componentsInChildren = toCrack.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < componentsInChildren.Length; i++)
            {
                componentsInChildren[i].enabled = false;
            }
            Cracker.anim.SetTrigger(Cracker.activateId);
            if (Cracker.crackCue != null)
            {
                SECTR_AudioSystem.Play(Cracker.crackCue, Cracker.transform.position, false);
            }
            yield return new WaitForSeconds(3f);
            if (Cracker.crackFX != null)
            {
                SRBehaviour.SpawnAndPlayFX(Cracker.crackFX, position, rotation);
            }
        }
    }
}
