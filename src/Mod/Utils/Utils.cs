using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace SRMultiplayer
{
    public static class Utils
    {
        /// <summary>
        /// Loads up any resources embedded in the mod
        /// </summary>
        /// <param name="filename">Name of resource</param>
        /// <returns>Contents of resource</returns>
        public static byte[] ExtractResource(String filename)
        {
            System.Reflection.Assembly a = System.Reflection.Assembly.GetExecutingAssembly();
            using (Stream resFilestream = a.GetManifestResourceStream(filename))
            {
                if (resFilestream == null) return null;
                byte[] ba = new byte[resFilestream.Length];
                resFilestream.Read(ba, 0, ba.Length);
                return ba;
            }
        }
        /// <summary>
        /// Sets what layer the given item is at
        /// </summary>
        public static void SetLayer(GameObject obj, int layer)
        {
            obj.layer = layer;
            foreach (Transform child in obj.transform)
            {
                SetLayer(child.gameObject, layer);
            }
        }
        /// <summary>
        /// Check to see if the provided values are close enough to be the same
        /// </summary>
        public static bool CloseEnoughForMe(double value1, double value2, double acceptableDifference)
        {
            return Math.Abs(value1 - value2) <= acceptableDifference;
        }
        /// <summary>
        /// Check to see if the provided values are close enough to be the same
        /// </summary>
        public static bool CloseEnoughForMe(float value1, float value2, float acceptableDifference)
        {
            return Mathf.Abs(value1 - value2) <= acceptableDifference;
        }

        // Not seeded by the clock, as it is by default: two games started in the same millisecond would give all their actors the same IDs
        private static readonly System.Random m_Random = new System.Random(Guid.NewGuid().GetHashCode());

        /// <summary>
        /// Gets a new random actor id for netowork actors 
        /// </summary>
        /// <returns>Random integer between in Min and int max that is not in the current sessions of NetworkActors</returns>
        public static int GetRandomActorID()
        {
            int id = m_Random.Next(int.MinValue, int.MaxValue);
            while (Globals.Actors.ContainsKey(id))
            {
                id = m_Random.Next(int.MinValue, int.MaxValue);
            }
            return id;
        }

    }
}
