using System.Diagnostics;
using OpenTK.Audio.OpenAL;

namespace RimWorld.Engine;

public sealed class OpenAlAudioEngine : IAudio
{
    private const long StreamingThresholdBytes = 1024L * 1024L;
    private const int StreamBufferCount = 4;
    private const int StreamChunkFrames = 8192;
    private const int MaxActiveVoices = 160;

    private sealed class ClipRecord
    {
        public readonly object DecodeGate = new();
        public string FilePath;
        public int Channels = 1;
        public int SampleRate = 44100;
        public long TotalFrames = 44100;
        public bool Probed;
        public bool KeepStereo;
        public bool Streamed;
        public short[] Pcm16;
        public short[] MonoPcm16;
        public int AlBuffer2D;
        public int AlBufferMono;
    }

    private sealed class VoiceRecord
    {
        public int VoiceId;
        public int AlSource;
        public ClipRecord Clip;
        public bool IsStreaming;
        public bool StreamMonoDownmix;
        public OggDecoder.StreamReader Reader;
        public int[] StreamBuffers;
        public int[] StreamBufferFrames;
        public int QueuedCount;
        public long QueuedFramesBase;
        public bool StreamEof;
        public bool Loop;
        public bool Paused;
        public bool Stopped;
        public bool Mute;
        public float Volume = 1f;
        public float Pitch = 1f;
        public float SpatialBlend;
        public float MinDistance = 1f;
        public float MaxDistance = 500f;
        public float X;
        public float Y;
        public float Z;
        public bool HasDelayedStart;
        public long DelayedStartTimestamp;
        public int EfxFilterId;
        public bool HasLowPass;
        public float LowPassCutoffHz = 22000f;
        public short[] StreamScratch;
        public short[] MonoScratch;
    }

    private readonly object gate = new();
    private readonly Dictionary<int, ClipRecord> clips = new();
    private readonly Dictionary<int, VoiceRecord> voices = new();
    private readonly List<int> recycleList = new();
    private int nextClipId = 1;
    private int nextVoiceId = 1;

    private ALDevice device;
    private ALContext context;
    private bool available;
    private bool efxSupported;
    private bool disposed;
    private Thread streamThread;
    private volatile bool running;

    public bool IsAvailable => available;

    public OpenAlAudioEngine()
    {
        try
        {
            device = ALC.OpenDevice(null);
            if (device == ALDevice.Null)
            {
                Engine.Log.Warning("[audio] ALC.OpenDevice(null) returned null; audio disabled");
                return;
            }

            context = ALC.CreateContext(device, (int[])null);
            if (context == ALContext.Null || !ALC.MakeContextCurrent(context))
            {
                Engine.Log.Warning("[audio] Failed to create/activate OpenAL context; audio disabled");
                if (context != ALContext.Null)
                {
                    ALC.DestroyContext(context);
                    context = ALContext.Null;
                }

                ALC.CloseDevice(device);
                device = ALDevice.Null;
                return;
            }

            AL.DistanceModel(ALDistanceModel.LinearDistanceClamped);
            AL.Listener(ALListenerf.Gain, 1f);
            AL.Listener(ALListener3f.Position, 0f, 24f, 0f);
            float[] orientation = { 0f, -1f, 0f, 0f, 0f, -1f };
            AL.Listener(ALListenerfv.Orientation, orientation);

            efxSupported = ALC.EFX.IsExtensionPresent(device);
            available = true;
            running = true;
            streamThread = new Thread(StreamPumpLoop)
            {
                IsBackground = true,
                Name = "RimWorld-OpenAL-Stream"
            };
            streamThread.Start();

            string renderer = AL.Get(ALGetString.Renderer) ?? "OpenAL";
            Engine.Log.Message($"[audio] OpenAL initialized ({renderer}, efx={efxSupported})");
        }
        catch (Exception ex)
        {
            available = false;
            Engine.Log.Warning($"[audio] OpenAL init failed: {ex.Message}");
        }
    }

    public int RegisterClipFromFile(string path)
    {
        lock (gate)
        {
            int id = nextClipId++;
            clips[id] = new ClipRecord { FilePath = path };
            return id;
        }
    }

