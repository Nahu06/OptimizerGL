using System;
using System.Collections.Generic;
using System.Threading;

namespace RimWorld.Engine;

public sealed class RecordingGraphics : IGraphics, IDisposable
{
    private sealed class RenderCommand
    {
        public int Kind;
        public int Texture;
        public int MaskTexture;
        public int UiMode;
        public float X0;
        public float Y0;
        public float X1;
        public float Y1;
        public float X2;
        public float Y2;
        public float X3;
        public float Y3;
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
        public TaskCompletionSource<byte[]> Readback;
        public TaskCompletionSource<bool> BlitCompletion;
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
                    inner.DrawUiQuad(Texture, MaskTexture, UiMode, X0, Y0, X1, Y1, X2, Y2, X3, Y3, U0, V0, U1, V1, Color, MatColor, ColorTwo);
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
                    if (BlitCompletion is null)
                    {
                        inner.BlitToRenderTarget(MaskTexture, Texture, X, Y, Width, Height, U0, V0, U1, V1, Color);
                    }
                    else
                    {
                        try
                        {
                            BlitCompletion.TrySetResult(inner.BlitToRenderTargetAndWait(MaskTexture, Texture, X, Y, Width, Height, U0, V0, U1, V1, Color));
                        }
                        catch (Exception exception)
                        {
                            BlitCompletion.TrySetException(exception);
                            throw;
                        }
                    }
                    break;
                case 8:
                    try
                    {
                        bool result = inner.BlitFramebuffer(Texture, MaskTexture);
                        BlitCompletion?.TrySetResult(result);
                    }
                    catch (Exception exception)
                    {
                        BlitCompletion?.TrySetException(exception);
                        throw;
                    }
                    break;
                case 9:
                    try
                    {
                        Readback?.TrySetResult(inner.ReadTexturePixels(Texture));
                    }
                    catch (Exception exception)
                    {
                        Readback?.TrySetException(exception);
                    }
                    break;
                case 10:
                    try
                    {
                        inner.CaptureScreenshot(Text);
                        BlitCompletion?.TrySetResult(true);
                    }
                    catch (Exception exception)
                    {
                        BlitCompletion?.TrySetException(exception);
                        throw;
                    }
                    break;
            }
        }
    }

    private sealed class RenderFrameBundle
    {
        public uint ClearColor;
        public bool HasClear;
        public bool SwapOnConsume;
        public List<MeshDrawItem> Meshes = new();
        public readonly List<RenderCommand> Commands = new();
        public readonly Stack<RenderCommand> CommandPool = new();

        public RenderCommand RentCommand()
        {
            RenderCommand command = CommandPool.Count == 0 ? new RenderCommand() : CommandPool.Pop();
            command.Readback = null;
            command.BlitCompletion = null;
            return command;
        }

        public void ClearForReuse()
        {
            HasClear = false;
            SwapOnConsume = false;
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
    private readonly object bundleGate = new();
    private readonly AutoResetEvent bundleReady = new(false);
    private readonly AutoResetEvent bundleConsumed = new(true);
    private readonly object displayChangeGate = new();
    private bool hasPendingDisplayChange;
    private int pendingDisplayWidth;
    private int pendingDisplayHeight;
    private int pendingDisplayRefreshRate;
    private DisplayWindowMode pendingDisplayMode;
    private volatile bool shutdownRequested;
    private bool bundleInFlight;
    private bool consumedLatchDrained;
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
                foreach (RenderCommand command in bundle.Commands)
                {
                    command.Replay(inner);
                }

                inner.EndGpuFrameTiming();
                if (bundle.SwapOnConsume)
                {
                    inner.SwapBuffersOnRenderThread();
                }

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
        lock (bundleGate)
        {
            writeBundle.ClearColor = rgba;
            writeBundle.HasClear = true;
        }
    }

    public void DrawUiQuad(int texture, int maskTexture, int uiMode, float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, float u0, float v0, float u1, float v1, uint vColor, uint matColor, uint colorTwo)
    {
        lock (bundleGate)
        {
            RenderCommand command = writeBundle.RentCommand();
            command.Kind = 0;
            command.Texture = texture;
            command.MaskTexture = maskTexture;
            command.UiMode = uiMode;
            command.X0 = x0;
            command.Y0 = y0;
            command.X1 = x1;
            command.Y1 = y1;
            command.X2 = x2;
            command.Y2 = y2;
            command.X3 = x3;
            command.Y3 = y3;
            command.U0 = u0;
            command.V0 = v0;
            command.U1 = u1;
            command.V1 = v1;
            command.Color = vColor;
            command.MatColor = matColor;
            command.ColorTwo = colorTwo;
            writeBundle.Commands.Add(command);
        }
    }

    public void BlitToRenderTarget(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        lock (bundleGate)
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
    }

    public bool BlitToRenderTargetAndWait(int targetTextureId, int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (bundleGate)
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
            command.BlitCompletion = completion;
            writeBundle.Commands.Add(command);
        }

        FlushPending();
        return completion.Task.GetAwaiter().GetResult();
    }

    public bool BlitFramebuffer(int sourceId, int targetId)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (bundleGate)
        {
            RenderCommand command = writeBundle.RentCommand();
            command.Kind = 8;
            command.Texture = sourceId;
            command.MaskTexture = targetId;
            command.BlitCompletion = completion;
            writeBundle.Commands.Add(command);
        }

        FlushPending();
        return completion.Task.GetAwaiter().GetResult();
    }

    public Task<byte[]> ReadTexturePixelsAsync(int textureId)
    {
        return Task.Run(async () =>
        {
            var completion = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (bundleGate)
            {
                RenderCommand command = writeBundle.RentCommand();
                command.Kind = 9;
                command.Texture = textureId;
                command.Readback = completion;
                writeBundle.Commands.Add(command);
            }

            FlushPending();
            return await completion.Task.ConfigureAwait(false);
        });
    }

    public void DrawTexture(int texture, float x, float y, float width, float height, float u0, float v0, float u1, float v1, uint rgba)
    {
        lock (bundleGate)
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
    }

    public void DrawText(string text, float x, float y, float width, float height, string fontName, int fontSize, uint rgba, int alignment, bool wordWrap, bool richText = false, int fontStyle = 0, uint baseStyleRgba = 0xFFFFFFFF, float textScale = 1f)
    {
        lock (bundleGate)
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
    }

    public void MeasureText(string text, string fontName, int fontSize, float wrapWidth, out float width, out float height, bool richText = false, int fontStyle = 0)
    {
        inner.MeasureText(text, fontName, fontSize, wrapWidth, out width, out height, richText, fontStyle);
    }

    public void SetClip(float x, float y, float width, float height)
    {
        lock (bundleGate)
        {
            RenderCommand command = writeBundle.RentCommand();
            command.Kind = 3;
            command.X = x;
            command.Y = y;
            command.Width = width;
            command.Height = height;
            writeBundle.Commands.Add(command);
        }
    }

    public void ResetClip()
    {
        lock (bundleGate)
        {
            RenderCommand command = writeBundle.RentCommand();
            command.Kind = 4;
            writeBundle.Commands.Add(command);
        }
    }

    public void FlushMeshes()
    {
        lock (bundleGate)
        {
            writeBundle.Meshes = EngineMeshQueue.Drain();
        }
    }

    public bool CaptureScreenshot(string path)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (bundleGate)
        {
            RenderCommand command = writeBundle.RentCommand();
            command.Kind = 10;
            command.Text = path;
            command.BlitCompletion = completion;
            writeBundle.Commands.Add(command);
        }

        FlushPending();
        return completion.Task.GetAwaiter().GetResult();
    }

    public void Present()
    {
        if (renderFailure is not null)
        {
            throw new InvalidOperationException("render thread failed", renderFailure);
        }

        long waitStart = PerformanceDiagnostics.BeginTimedOperation();
        lock (bundleGate)
        {
            if (!consumedLatchDrained)
            {
                bundleConsumed.WaitOne();
                consumedLatchDrained = true;
            }

            if (bundleInFlight)
            {
                bundleConsumed.WaitOne();
                bundleInFlight = false;
            }

            PerformanceDiagnostics.RecordPhase(FramePhase.PresentWait, waitStart);
            if (renderFailure is not null)
            {
                throw new InvalidOperationException("render thread failed", renderFailure);
            }

            ApplyPendingDisplayChange();
            writeBundle.SwapOnConsume = true;
            (writeBundle, readBundle) = (readBundle, writeBundle);
            bundleReady.Set();
            bundleInFlight = true;
        }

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

    public void FlushPending()
    {
        lock (bundleGate)
        {
            if (renderFailure is not null)
            {
                throw new InvalidOperationException("render thread failed", renderFailure);
            }

            if (!consumedLatchDrained)
            {
                bundleConsumed.WaitOne();
                consumedLatchDrained = true;
            }

            if (bundleInFlight)
            {
                bundleConsumed.WaitOne();
                bundleInFlight = false;
            }

            if (renderFailure is not null)
            {
                throw new InvalidOperationException("render thread failed", renderFailure);
            }

            writeBundle.SwapOnConsume = false;
            (writeBundle, readBundle) = (readBundle, writeBundle);
            bundleReady.Set();
            bundleInFlight = true;
            bundleConsumed.WaitOne();
            bundleInFlight = false;
            if (renderFailure is not null)
            {
                throw new InvalidOperationException("render thread failed", renderFailure);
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
        shutdownRequested = true;
        bundleReady.Set();
        renderThread?.Join();
        bundleReady.Dispose();
        bundleConsumed.Dispose();
    }
}
