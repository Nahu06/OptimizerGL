using System;
using System.Collections.Generic;
using System.Threading;

namespace RimWorld.Engine;

public sealed class RecordingGraphics : IGraphics, IDisposable
{
    internal sealed class RenderCommand
    {
        public int Kind;
        public int Texture;
        public int MaskTexture;
        public int UiMode;
        public float[] Corners;
        public float X;
        public float Y;
        public float Width;
        public float Height;
        public float U0;
        public float V0;
        public float U1;
        public float V1;
        public uint Color;
        public uint MatColor;
        public uint ColorTwo;
        public string Text;
        public string FontName;
        public int FontSize;
        public int Alignment;
        public bool WordWrap;
        public bool RichText;
        public int FontStyle;
        public float TextScale;

        public void Replay(GlGraphics inner)
        {
            switch (Kind)
            {
                case 0:
                    inner.DrawUiQuad(Texture, MaskTexture, UiMode, Corners, U0, V0, U1, V1, Color, MatColor, ColorTwo);
                    break;
                case 1:
                    inner.DrawTexture(Texture, X, Y, Width, Height, U0, V0, U1, V1, Color);
                    break;
                case 2:
                    inner.DrawText(Text, X, Y, Width, Height, FontName, FontSize, Color, Alignment, WordWrap, RichText, FontStyle, MatColor, TextScale);
                    break;
                case 3:
                    inner.SetClip(X, Y, Width, Height);
                    break;
                case 4:
                    inner.ResetClip();
                    break;
                case 5:
                    inner.BlitToRenderTarget(MaskTexture, Texture, X, Y, Width, Height, U0, V0, U1, V1, Color);
                    break;
            }
        }
    }

    private sealed class RenderFrameBundle
    {
        public uint ClearColor;
        public bool HasClear;
        public List<MeshDrawItem> Meshes = new();
        public readonly List<RenderCommand> Commands = new();
        public readonly Stack<RenderCommand> CommandPool = new();

        public RenderCommand RentCommand()
        {
            return CommandPool.Count == 0 ? new RenderCommand() : CommandPool.Pop();
        }

        public void ClearForReuse()
        {
            HasClear = false;
            for (int i = 0; i < Commands.Count; i++)
            {
                CommandPool.Push(Commands[i]);
            }

            Commands.Clear();
        }
    }

    private readonly GlGraphics inner;
    private RenderFrameBundle writeBundle = new();
    private RenderFrameBundle readBundle = new();
    private readonly AutoResetEvent bundleReady = new(false);
    private readonly AutoResetEvent bundleConsumed = new(true);
    private readonly object displayChangeGate = new();
    private bool hasPendingDisplayChange;
    private int pendingDisplayWidth;
    private int pendingDisplayHeight;
    private int pendingDisplayRefreshRate;
    private DisplayWindowMode pendingDisplayMode;
    private volatile bool shutdownRequested;
    private volatile Exception renderFailure;
    private Thread renderThread;
    private bool disposed;

    public RecordingGraphics(GlGraphics innerGraphics)
    {
        inner = innerGraphics;
    }

    public GlGraphics Inner => inner;

    public int Width => inner.Width;

    public int Height => inner.Height;

    public bool IsFullscreen => inner.IsFullscreen;

    public IReadOnlyList<DisplayResolution> AvailableResolutions => inner.AvailableResolutions;

    public void SetResolution(int width, int height, DisplayWindowMode mode, int refreshRate = 0)
    {
        lock (displayChangeGate)
        {
            hasPendingDisplayChange = true;
            pendingDisplayWidth = width;
            pendingDisplayHeight = height;
            pendingDisplayMode = mode;
            pendingDisplayRefreshRate = refreshRate;
        }
    }

    public void AttachThread(Thread thread)
    {
        renderThread = thread;
    }

    public void RenderLoop()
    {
        try
        {
            inner.MakeCurrentOnRenderThread();
            while (!shutdownRequested)
            {
                bundleReady.WaitOne();
                if (shutdownRequested)
                {
                    break;
                }

                RenderFrameBundle bundle = readBundle;
                inner.BeginGpuFrameTiming();
                inner.ApplyPendingViewport();
                if (bundle.HasClear)
                {
                    inner.Clear(bundle.ClearColor);
                }

                inner.SubmitMeshItems(bundle.Meshes);
                int commandIndex = 0;
                while (commandIndex < bundle.Commands.Count)
                {
                    RenderCommand command = bundle.Commands[commandIndex];
                    if (command.Kind == 5)
                    {
                        int batchEnd = commandIndex + 1;
                        while (batchEnd < bundle.Commands.Count && bundle.Commands[batchEnd].Kind == 5 &&
                               bundle.Commands[batchEnd].MaskTexture == command.MaskTexture)
                        {
                            batchEnd++;
                        }
                        inner.BlitToRenderTargetBatch(bundle.Commands, commandIndex, batchEnd);
                        commandIndex = batchEnd;
                        continue;
                    }

                    command.Replay(inner);
                    commandIndex++;
                }

                inner.EndGpuFrameTiming();
                inner.SwapBuffersOnRenderThread();
                bundle.ClearForReuse();
                bundleConsumed.Set();
            }
        }
        catch (Exception exception)
        {
            renderFailure = exception;
            Engine.Log.Exception(exception);
            bundleConsumed.Set();
        }
        finally
        {
            try
            {
                inner.Dispose();
            }
            catch
            {
            }
        }
    }