    public int RegisterClipFromPcm16(short[] pcm16, int channels, int sampleRate)
    {
        int ch = Math.Max(1, channels);
        int sr = Math.Max(1, sampleRate);
        short[] copy = pcm16 is null ? new short[ch] : (short[])pcm16.Clone();
        long frames = Math.Max(1, copy.Length / ch);
        lock (gate)
        {
            int id = nextClipId++;
            clips[id] = new ClipRecord
            {
                Channels = ch,
                SampleRate = sr,
                TotalFrames = frames,
                Probed = true,
                Streamed = false,
                Pcm16 = copy
            };
            return id;
        }
    }

    public void MarkClipKeepStereo(int clipId)
    {
        ClipRecord clip;
        lock (gate)
        {
            if (!clips.TryGetValue(clipId, out clip))
            {
                return;
            }
        }

        clip.KeepStereo = true;
    }

    public void GetClipInfo(int clipId, out int channels, out int sampleRate, out long totalFrames, out float lengthSeconds)
    {
        ClipRecord clip;
        lock (gate)
        {
            if (!clips.TryGetValue(clipId, out clip))
            {
                channels = 1;
                sampleRate = 44100;
                totalFrames = 44100;
                lengthSeconds = 1f;
                return;
            }
        }

        EnsureMetadata(clip);
        channels = clip.Channels;
        sampleRate = clip.SampleRate;
        totalFrames = clip.TotalFrames;
        lengthSeconds = totalFrames > 0 ? (float)totalFrames / Math.Max(1, sampleRate) : 0.05f;
    }

    public bool TryReadClipPcm(int clipId, float[] destination, int offsetSamples)
    {
        if (destination is null || destination.Length == 0 || offsetSamples < 0)
        {
            return false;
        }

        ClipRecord clip;
        lock (gate)
        {
            if (!clips.TryGetValue(clipId, out clip))
            {
                return false;
            }
        }

        EnsureMetadata(clip);
        if (clip.Pcm16 is null && !string.IsNullOrEmpty(clip.FilePath))
        {
            if (!OggDecoder.DecodeAllPcm16(clip.FilePath, out int ch, out int sr, out short[] decoded))
            {
                return false;
            }

            clip.Channels = ch;
            clip.SampleRate = sr;
            clip.Pcm16 = decoded;
        }

        if (clip.Pcm16 is null || clip.Pcm16.Length == 0)
        {
            return false;
        }

        int chCount = Math.Max(1, clip.Channels);
        int start = offsetSamples * chCount;
        for (int i = 0; i < destination.Length; i++)
        {
            int srcIdx = start + i;
            destination[i] = srcIdx >= 0 && srcIdx < clip.Pcm16.Length ? clip.Pcm16[srcIdx] / 32768f : 0f;
        }

        return true;
    }

    public bool TryWriteClipPcm(int clipId, float[] source, int offsetSamples)
    {
        if (source is null || source.Length == 0 || offsetSamples < 0)
        {
            return false;
        }

        ClipRecord clip;
        lock (gate)
        {
            if (!clips.TryGetValue(clipId, out clip))
            {
                return false;
            }
        }

        EnsureMetadata(clip);
        if (clip.Pcm16 is null)
        {
            long totalSamples = Math.Max(1, clip.TotalFrames) * Math.Max(1, clip.Channels);
            clip.Pcm16 = new short[totalSamples];
        }

        int start = offsetSamples * Math.Max(1, clip.Channels);
        int count = Math.Min(source.Length, Math.Max(0, clip.Pcm16.Length - start));
        for (int i = 0; i < count; i++)
        {
            float clamped = Math.Clamp(source[i], -1f, 1f);
            clip.Pcm16[start + i] = (short)Math.Round(clamped * 32767f);
        }

        lock (gate)
        {
            if (clip.AlBuffer2D != 0 && available)
            {
                ALFormat fmt = clip.Channels == 1 ? ALFormat.Mono16 : ALFormat.Stereo16;
                AL.BufferData(clip.AlBuffer2D, fmt, ref clip.Pcm16[0], clip.Pcm16.Length * 2, clip.SampleRate);
            }

            if (clip.AlBufferMono != 0 && clip.Channels > 1 && available)
            {
                clip.MonoPcm16 = OggDecoder.DownmixToMono(clip.Pcm16, clip.Channels);
                AL.BufferData(clip.AlBufferMono, ALFormat.Mono16, ref clip.MonoPcm16[0], clip.MonoPcm16.Length * 2, clip.SampleRate);
            }
        }

        return true;
    }

