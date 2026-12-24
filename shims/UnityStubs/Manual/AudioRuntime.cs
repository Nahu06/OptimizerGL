using System.Collections.Generic;
using RimWorld.Engine;

namespace UnityEngine
{
    public sealed class AudioSource : AudioBehaviour
    {
        private static readonly List<AudioSource> ActiveSources = new();
        private static readonly object ActiveGate = new();

        private int voiceId;
        private readonly List<int> oneShotVoices = new();
        private AudioClip clipValue;
        private float volumeValue = 1f;
        private float pitchValue = 1f;
        private bool muteValue;
        private bool loopValue;
        private float spatialBlendValue;
        private float minDistanceValue = 1f;
        private float maxDistanceValue = 500f;
        private float timeValue;
        private bool startTimePending;
        private bool paused;
        private bool ignoreListenerVolumeValue;

        public float pitch
        {
            get => pitchValue;
            set
            {
                pitchValue = value;
                if (voiceId > 0)
                {
                    Engine.Audio.UpdateVoicePitch(voiceId, value);
                }
            }
        }

        public float volume
        {
            get => volumeValue;
            set
            {
                volumeValue = Mathf.Clamp01(value);
                if (voiceId > 0)
                {
                    Engine.Audio.UpdateVoiceVolume(voiceId, EffectiveVolume(volumeValue), muteValue);
                }
            }
        }

        public bool mute
        {
            get => muteValue;
            set
            {
                muteValue = value;
                if (voiceId > 0)
                {
                    Engine.Audio.UpdateVoiceVolume(voiceId, EffectiveVolume(volumeValue), muteValue);
                }
            }
        }

        public bool isPlaying
        {
            get
            {
                PruneOneShots();
                if (oneShotVoices.Count > 0)
                {
                    return true;
                }

                if (voiceId <= 0 || paused)
                {
                    return false;
                }

                if (!Engine.Audio.IsVoicePlaying(voiceId))
                {
                    voiceId = 0;
                    startTimePending = false;
                    UnregisterActive();
                    return false;
                }

                return true;
            }
        }

        public AudioClip clip
        {
            get => clipValue;
            set => clipValue = value;
        }

        public float minDistance
        {
            get => minDistanceValue;
            set
            {
                minDistanceValue = value;
                SyncSpatial();
            }
        }

        public float maxDistance
        {
            get => maxDistanceValue;
            set
            {
                maxDistanceValue = value;
                SyncSpatial();
            }
        }

        public float spatialBlend
        {
            get => spatialBlendValue;
            set
            {
                spatialBlendValue = value;
                SyncSpatial();
            }
        }

        public bool loop
        {
            get => loopValue;
            set
            {
                loopValue = value;
                if (voiceId > 0)
                {
                    Engine.Audio.UpdateVoiceLoop(voiceId, value);
                }
            }
        }

        public float time
        {
            get
            {
                if (voiceId > 0)
                {
                    timeValue = Engine.Audio.GetVoicePositionSeconds(voiceId);
                }

                return timeValue;
            }
            set
            {
                timeValue = Math.Max(0f, value);
                startTimePending = true;
                if (voiceId > 0)
                {
                    Engine.Audio.SetVoicePositionSeconds(voiceId, timeValue);
                }
            }
        }

        public AudioRolloffMode rolloffMode { get; set; }
        public float dopplerLevel { get; set; }
        public bool playOnAwake { get; set; }
        public bool bypassReverbZones { get; set; }
        public bool bypassEffects { get; set; }
        public bool bypassListenerEffects { get; set; }
        public bool ignoreListenerPause { get; set; }
        public int priority { get; set; } = 128;
        public float panStereo { get; set; }
        public float spread { get; set; }

        public bool ignoreListenerVolume
        {
            get => ignoreListenerVolumeValue;
            set
            {
                ignoreListenerVolumeValue = value;
                if (voiceId > 0)
                {
                    Engine.Audio.UpdateVoiceVolume(voiceId, EffectiveVolume(volumeValue), muteValue);
                }
            }
        }

