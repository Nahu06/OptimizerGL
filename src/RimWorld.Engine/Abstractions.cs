namespace RimWorld.Engine;

public interface ILog
{
    void Message(string message);
    void Warning(string message);
    void Error(string message);
    void Exception(Exception exception);
}

public interface IGraphics
{
    int Width { get; }
    int Height { get; }
    bool IsFullscreen { get; }
    IReadOnlyList<DisplayResolution> AvailableResolutions { get; }
    void SetResolution(int width, int height, DisplayWindowMode mode, int refreshRate = 0);
    void Clear(uint rgba);
    void DrawTexture(int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba);
    void BlitToRenderTarget(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
    }
    bool BlitToRenderTargetAndWait(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        return false;
    }
    bool BlitFramebuffer(int sourceId, int targetId)
    {
        return false;
    }
    Task<byte[]> ReadTexturePixelsAsync(int textureId)
    {
        return Task.FromResult<byte[]>(null);
    }
    void DrawUiQuad(int texture, int maskTexture, int uiMode, float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, float u0, float v0, float u1, float v1, uint vColor, uint matColor, uint colorTwo)
    {
        float minX = Math.Min(Math.Min(x0, x1), Math.Min(x2, x3));
        float maxX = Math.Max(Math.Max(x0, x1), Math.Max(x2, x3));
        float minY = Math.Min(Math.Min(y0, y1), Math.Min(y2, y3));
        float maxY = Math.Max(Math.Max(y0, y1), Math.Max(y2, y3));
        DrawTexture(texture, minX, minY, maxX - minX, maxY - minY, u0, v0, u1, v1, vColor);
    }
    void DrawText(string text, float x, float y, float width, float height, string fontName, int fontSize, uint rgba, int alignment, bool wordWrap, bool richText = false, int fontStyle = 0, uint baseStyleRgba = 0xFFFFFFFF, float textScale = 1f);
    void MeasureText(string text, string fontName, int fontSize, float wrapWidth, out float width, out float height, bool richText = false, int fontStyle = 0)
    {
        float lineHeight = fontSize * 1.25f;
        float maxW = 0f;
        float curW = 0f;
        int lines = 1;
        if (!string.IsNullOrEmpty(text))
        {
            foreach (char ch in text)
            {
                if (ch == '\n')
                {
                    if (curW > maxW) maxW = curW;
                    curW = 0f;
                    lines++;
                }
                else
                {
                    curW += fontSize * 0.56f;
                    if (wrapWidth > 0f && curW > wrapWidth)
                    {
                        if (curW > maxW) maxW = curW;
                        curW = fontSize * 0.56f;
                        lines++;
                    }
                }
            }

            if (curW > maxW) maxW = curW;
        }

        width = maxW;
        height = lines * lineHeight;
    }
    void SetClip(float x, float y, float width, float height);
    void ResetClip();
    void Present();
    void FlushMeshes();
}

public interface IAudio : IDisposable
{
    int RegisterClipFromFile(string path);
    int RegisterClipFromPcm16(short[] pcm16, int channels, int sampleRate);
    void MarkClipKeepStereo(int clipId);
    void GetClipInfo(int clipId, out int channels, out int sampleRate, out long totalFrames, out float lengthSeconds);
    bool TryReadClipPcm(int clipId, float[] destination, int offsetSamples);
    bool TryWriteClipPcm(int clipId, float[] source, int offsetSamples);
    int CreateVoice(int clipId, bool loop, float volume, float pitch, bool mute, float spatialBlend, float minDistance, float maxDistance, float x, float y, float z, float startTimeSeconds, float delaySeconds, bool startPaused, bool hasLowPass, float lowPassCutoffHz);
    void UpdateVoiceVolume(int voiceId, float volume, bool mute);
    void UpdateVoicePitch(int voiceId, float pitch);
    void UpdateVoiceLoop(int voiceId, bool loop);
    void UpdateVoiceSpatial(int voiceId, float spatialBlend, float minDistance, float maxDistance, float x, float y, float z);
    void UpdateVoiceLowPass(int voiceId, bool enabled, float cutoffHz);
    void SetVoicePositionSeconds(int voiceId, float seconds);
    float GetVoicePositionSeconds(int voiceId);
    void PauseVoice(int voiceId);
    void UnPauseVoice(int voiceId);
    void StopVoice(int voiceId);
    bool IsVoicePlaying(int voiceId);
    void SetListener(float x, float y, float z, float fx, float fy, float fz, float ux, float uy, float uz, float masterVolume);
}