    public int CreateVoice(
        int clipId,
        bool loop,
        float volume,
        float pitch,
        bool mute,
        float spatialBlend,
        float minDistance,
        float maxDistance,
        float x,
        float y,
        float z,
        float startTimeSeconds,
        float delaySeconds,
        bool startPaused,
        bool hasLowPass,
        float lowPassCutoffHz)
    {
        if (!available || disposed)
        {
            return 0;
        }

        ClipRecord clip;
        lock (gate)
        {
            if (!clips.TryGetValue(clipId, out clip))
            {
                return 0;
            }
        }

        EnsureMetadata(clip);
        bool wantMono = spatialBlend > 0f && clip.Channels > 1;
        bool useStreaming = clip.Streamed && !string.IsNullOrEmpty(clip.FilePath);
        int staticBuffer = 0;
        if (!useStreaming)
        {
            staticBuffer = EnsureStaticBuffer(clip, wantMono);
            if (staticBuffer == 0)
            {
                return 0;
            }
        }

        lock (gate)
        {
            if (!available || disposed)
            {
                return 0;
            }

            PruneFinishedVoicesLocked();
            if (voices.Count >= MaxActiveVoices)
            {
                EvictOldestVoiceLocked();
            }

            int alSource = AL.GenSource();
            if (alSource == 0)
            {
                return 0;
            }

            int voiceId = nextVoiceId++;
            var voice = new VoiceRecord
            {
                VoiceId = voiceId,
                AlSource = alSource,
                Clip = clip,
                IsStreaming = useStreaming,
                StreamMonoDownmix = wantMono,
                Loop = loop,
                Paused = startPaused,
                Mute = mute,
                Volume = volume,
                Pitch = pitch,
                SpatialBlend = spatialBlend,
                MinDistance = minDistance,
                MaxDistance = maxDistance,
                X = x,
                Y = y,
                Z = z,
                HasLowPass = hasLowPass,
                LowPassCutoffHz = lowPassCutoffHz
            };

            if (delaySeconds > 0f)
            {
                voice.HasDelayedStart = true;
                voice.DelayedStartTimestamp = Stopwatch.GetTimestamp() + (long)(delaySeconds * Stopwatch.Frequency);
            }

            ApplyGainLocked(voice);
            ApplyPitchLocked(voice);
            ApplySpatialLocked(voice);
            ApplyLowPassLocked(voice);

            if (useStreaming)
            {
                var reader = new OggDecoder.StreamReader();
                if (!reader.Open(clip.FilePath))
                {
                    AL.DeleteSource(alSource);
                    return 0;
                }

                voice.Reader = reader;
                voice.StreamBuffers = AL.GenBuffers(StreamBufferCount);
                voice.StreamBufferFrames = new int[StreamBufferCount];
                long startFrame = startTimeSeconds > 0f ? (long)Math.Round(startTimeSeconds * clip.SampleRate) : 0;
                if (startFrame > 0 && clip.TotalFrames > 0)
                {
                    startFrame %= clip.TotalFrames;
                    reader.SeekFrame(startFrame);
                }

                voice.QueuedFramesBase = startFrame;
                AL.Source(alSource, ALSourceb.Looping, false);
                FillInitialStreamBuffersLocked(voice);
            }
            else
            {
                AL.Source(alSource, ALSourcei.Buffer, staticBuffer);
                AL.Source(alSource, ALSourceb.Looping, loop);
                if (startTimeSeconds > 0f)
                {
                    int sampleOffset = (int)Math.Round(startTimeSeconds * clip.SampleRate);
                    if (clip.TotalFrames > 0)
                    {
                        sampleOffset = (int)(sampleOffset % clip.TotalFrames);
                    }

                    AL.Source(alSource, ALSourcei.SampleOffset, Math.Max(0, sampleOffset));
                }
            }

            voices[voiceId] = voice;
            if (!startPaused && !voice.HasDelayedStart)
            {
                AL.SourcePlay(alSource);
            }

            return voiceId;
        }
    }