    public void AdoptLatestInput()
    {
        InputStateSnapshot snapshot = inner.LatestInputSnapshot;
        if (snapshot is not null)
        {
            InputState.AdoptSnapshot(snapshot);
        }
    }

    public void Clear(uint rgba)
    {
        writeBundle.ClearColor = rgba;
        writeBundle.HasClear = true;
    }

    public void DrawUiQuad(int texture, int maskTexture, int uiMode, float[] corners, float u0, float v0, float u1, float v1, uint vColor, uint matColor, uint colorTwo)
    {
        if (corners is null || corners.Length < 8)
        {
            return;
        }

        RenderCommand command = writeBundle.RentCommand();
        command.Kind = 0;
        command.Texture = texture;
        command.MaskTexture = maskTexture;
        command.UiMode = uiMode;
        command.Corners = (float[])corners.Clone();
        command.U0 = u0;
        command.V0 = v0;
        command.U1 = u1;
        command.V1 = v1;
        command.Color = vColor;
        command.MatColor = matColor;
        command.ColorTwo = colorTwo;
        writeBundle.Commands.Add(command);
    }

    public void BlitToRenderTarget(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        RenderCommand command = writeBundle.RentCommand();
        command.Kind = 5;
        command.MaskTexture = targetTextureId;
        command.Texture = texture;
        command.X = x;
        command.Y = y;
        command.Width = width;
        command.Height = height;
        command.U0 = u0;
        command.V0 = v0;
        command.U1 = u1;
        command.V1 = v1;
        command.Color = rgba;
        writeBundle.Commands.Add(command);
    }

    public void DrawTexture(int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        RenderCommand command = writeBundle.RentCommand();
        command.Kind = 1;
        command.Texture = texture;
        command.X = x;
        command.Y = y;
        command.Width = width;
        command.Height = height;
        command.U0 = u0;
        command.V0 = v0;
        command.U1 = u1;
        command.V1 = v1;
        command.Color = rgba;
        writeBundle.Commands.Add(command);
    }

    public void DrawText(string text, float x, float y, float width, float height, string fontName, int fontSize, uint rgba, int alignment, bool wordWrap, bool richText = false, int fontStyle = 0, uint baseStyleRgba = 0xFFFFFFFF, float textScale = 1f)
    {
        RenderCommand command = writeBundle.RentCommand();
        command.Kind = 2;
        command.Text = text ?? string.Empty;
        command.X = x;
        command.Y = y;
        command.Width = width;
        command.Height = height;
        command.FontName = fontName ?? string.Empty;
        command.FontSize = fontSize;
        command.Color = rgba;
        command.Alignment = alignment;
        command.WordWrap = wordWrap;
        command.RichText = richText;
        command.FontStyle = fontStyle;
        command.MatColor = baseStyleRgba;
        command.TextScale = textScale;
        writeBundle.Commands.Add(command);
    }

    public void MeasureText(string text, string fontName, int fontSize, float wrapWidth, out float width, out float height, bool richText = false, int fontStyle = 0)
    {
        inner.MeasureText(text, fontName, fontSize, wrapWidth, out width, out height, richText, fontStyle);
    }

    public void SetClip(float x, float y, float width, float height)
    {
        RenderCommand command = writeBundle.RentCommand();
        command.Kind = 3;
        command.X = x;
        command.Y = y;
        command.Width = width;
        command.Height = height;
        writeBundle.Commands.Add(command);
    }

    public void ResetClip()
    {
        RenderCommand command = writeBundle.RentCommand();
        command.Kind = 4;
        writeBundle.Commands.Add(command);
    }

    public void FlushMeshes()
    {
        writeBundle.Meshes = EngineMeshQueue.Drain();
    }

    public void Present()
    {
        if (renderFailure is not null)
        {
            throw new InvalidOperationException("render thread failed", renderFailure);
        }

        long waitStart = PerformanceDiagnostics.BeginTimedOperation();
        bundleConsumed.WaitOne();
        PerformanceDiagnostics.RecordPhase(FramePhase.PresentWait, waitStart);
        if (renderFailure is not null)
        {
            throw new InvalidOperationException("render thread failed", renderFailure);
        }

        ApplyPendingDisplayChange();
        (writeBundle, readBundle) = (readBundle, writeBundle);
        bundleReady.Set();
        inner.PumpEventsOnMainThread();
    }

    private void ApplyPendingDisplayChange()
    {
        int width;
        int height;
        int refreshRate;
        DisplayWindowMode mode;
        lock (displayChangeGate)
        {
            if (!hasPendingDisplayChange)
            {
                return;
            }

            width = pendingDisplayWidth;
            height = pendingDisplayHeight;
            mode = pendingDisplayMode;
            refreshRate = pendingDisplayRefreshRate;
            hasPendingDisplayChange = false;
        }

        inner.SetResolution(width, height, mode, refreshRate);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        shutdownRequested = true;
        bundleReady.Set();
        renderThread?.Join();
        bundleReady.Dispose();
        bundleConsumed.Dispose();
    }
}