        public void Play()
        {
            PlayWithDelay(0f);
        }

        public void PlayDelayed(float delay)
        {
            PlayWithDelay(Math.Max(0f, delay));
        }

        public void PlayScheduled(double scheduledTime)
        {
            PlayWithDelay(Math.Max(0f, (float)scheduledTime));
        }

        public void PlayOneShot(AudioClip oneShotClip)
        {
            PlayOneShot(oneShotClip, 1f);
        }

        public void PlayOneShot(AudioClip oneShotClip, float volumeScale)
        {
            if (oneShotClip is null || oneShotClip.ClipId <= 0)
            {
                return;
            }

            PruneOneShots();
            Vector3 pos = transform.position;
            GetLowPassState(out bool hasLowPass, out float cutoffHz);
            float vol = EffectiveVolume(volumeValue * volumeScale);
            int id = Engine.Audio.CreateVoice(
                oneShotClip.ClipId,
                false,
                vol,
                pitchValue,
                muteValue,
                spatialBlendValue,
                minDistanceValue,
                maxDistanceValue,
                pos.x,
                pos.y,
                pos.z,
                0f,
                0f,
                false,
                hasLowPass,
                cutoffHz);
            if (id > 0)
            {
                oneShotVoices.Add(id);
                RegisterActive();
            }
        }

        public void Stop()
        {
            if (voiceId > 0)
            {
                Engine.Audio.StopVoice(voiceId);
                voiceId = 0;
            }

            for (int i = 0; i < oneShotVoices.Count; i++)
            {
                Engine.Audio.StopVoice(oneShotVoices[i]);
            }

            oneShotVoices.Clear();
            paused = false;
            timeValue = 0f;
            startTimePending = false;
            UnregisterActive();
        }

        public void Pause()
        {
            if (voiceId > 0)
            {
                Engine.Audio.PauseVoice(voiceId);
                paused = true;
            }
        }

        public void UnPause()
        {
            if (voiceId > 0)
            {
                Engine.Audio.UnPauseVoice(voiceId);
                paused = false;
            }
        }

        internal void OnDestroyCleanup()
        {
            Stop();
        }

        internal void NotifyFilterChanged()
        {
            if (voiceId <= 0)
            {
                return;
            }

            GetLowPassState(out bool hasLowPass, out float cutoffHz);
            Engine.Audio.UpdateVoiceLowPass(voiceId, hasLowPass, cutoffHz);
        }

        internal static void SyncAllToEngine()
        {
            AudioSource[] snapshot;
            lock (ActiveGate)
            {
                if (ActiveSources.Count == 0)
                {
                    return;
                }

                snapshot = ActiveSources.ToArray();
            }

            for (int i = 0; i < snapshot.Length; i++)
            {
                var src = snapshot[i];
                if (src is null || src.IsDestroyedFlag)
                {
                    if (src is not null)
                    {
                        src.Stop();
                    }

                    continue;
                }

                if (src.voiceId > 0 && src.spatialBlendValue > 0f)
                {
                    src.SyncSpatial();
                }
            }
        }

        internal static void StopAllActive()
        {
            AudioSource[] snapshot;
            lock (ActiveGate)
            {
                snapshot = ActiveSources.ToArray();
                ActiveSources.Clear();
            }

            for (int i = 0; i < snapshot.Length; i++)
            {
                snapshot[i]?.Stop();
            }
        }