    public void UpdateVoiceVolume(int voiceId, float volume, bool mute)
    {
        lock (gate)
        {
            if (voices.TryGetValue(voiceId, out var voice) && !voice.Stopped)
            {
                voice.Volume = volume;
                voice.Mute = mute;
                ApplyGainLocked(voice);
            }
        }
    }

    public void UpdateVoicePitch(int voiceId, float pitch)
    {
        lock (gate)
        {
            if (voices.TryGetValue(voiceId, out var voice) && !voice.Stopped)
            {
                voice.Pitch = pitch;
                ApplyPitchLocked(voice);
            }
        }
    }

    public void UpdateVoiceLoop(int voiceId, bool loop)
    {
        lock (gate)
        {
            if (voices.TryGetValue(voiceId, out var voice) && !voice.Stopped)
            {
                voice.Loop = loop;
                if (!voice.IsStreaming)
                {
                    AL.Source(voice.AlSource, ALSourceb.Looping, loop);
                }
            }
        }
    }

    public void UpdateVoiceSpatial(int voiceId, float spatialBlend, float minDistance, float maxDistance, float x, float y, float z)
    {
        lock (gate)
        {
            if (voices.TryGetValue(voiceId, out var voice) && !voice.Stopped)
            {
                voice.SpatialBlend = spatialBlend;
                voice.MinDistance = minDistance;
                voice.MaxDistance = maxDistance;
                voice.X = x;
                voice.Y = y;
                voice.Z = z;
                ApplySpatialLocked(voice);
            }
        }
    }

    public void UpdateVoiceLowPass(int voiceId, bool enabled, float cutoffHz)
    {
        lock (gate)
        {
            if (voices.TryGetValue(voiceId, out var voice) && !voice.Stopped)
            {
                voice.HasLowPass = enabled;
                voice.LowPassCutoffHz = cutoffHz;
                ApplyLowPassLocked(voice);
            }
        }
    }

    public void SetVoicePositionSeconds(int voiceId, float seconds)
    {
        lock (gate)
        {
            if (!voices.TryGetValue(voiceId, out var voice) || voice.Stopped)
            {
                return;
            }

            int sr = Math.Max(1, voice.Clip.SampleRate);
            long frame = Math.Max(0, (long)Math.Round(seconds * sr));
            if (voice.Clip.TotalFrames > 0)
            {
                frame %= voice.Clip.TotalFrames;
            }

            if (!voice.IsStreaming)
            {
                AL.Source(voice.AlSource, ALSourcei.SampleOffset, (int)frame);
                return;
            }

            AL.SourceStop(voice.AlSource);
            UnqueueAllStreamBuffersLocked(voice);
            voice.Reader.SeekFrame(frame);
            voice.QueuedFramesBase = frame;
            voice.StreamEof = false;
            FillInitialStreamBuffersLocked(voice);
            if (!voice.Paused && !voice.HasDelayedStart)
            {
                AL.SourcePlay(voice.AlSource);
            }
        }
    }

    public float GetVoicePositionSeconds(int voiceId)
    {
        lock (gate)
        {
            if (!voices.TryGetValue(voiceId, out var voice) || voice.Stopped)
            {
                return 0f;
            }

            int sampleOffset = AL.GetSource(voice.AlSource, ALGetSourcei.SampleOffset);
            int sr = Math.Max(1, voice.Clip.SampleRate);
            if (!voice.IsStreaming)
            {
                return (float)sampleOffset / sr;
            }

            long total = voice.QueuedFramesBase + sampleOffset;
            if (voice.Clip.TotalFrames > 0)
            {
                total %= voice.Clip.TotalFrames;
            }

            return (float)total / sr;
        }
    }

