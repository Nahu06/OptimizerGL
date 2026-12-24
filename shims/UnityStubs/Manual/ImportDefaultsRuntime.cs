using UnityEngine;

namespace UnityStubs
{
    public static class ImportDefaults
    {
        public static void BorderMipMaps(string texPath)
        {
        }

        public static void Uncompressed(string texPath)
        {
        }

        public static void KeepStereo(AudioClip clip)
        {
            clip?.KeepStereo();
        }
    }
}
