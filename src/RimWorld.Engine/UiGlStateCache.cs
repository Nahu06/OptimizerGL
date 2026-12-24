using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

internal sealed class UiGlStateCache
{
    private readonly bool directTextureBinding;
    private readonly bool[] hasUniform4 = new bool[3];
    private readonly float[] uniform4 = new float[12];
    private int activeTextureUnit = -1;
    private int texture0 = -1;
    private int texture1 = -1;
    private bool hasMode;
    private int mode;

    public UiGlStateCache(bool directTextureBinding)
    {
        this.directTextureBinding = directTextureBinding;
    }

    public void InvalidateBindings()
    {
        activeTextureUnit = -1;
        texture0 = -1;
        texture1 = -1;
    }

    public bool SetUniform4(int location, int slot, float x, float y, float z, float w, bool cacheEnabled, out bool attempted)
    {
        attempted = location >= 0;
        if (!attempted)
        {
            return false;
        }

        long cacheStart = PerformanceDiagnostics.UiDiagnosticsEnabled ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        int offset = slot * 4;
        bool changed = !cacheEnabled || !hasUniform4[slot]
            || uniform4[offset] != x || uniform4[offset + 1] != y
            || uniform4[offset + 2] != z || uniform4[offset + 3] != w;
        PerformanceDiagnostics.RecordUiUniformCache(cacheStart);
        if (changed)
        {
            long uploadStart = PerformanceDiagnostics.UiDiagnosticsEnabled ? PerformanceDiagnostics.BeginTimedOperation() : 0;
            GL.Uniform4(location, x, y, z, w);
            PerformanceDiagnostics.RecordUiUniformApiSubmit(uploadStart);
            if (cacheEnabled)
            {
                uniform4[offset] = x;
                uniform4[offset + 1] = y;
                uniform4[offset + 2] = z;
                uniform4[offset + 3] = w;
                hasUniform4[slot] = true;
            }
        }

        return changed;
    }

    public bool SetMode(int location, int value, bool cacheEnabled, out bool attempted)
    {
        attempted = location >= 0;
        if (!attempted)
        {
            return false;
        }

        long cacheStart = PerformanceDiagnostics.UiDiagnosticsEnabled ? PerformanceDiagnostics.BeginTimedOperation() : 0;
        bool changed = !cacheEnabled || !hasMode || mode != value;
        PerformanceDiagnostics.RecordUiUniformCache(cacheStart);
        if (changed)
        {
            long uploadStart = PerformanceDiagnostics.UiDiagnosticsEnabled ? PerformanceDiagnostics.BeginTimedOperation() : 0;
            GL.Uniform1(location, value);
            PerformanceDiagnostics.RecordUiUniformApiSubmit(uploadStart);
            if (cacheEnabled)
            {
                mode = value;
                hasMode = true;
            }
        }

        return changed;
    }

    public void BindTexture(int unit, int texture, bool cacheEnabled)
    {
        if (cacheEnabled && directTextureBinding)
        {
            int cachedTexture = unit == 0 ? texture0 : texture1;
            bool textureChanged = cachedTexture != texture;
            if (textureChanged)
            {
                GL.BindTextureUnit(unit, texture);
                if (unit == 0)
                {
                    texture0 = texture;
                }
                else
                {
                    texture1 = texture;
                }
            }

            PerformanceDiagnostics.RecordUiTextureBind(textureChanged);
            return;
        }

        if (!cacheEnabled || activeTextureUnit != unit)
        {
            GL.ActiveTexture((TextureUnit)((int)TextureUnit.Texture0 + unit));
            if (cacheEnabled)
            {
                activeTextureUnit = unit;
            }

            PerformanceDiagnostics.RecordUiActiveTextureSwitch();
        }

        int boundTexture = unit == 0 ? texture0 : texture1;
        bool changed = !cacheEnabled || boundTexture != texture;
        if (changed)
        {
            GL.BindTexture(TextureTarget.Texture2D, texture);
            if (cacheEnabled)
            {
                if (unit == 0)
                {
                    texture0 = texture;
                }
                else
                {
                    texture1 = texture;
                }
            }
        }

        PerformanceDiagnostics.RecordUiTextureBind(changed);
    }
}