    public void PauseVoice(int voiceId)
    {
        lock (gate)
        {
            if (voices.TryGetValue(voiceId, out var voice) && !voice.Stopped)
            {
                voice.Paused = true;
                AL.SourcePause(voice.AlSource);
            }
        }
    }

    public void UnPauseVoice(int voiceId)
    {
        lock (gate)
        {
            if (voices.TryGetValue(voiceId, out var voice) && !voice.Stopped)
            {
                voice.Paused = false;
                if (!voice.HasDelayedStart)
                {
                    AL.SourcePlay(voice.AlSource);
                }
            }
        }
    }

    public void StopVoice(int voiceId)
    {
        lock (gate)
        {
            if (voices.TryGetValue(voiceId, out var voice))
            {
                DestroyVoiceLocked(voice);
                voices.Remove(voiceId);
            }
        }
    }

    public bool IsVoicePlaying(int voiceId)
    {
        lock (gate)
        {
            if (!voices.TryGetValue(voiceId, out var voice) || voice.Stopped || voice.Paused)
            {
                return false;
            }

            if (voice.HasDelayedStart)
            {
                return true;
            }

            var state = (ALSourceState)AL.GetSource(voice.AlSource, ALGetSourcei.SourceState);
            if (state == ALSourceState.Playing)
            {
                return true;
            }

            if (voice.IsStreaming && !voice.StreamEof)
            {
                return true;
            }

            DestroyVoiceLocked(voice);
            voices.Remove(voiceId);
            return false;
        }
    }

    public void SetListener(float x, float y, float z, float fx, float fy, float fz, float ux, float uy, float uz, float masterVolume)
    {
        if (!available || disposed)
        {
            return;
        }

        lock (gate)
        {
            if (!available || disposed)
            {
                return;
            }

            AL.Listener(ALListenerf.Gain, Math.Clamp(masterVolume, 0f, 2f));
            AL.Listener(ALListener3f.Position, x, y, -z);
            float[] orientation = { fx, fy, -fz, ux, uy, -uz };
            AL.Listener(ALListenerfv.Orientation, orientation);
        }
    }

    private void EnsureMetadata(ClipRecord clip)
    {
        if (clip.Probed)
        {
            return;
        }

        lock (clip.DecodeGate)
        {
            if (clip.Probed)
            {
                return;
            }

            if (!string.IsNullOrEmpty(clip.FilePath) && OggDecoder.Probe(clip.FilePath, out int ch, out int sr, out long frames))
            {
                clip.Channels = ch;
                clip.SampleRate = sr;
                clip.TotalFrames = frames;
                long pcmBytes = frames * ch * 2L;
                clip.Streamed = pcmBytes > StreamingThresholdBytes;
            }

            clip.Probed = true;
        }
    }

    private int EnsureStaticBuffer(ClipRecord clip, bool wantMono)
    {
        lock (clip.DecodeGate)
        {
            if (wantMono && clip.AlBufferMono != 0)
            {
                return clip.AlBufferMono;
            }

            if (!wantMono && clip.AlBuffer2D != 0)
            {
                return clip.AlBuffer2D;
            }

            if (clip.Pcm16 is null)
            {
                if (!string.IsNullOrEmpty(clip.FilePath) && OggDecoder.DecodeAllPcm16(clip.FilePath, out int ch, out int sr, out short[] pcm))
                {
                    clip.Channels = ch;
                    clip.SampleRate = sr;
                    clip.TotalFrames = Math.Max(1, pcm.Length / Math.Max(1, ch));
                    clip.Pcm16 = pcm;
                }
                else
                {
                    clip.Pcm16 = new short[clip.Channels];
                }
            }

            short[] uploadData;
            ALFormat format;
            if (wantMono && clip.Channels > 1)
            {
                clip.MonoPcm16 ??= OggDecoder.DownmixToMono(clip.Pcm16, clip.Channels);
                uploadData = clip.MonoPcm16;
                format = ALFormat.Mono16;
            }
            else
            {
                uploadData = clip.Pcm16;
                format = clip.Channels == 1 ? ALFormat.Mono16 : ALFormat.Stereo16;
            }

            if (uploadData.Length == 0)
            {
                uploadData = new short[format == ALFormat.Mono16 ? 1 : 2];
            }

            lock (gate)
            {
                if (!available || disposed)
                {
                    return 0;
                }

                if (wantMono && clip.Channels > 1)
                {
                    if (clip.AlBufferMono == 0)
                    {
                        clip.AlBufferMono = AL.GenBuffer();
                        AL.BufferData(clip.AlBufferMono, ALFormat.Mono16, ref uploadData[0], uploadData.Length * 2, clip.SampleRate);
                    }

                    return clip.AlBufferMono;
                }

                if (clip.AlBuffer2D == 0)
                {
                    clip.AlBuffer2D = AL.GenBuffer();
                    AL.BufferData(clip.AlBuffer2D, format, ref uploadData[0], uploadData.Length * 2, clip.SampleRate);
                }

                return clip.AlBuffer2D;
            }
        }
    }