        private void PlayWithDelay(float delaySeconds)
        {
            var targetClip = clipValue;
            if (targetClip is null || targetClip.ClipId <= 0)
            {
                return;
            }

            float pendingTime = startTimePending ? timeValue : 0f;
            if (voiceId > 0)
            {
                Engine.Audio.StopVoice(voiceId);
                voiceId = 0;
            }

            paused = false;
            timeValue = pendingTime;
            startTimePending = pendingTime > 0f;

            Vector3 pos = transform.position;
            GetLowPassState(out bool hasLowPass, out float cutoffHz);
            voiceId = Engine.Audio.CreateVoice(
                targetClip.ClipId,
                loopValue,
                EffectiveVolume(volumeValue),
                pitchValue,
                muteValue,
                spatialBlendValue,
                minDistanceValue,
                maxDistanceValue,
                pos.x,
                pos.y,
                pos.z,
                pendingTime,
                delaySeconds,
                false,
                hasLowPass,
                cutoffHz);
            if (voiceId > 0)
            {
                RegisterActive();
            }
        }

        private void SyncSpatial()
        {
            if (voiceId <= 0)
            {
                return;
            }

            Vector3 pos = transform.position;
            Engine.Audio.UpdateVoiceSpatial(voiceId, spatialBlendValue, minDistanceValue, maxDistanceValue, pos.x, pos.y, pos.z);
        }

        private void GetLowPassState(out bool enabled, out float cutoffHz)
        {
            enabled = false;
            cutoffHz = 22000f;
            if (bypassEffects)
            {
                return;
            }

            var lp = gameObject?.GetComponent<AudioLowPassFilter>();
            if (lp is not null && lp.enabled)
            {
                enabled = true;
                cutoffHz = lp.cutoffFrequency;
            }
        }

        private float EffectiveVolume(float rawVolume)
        {
            if (ignoreListenerVolumeValue && AudioListener.volume > 0f)
            {
                return rawVolume / AudioListener.volume;
            }

            return rawVolume;
        }

        private void PruneOneShots()
        {
            for (int i = oneShotVoices.Count - 1; i >= 0; i--)
            {
                if (!Engine.Audio.IsVoicePlaying(oneShotVoices[i]))
                {
                    oneShotVoices.RemoveAt(i);
                }
            }

            if (voiceId <= 0 && oneShotVoices.Count == 0)
            {
                UnregisterActive();
            }
        }

        private void RegisterActive()
        {
            lock (ActiveGate)
            {
                if (!ActiveSources.Contains(this))
                {
                    ActiveSources.Add(this);
                }
            }
        }

        private void UnregisterActive()
        {
            if (voiceId > 0 || oneShotVoices.Count > 0)
            {
                return;
            }

            lock (ActiveGate)
            {
                ActiveSources.Remove(this);
            }
        }
    }

    public sealed class AudioListener : AudioBehaviour
    {
        private static readonly List<AudioListener> ActiveListeners = new();
        private static float volumeValue = 1f;

        public static float volume
        {
            get => volumeValue;
            set
            {
                volumeValue = Mathf.Clamp(value, 0f, 2f);
                SyncToEngine();
            }
        }

        internal static void Register(AudioListener listener)
        {
            if (listener is not null && !ActiveListeners.Contains(listener))
            {
                ActiveListeners.Add(listener);
            }
        }

        public static void SyncToEngine()
        {
            Transform tr = null;
            for (int i = ActiveListeners.Count - 1; i >= 0; i--)
            {
                var l = ActiveListeners[i];
                if (l is not null && !l.IsDestroyedFlag && l.isActiveAndEnabled)
                {
                    tr = l.transform;
                    break;
                }
            }

            if (tr is null)
            {
                var cam = Camera.main;
                if (cam is not null && !cam.IsDestroyedFlag)
                {
                    tr = cam.transform;
                }
            }

            if (tr is null)
            {
                Engine.Audio.SetListener(0f, 24f, 0f, 0f, -1f, 0f, 0f, 0f, 1f, volumeValue);
                return;
            }

            Vector3 pos = tr.position;
            Vector3 fwd = tr.forward;
            Vector3 up = tr.up;
            Engine.Audio.SetListener(pos.x, pos.y, pos.z, fwd.x, fwd.y, fwd.z, up.x, up.y, up.z, volumeValue);
        }
    }
}
