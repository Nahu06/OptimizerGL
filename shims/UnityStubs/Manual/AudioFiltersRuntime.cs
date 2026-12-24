namespace UnityEngine
{
    public sealed class AudioLowPassFilter : AudioFilterBehaviour
    {
        private float cutoffFrequencyValue = 5000f;
        private float lowpassResonanceQValue = 1f;

        public float cutoffFrequency
        {
            get => cutoffFrequencyValue;
            set
            {
                cutoffFrequencyValue = value;
                gameObject?.GetComponent<AudioSource>()?.NotifyFilterChanged();
            }
        }

        public float lowpassResonanceQ
        {
            get => lowpassResonanceQValue;
            set => lowpassResonanceQValue = value;
        }

        internal override void OnEnabledChanged()
        {
            gameObject?.GetComponent<AudioSource>()?.NotifyFilterChanged();
        }
    }

    public sealed class AudioHighPassFilter : AudioFilterBehaviour
    {
        public float cutoffFrequency { get; set; } = 5000f;
        public float highpassResonanceQ { get; set; } = 1f;
    }

    public sealed class AudioEchoFilter : AudioFilterBehaviour
    {
        public float delay { get; set; } = 500f;
        public float decayRatio { get; set; } = 0.5f;
        public float wetMix { get; set; } = 1f;
        public float dryMix { get; set; } = 1f;
    }

    public sealed class AudioReverbFilter : AudioFilterBehaviour
    {
        public AudioReverbPreset reverbPreset { get; set; }
        public float dryLevel { get; set; }
        public float room { get; set; }
        public float roomHF { get; set; }
        public float roomLF { get; set; }
        public float decayTime { get; set; } = 1f;
        public float decayHFRatio { get; set; } = 0.5f;
        public float reflectionsLevel { get; set; } = -10000f;
        public float reflectionsDelay { get; set; }
        public float reverbLevel { get; set; }
        public float reverbDelay { get; set; } = 0.04f;
        public float hfReference { get; set; } = 5000f;
        public float lfReference { get; set; } = 250f;
        public float diffusion { get; set; } = 100f;
        public float density { get; set; } = 100f;
    }
}