    private void FillInitialStreamBuffersLocked(VoiceRecord voice)
    {
        for (int i = 0; i < StreamBufferCount; i++)
        {
            int bufId = voice.StreamBuffers[i];
            if (!RefillStreamBufferLocked(voice, bufId, i))
            {
                break;
            }

            AL.SourceQueueBuffer(voice.AlSource, bufId);
            voice.QueuedCount++;
        }
    }

    private bool RefillStreamBufferLocked(VoiceRecord voice, int bufId, int slotIndex)
    {
        int ch = Math.Max(1, voice.Reader.Channels);
        int neededSamples = StreamChunkFrames * ch;
        if (voice.StreamScratch is null || voice.StreamScratch.Length < neededSamples)
        {
            voice.StreamScratch = new short[neededSamples];
        }

        int totalFrames = 0;
        while (totalFrames < StreamChunkFrames)
        {
            int read = voice.Reader.ReadFrames(voice.StreamScratch, StreamChunkFrames - totalFrames);
            if (read > 0)
            {
                if (totalFrames > 0)
                {
                    break;
                }

                totalFrames += read;
                break;
            }

            if (voice.Loop)
            {
                voice.Reader.SeekFrame(0);
                read = voice.Reader.ReadFrames(voice.StreamScratch, StreamChunkFrames);
                if (read > 0)
                {
                    totalFrames = read;
                }

                break;
            }

            voice.StreamEof = true;
            break;
        }

        if (totalFrames <= 0)
        {
            return false;
        }

        voice.StreamBufferFrames[slotIndex] = totalFrames;
        if (voice.StreamMonoDownmix && ch > 1)
        {
            if (voice.MonoScratch is null || voice.MonoScratch.Length < totalFrames)
            {
                voice.MonoScratch = new short[totalFrames];
            }

            for (int f = 0; f < totalFrames; f++)
            {
                int sum = 0;
                int b = f * ch;
                for (int c = 0; c < ch; c++)
                {
                    sum += voice.StreamScratch[b + c];
                }

                int avg = sum / ch;
                voice.MonoScratch[f] = (short)Math.Clamp(avg, short.MinValue, short.MaxValue);
            }

            AL.BufferData(bufId, ALFormat.Mono16, ref voice.MonoScratch[0], totalFrames * 2, voice.Reader.SampleRate);
        }
        else
        {
            ALFormat fmt = ch == 1 ? ALFormat.Mono16 : ALFormat.Stereo16;
            AL.BufferData(bufId, fmt, ref voice.StreamScratch[0], totalFrames * ch * 2, voice.Reader.SampleRate);
        }

        return true;
    }

    private void UnqueueAllStreamBuffersLocked(VoiceRecord voice)
    {
        int queued = AL.GetSource(voice.AlSource, ALGetSourcei.BuffersQueued);
        for (int i = 0; i < queued; i++)
        {
            AL.SourceUnqueueBuffer(voice.AlSource);
        }

        voice.QueuedCount = 0;
    }

    private void ApplyGainLocked(VoiceRecord voice)
    {
        float gain = voice.Mute ? 0f : Math.Clamp(voice.Volume, 0f, 4f);
        AL.Source(voice.AlSource, ALSourcef.Gain, gain);
    }

