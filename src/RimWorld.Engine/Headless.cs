namespace RimWorld.Engine;

public sealed class ConsoleLog : ILog
{
    private readonly object gate = new();

    public void Message(string message)
    {
        Write("LOG", message);
    }

    public void Warning(string message)
    {
        Write("WARN", message);
    }

    public void Error(string message)
    {
        Write("ERROR", message);
    }

    public void Exception(Exception exception)
    {
        Write("EXC", exception?.ToString() ?? "null");
    }

    private void Write(string level, string message)
    {
        lock (gate)
        {
            string line = $"[{level}] {message}";
            Console.WriteLine(line);
            if (!string.IsNullOrEmpty(Engine.LogPath))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Engine.LogPath) ?? ".");
                    File.AppendAllText(Engine.LogPath, line + Environment.NewLine);
                }
                catch
                {
                }
            }
        }
    }
}

public sealed class HeadlessGraphics : IGraphics
{
    private readonly object gate = new();
    private readonly List<string> texts = new();
    private int textures;

    public int Width => Engine.ScreenWidth;
    public int Height => Engine.ScreenHeight;
    public bool IsFullscreen => false;
    public IReadOnlyList<DisplayResolution> AvailableResolutions =>
        new[] { new DisplayResolution(Width, Height, 60) };

    public void SetResolution(int width, int height, DisplayWindowMode mode, int refreshRate = 0)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        Engine.ScreenWidth = width;
        Engine.ScreenHeight = height;
    }

    public void Clear(uint rgba)
    {
    }

    public void DrawTexture(int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        if (texture >= 0)
        {
            Interlocked.Increment(ref textures);
        }
    }

    public void DrawText(string text, float x, float y, float width, float height, string fontName, int fontSize, uint rgba, int alignment, bool wordWrap, bool richText = false, int fontStyle = 0, uint baseStyleRgba = 0xFFFFFFFF, float textScale = 1f)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        lock (gate)
        {
            if (texts.Count < 500000)
            {
                texts.Add($"{x:0},{y:0} {width:0}x{height:0} f{fontSize} {text}");
            }
        }
    }

    public void SetClip(float x, float y, float width, float height)
    {
    }

    public void ResetClip()
    {
    }

    public void Present()
    {
    }

    public void FlushMeshes()
    {
        List<MeshDrawItem> items = EngineMeshQueue.Drain();
        EngineMeshQueue.Return(items);
    }

    public Task<byte[]> ReadTexturePixelsAsync(int textureId)
    {
        return Task.FromResult(Engine.GetTexture(textureId)?.Rgba);
    }

    public void Dump(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        lock (gate)
        {
            File.WriteAllLines(path, texts);
        }
    }
}

public sealed class HeadlessAudio : IAudio
{
    private sealed class ClipEntry
    {
        public string FilePath;
        public short[] Pcm16;
        public int Channels = 1;
        public int SampleRate = 44100;
        public long TotalFrames = 44100;
        public bool Probed;
    }

    private readonly object gate = new();
    private readonly Dictionary<int, ClipEntry> clips = new();
    private int nextClipId = 1;

    public int RegisterClipFromFile(string path)
    {
        lock (gate)
        {
            int id = nextClipId++;
            clips[id] = new ClipEntry { FilePath = path };
            return id;
        }
    }

    public int RegisterClipFromPcm16(short[] pcm16, int channels, int sampleRate)
    {
        lock (gate)
        {
            int ch = Math.Max(1, channels);
            int sr = Math.Max(1, sampleRate);
            long frames = pcm16 is null ? 0 : pcm16.Length / ch;
            int id = nextClipId++;
            clips[id] = new ClipEntry
            {
                Pcm16 = pcm16,
                Channels = ch,
                SampleRate = sr,
                TotalFrames = Math.Max(1, frames),
                Probed = true
            };
            return id;
        }
    }

    public void MarkClipKeepStereo(int clipId)
    {
    }

    public void GetClipInfo(int clipId, out int channels, out int sampleRate, out long totalFrames, out float lengthSeconds)
    {
        ClipEntry entry;
        lock (gate)
        {
            if (!clips.TryGetValue(clipId, out entry))
            {
                channels = 1;
                sampleRate = 44100;
                totalFrames = 44100;
                lengthSeconds = 1f;
                return;
            }
        }

        if (!entry.Probed && !string.IsNullOrEmpty(entry.FilePath))
        {
            if (OggDecoder.Probe(entry.FilePath, out int ch, out int sr, out long tf))
            {
                entry.Channels = ch;
                entry.SampleRate = sr;
                entry.TotalFrames = tf;
            }
            entry.Probed = true;
        }

        channels = entry.Channels;
        sampleRate = entry.SampleRate;
        totalFrames = entry.TotalFrames;
        lengthSeconds = totalFrames > 0 ? (float)totalFrames / Math.Max(1, sampleRate) : 0.05f;
    }

    public bool TryReadClipPcm(int clipId, float[] destination, int offsetSamples) => false;
    public bool TryWriteClipPcm(int clipId, float[] source, int offsetSamples) => false;
    public int CreateVoice(int clipId, bool loop, float volume, float pitch, bool mute, float spatialBlend, float minDistance, float maxDistance, float x, float y, float z, float startTimeSeconds, float delaySeconds, bool startPaused, bool hasLowPass, float lowPassCutoffHz) => 0;
    public void UpdateVoiceVolume(int voiceId, float volume, bool mute) { }
    public void UpdateVoicePitch(int voiceId, float pitch) { }
    public void UpdateVoiceLoop(int voiceId, bool loop) { }
    public void UpdateVoiceSpatial(int voiceId, float spatialBlend, float minDistance, float maxDistance, float x, float y, float z) { }
    public void UpdateVoiceLowPass(int voiceId, bool enabled, float cutoffHz) { }
    public void SetVoicePositionSeconds(int voiceId, float seconds) { }
    public float GetVoicePositionSeconds(int voiceId) => 0f;
    public void PauseVoice(int voiceId) { }
    public void UnPauseVoice(int voiceId) { }
    public void StopVoice(int voiceId) { }
    public bool IsVoicePlaying(int voiceId) => false;
    public void SetListener(float x, float y, float z, float fx, float fy, float fz, float ux, float uy, float uz, float masterVolume) { }
    public void Dispose() { }
}
