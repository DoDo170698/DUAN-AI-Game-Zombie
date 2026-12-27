using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>UI/Credits.json: the credit lines that the licences demand, word for word. CreditsBuilder writes it from the ledger.</summary>
    [Serializable]
    public sealed class CreditsFile
    {
        public string[] lines;

        /// <summary>Null when there is nothing to show or it cannot be read.</summary>
        public static string[] Read(TextAsset asset)
        {
            try
            {
                string[] found = asset != null ? JsonUtility.FromJson<CreditsFile>(asset.text)?.lines : null;
                return found != null && found.Length > 0 ? found : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