    private void ApplyPitchLocked(VoiceRecord voice)
    {
        float pitch = float.IsNaN(voice.Pitch) || float.IsInfinity(voice.Pitch) ? 1f : Math.Clamp(voice.Pitch, 0.05f, 4f);
        AL.Source(voice.AlSource, ALSourcef.Pitch, pitch);
    }

    private void ApplySpatialLocked(VoiceRecord voice)
    {
        if (voice.SpatialBlend <= 0f)
        {
            AL.Source(voice.AlSource, ALSourceb.SourceRelative, true);
            AL.Source(voice.AlSource, ALSource3f.Position, 0f, 0f, 0f);
            AL.Source(voice.AlSource, ALSourcef.RolloffFactor, 0f);
            return;
        }

        float minD = Math.Max(0.1f, voice.MinDistance);
        float maxD = Math.Max(minD + 0.1f, voice.MaxDistance);
        AL.Source(voice.AlSource, ALSourceb.SourceRelative, false);
        AL.Source(voice.AlSource, ALSource3f.Position, voice.X, voice.Y, -voice.Z);
        AL.Source(voice.AlSource, ALSourcef.ReferenceDistance, minD);
        AL.Source(voice.AlSource, ALSourcef.MaxDistance, maxD);
        AL.Source(voice.AlSource, ALSourcef.RolloffFactor, Math.Clamp(voice.SpatialBlend, 0f, 1f));
    }

    private void ApplyLowPassLocked(VoiceRecord voice)
    {
        if (!efxSupported)
        {
            return;
        }

        if (!voice.HasLowPass)
        {
            if (voice.EfxFilterId != 0)
            {
                ALC.EFX.Source(voice.AlSource, EFXSourceInteger.DirectFilter, 0);
            }

            return;
        }

        if (voice.EfxFilterId == 0)
        {
            int filter = 0;
            ALC.EFX.GenFilters(1, ref filter);
            if (filter == 0)
            {
                return;
            }

            ALC.EFX.Filter(filter, FilterInteger.FilterType, (int)FilterType.Lowpass);
            voice.EfxFilterId = filter;
        }

        float gainHf = Math.Clamp(voice.LowPassCutoffHz / 22000f, 0.01f, 1f);
        ALC.EFX.Filter(voice.EfxFilterId, FilterFloat.LowpassGain, 1f);
        ALC.EFX.Filter(voice.EfxFilterId, FilterFloat.LowpassGainHF, gainHf);
        ALC.EFX.Source(voice.AlSource, EFXSourceInteger.DirectFilter, voice.EfxFilterId);
    }

    private void PruneFinishedVoicesLocked()
    {
        recycleList.Clear();
        foreach (var pair in voices)
        {
            var v = pair.Value;
            if (v.Stopped || v.Paused || v.HasDelayedStart)
            {
                continue;
            }

            var state = (ALSourceState)AL.GetSource(v.AlSource, ALGetSourcei.SourceState);
            if (state == ALSourceState.Stopped && (!v.IsStreaming || v.StreamEof))
            {
                recycleList.Add(pair.Key);
            }
        }

        for (int i = 0; i < recycleList.Count; i++)
        {
            int id = recycleList[i];
            if (voices.TryGetValue(id, out var v))
            {
                DestroyVoiceLocked(v);
                voices.Remove(id);
            }
        }
    }

    private void EvictOldestVoiceLocked()
    {
        int oldestId = 0;
        foreach (int id in voices.Keys)
        {
            if (oldestId == 0 || id < oldestId)
            {
                oldestId = id;
            }
        }

        if (oldestId != 0 && voices.TryGetValue(oldestId, out var v))
        {
            DestroyVoiceLocked(v);
            voices.Remove(oldestId);
        }
    }

