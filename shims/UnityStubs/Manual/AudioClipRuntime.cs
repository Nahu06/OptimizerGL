using System.Collections.Concurrent;
using System.IO;
using RimWorld.Engine;

namespace UnityEngine
{
    public sealed class AudioClip : Object
    {
        private static readonly ConcurrentDictionary<string, AudioClip> PathCache = new(StringComparer.OrdinalIgnoreCase);

        private int clipId;
        private bool metadataLoaded;
        private int channelsValue = 1;
        private int frequencyValue = 44100;
        private long totalFramesValue = 44100;
        private float lengthValue = 1f;

        internal int ClipId => clipId;

        public float length
        {
            get
            {
                EnsureMetadata();
                return lengthValue;
            }
        }

        public int channels
        {
            get
            {
                EnsureMetadata();
                return channelsValue;
            }
        }

        public int frequency
        {
            get
            {
                EnsureMetadata();
                return frequencyValue;
            }
        }

        public int samples
        {
            get
            {
                EnsureMetadata();
                return (int)Math.Min(int.MaxValue, totalFramesValue);
            }
        }

        public AudioClip()
        {
        }

        private AudioClip(int clipId, string clipName)
        {
            this.clipId = clipId;
            name = clipName ?? "";
        }

        internal void KeepStereo()
        {
            if (clipId > 0)
            {
                Engine.Audio.MarkClipKeepStereo(clipId);
            }
        }

        private void EnsureMetadata()
        {
            if (metadataLoaded || clipId <= 0)
            {
                return;
            }

            Engine.Audio.GetClipInfo(clipId, out channelsValue, out frequencyValue, out totalFramesValue, out lengthValue);
            metadataLoaded = true;
        }

        public static AudioClip LoadFromFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return new AudioClip();
            }

            string realPath = UnityStubs.ContentPacks.MapVirtual(path);
            string fullKey;
            try
            {
                fullKey = Path.GetFullPath(realPath);
            }
            catch
            {
                fullKey = realPath;
            }

            return PathCache.GetOrAdd(fullKey, key =>
            {
                int id = Engine.Audio.RegisterClipFromFile(key);
                return new AudioClip(id, Path.GetFileNameWithoutExtension(key));
            });
        }

        public static AudioClip Create(string name, int lengthSamples, int channels, int frequency, bool stream)
        {
            if (name is null)
            {
                throw new NullReferenceException();
            }

            int ch = Math.Max(1, channels);
            int sr = Math.Max(1, frequency);
            int frames = Math.Max(1, lengthSamples);
            short[] pcm = new short[frames * ch];
            int id = Engine.Audio.RegisterClipFromPcm16(pcm, ch, sr);
            return new AudioClip(id, name)
            {
                channelsValue = ch,
                frequencyValue = sr,
                totalFramesValue = frames,
                lengthValue = (float)frames / sr,
                metadataLoaded = true
            };
        }

        public bool GetData(float[] data, int offsetSamples)
        {
            if (data is null || data.Length == 0)
            {
                return true;
            }

            return clipId > 0 && Engine.Audio.TryReadClipPcm(clipId, data, offsetSamples);
        }

        public bool SetData(float[] data, int offsetSamples)
        {
            if (data is null || data.Length == 0 || offsetSamples < 0)
            {
                return false;
            }

            return clipId > 0 && Engine.Audio.TryWriteClipPcm(clipId, data, offsetSamples);
        }
    }
}