    private void DestroyVoiceLocked(VoiceRecord voice)
    {
        if (voice.Stopped)
        {
            return;
        }

        voice.Stopped = true;
        if (voice.AlSource != 0)
        {
            AL.SourceStop(voice.AlSource);
            if (voice.EfxFilterId != 0 && efxSupported)
            {
                ALC.EFX.Source(voice.AlSource, EFXSourceInteger.DirectFilter, 0);
                int f = voice.EfxFilterId;
                ALC.EFX.DeleteFilters(1, ref f);
                voice.EfxFilterId = 0;
            }

            if (voice.IsStreaming)
            {
                UnqueueAllStreamBuffersLocked(voice);
                if (voice.StreamBuffers is not null)
                {
                    AL.DeleteBuffers(voice.StreamBuffers);
                    voice.StreamBuffers = null;
                }
            }
            else
            {
                AL.Source(voice.AlSource, ALSourcei.Buffer, 0);
            }

            AL.DeleteSource(voice.AlSource);
            voice.AlSource = 0;
        }

        voice.Reader?.Dispose();
        voice.Reader = null;
    }

    private void StreamPumpLoop()
    {
        var toRemove = new List<int>();
        while (running)
        {
            Thread.Sleep(15);
            if (!running)
            {
                break;
            }

            long nowTicks = Stopwatch.GetTimestamp();
            lock (gate)
            {
                if (!available || disposed)
                {
                    break;
                }

                toRemove.Clear();
                foreach (var pair in voices)
                {
                    var v = pair.Value;
                    if (v.Stopped || v.Paused)
                    {
                        continue;
                    }

                    if (v.HasDelayedStart)
                    {
                        if (nowTicks >= v.DelayedStartTimestamp)
                        {
                            v.HasDelayedStart = false;
                            AL.SourcePlay(v.AlSource);
                        }

                        continue;
                    }

                    if (!v.IsStreaming)
                    {
                        continue;
                    }

                    int processed = AL.GetSource(v.AlSource, ALGetSourcei.BuffersProcessed);
                    for (int i = 0; i < processed; i++)
                    {
                        int bufId = AL.SourceUnqueueBuffer(v.AlSource);
                        v.QueuedCount = Math.Max(0, v.QueuedCount - 1);
                        int slot = Array.IndexOf(v.StreamBuffers, bufId);
                        if (slot >= 0)
                        {
                            v.QueuedFramesBase += v.StreamBufferFrames[slot];
                            if (!v.StreamEof && RefillStreamBufferLocked(v, bufId, slot))
                            {
                                AL.SourceQueueBuffer(v.AlSource, bufId);
                                v.QueuedCount++;
                            }
                        }
                    }

                    var state = (ALSourceState)AL.GetSource(v.AlSource, ALGetSourcei.SourceState);
                    if (state != ALSourceState.Playing)
                    {
                        if (v.QueuedCount > 0)
                        {
                            AL.SourcePlay(v.AlSource);
                        }
                        else if (v.StreamEof)
                        {
                            toRemove.Add(pair.Key);
                        }
                    }
                }

                for (int i = 0; i < toRemove.Count; i++)
                {
                    int id = toRemove[i];
                    if (voices.TryGetValue(id, out var v))
                    {
                        DestroyVoiceLocked(v);
                        voices.Remove(id);
                    }
                }
            }
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        running = false;
        try
        {
            streamThread?.Join(500);
        }
        catch
        {
        }

        lock (gate)
        {
            foreach (var v in voices.Values)
            {
                DestroyVoiceLocked(v);
            }

            voices.Clear();
            foreach (var c in clips.Values)
            {
                if (c.AlBuffer2D != 0 && available)
                {
                    AL.DeleteBuffer(c.AlBuffer2D);
                    c.AlBuffer2D = 0;
                }

                if (c.AlBufferMono != 0 && available)
                {
                    AL.DeleteBuffer(c.AlBufferMono);
                    c.AlBufferMono = 0;
                }
            }

            clips.Clear();
            available = false;
            if (context != ALContext.Null)
            {
                ALC.MakeContextCurrent(ALContext.Null);
                ALC.DestroyContext(context);
                context = ALContext.Null;
            }

            if (device != ALDevice.Null)
            {
                ALC.CloseDevice(device);
                device = ALDevice.Null;
            }
        }
    }
}
