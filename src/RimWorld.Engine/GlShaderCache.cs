using System.Security.Cryptography;
using System.Text;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public static class GlShaderCache
{
    private static readonly byte[] Magic = { (byte)'R', (byte)'W', (byte)'G', (byte)'L', (byte)'C', (byte)'0', (byte)'1', 0 };
    private static readonly object Sync = new();
    private static readonly bool Disabled = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_SHADER_CACHE"), "off", StringComparison.OrdinalIgnoreCase);
    private static string cacheDirectory;
    private static string contextKey;
    private static int hits;
    private static int misses;
    private static int failures;
    private static double hitMs;
    private static double compileMs;

    public static int Build(string vertexSource, string fragmentSource)
    {
        if (Disabled)
        {
            long forcedStart = StartupProfiler.Begin();
            int forced = Compile(vertexSource, fragmentSource);
            StartupProfiler.End("shader-compile", forcedStart);
            return forced;
        }

        EnsureContext();
        string path = CachePath(vertexSource, fragmentSource);
        if (path is not null && File.Exists(path))
        {
            long loadStart = StartupProfiler.Begin();
            if (TryLoad(path, out int cached))
            {
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                double ms = (now - loadStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                lock (Sync)
                {
                    hits++;
                    hitMs += ms;
                }
                StartupProfiler.Mark($"shader-cache-hit {Path.GetFileName(path)}");
                return cached;
            }

            lock (Sync)
            {
                failures++;
            }
            Engine.Log.Warning($"[cache] shader corrupto o incompatible descartado: {Path.GetFileName(path)}");
            try
            {
                File.Delete(path);
            }
            catch
            {
            }
        }

        long compileStart = StartupProfiler.Begin();
        int program = Compile(vertexSource, fragmentSource);
        long compileEnd = System.Diagnostics.Stopwatch.GetTimestamp();
        double compileDuration = (compileEnd - compileStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        bool saved = path is not null && TrySave(path, program);
        lock (Sync)
        {
            misses++;
            compileMs += compileDuration;
        }
        StartupProfiler.Mark($"shader-compile {compiledLabel(vertexSource, fragmentSource)} saved={saved}");
        return program;
    }

    public static void LogSummary()
    {
        if (Disabled || !StartupProfiler.Enabled)
        {
            return;
        }

        Engine.Log.Message($"[startup] shader-cache hits={hits} misses={misses} failures={failures} hit-ms={hitMs:F1} compile-ms={compileMs:F1}");
    }

    private static string compiledLabel(string vertexSource, string fragmentSource)
    {
        return $"v{vertexSource.Length}/f{fragmentSource.Length}";
    }

    private static int Compile(string vertexSource, string fragmentSource)
    {
        int vertex = GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(vertex, vertexSource);
        GL.CompileShader(vertex);
        CheckShader(vertex);

        int fragment = GL.CreateShader(ShaderType.FragmentShader);
        GL.ShaderSource(fragment, fragmentSource);
        GL.CompileShader(fragment);
        CheckShader(fragment);

        int program = GL.CreateProgram();
        GL.AttachShader(program, vertex);
        GL.AttachShader(program, fragment);
        GL.LinkProgram(program);
        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int status);
        if (status == 0)
        {
            string log = GL.GetProgramInfoLog(program);
            GL.DeleteProgram(program);
            GL.DeleteShader(vertex);
            GL.DeleteShader(fragment);
            throw new InvalidOperationException(log);
        }

        GL.DetachShader(program, vertex);
        GL.DetachShader(program, fragment);
        GL.DeleteShader(vertex);
        GL.DeleteShader(fragment);
        return program;
    }

    private static void CheckShader(int shader)
    {
        GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
        if (status == 0)
        {
            throw new InvalidOperationException(GL.GetShaderInfoLog(shader));
        }
    }

    private static void EnsureContext()
    {
        if (cacheDirectory is not null)
        {
            return;
        }

        try
        {
            string configured = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_SHADER_CACHE_DIR");
            if (!string.IsNullOrWhiteSpace(configured))
            {
                cacheDirectory = Path.GetFullPath(configured);
            }
            else
            {
                string cacheRoot = Engine.CachePath;
                if (string.IsNullOrWhiteSpace(cacheRoot) || cacheRoot == ".")
                {
                    cacheRoot = Engine.PersistentDataPath;
                }
                if (string.IsNullOrWhiteSpace(cacheRoot) || cacheRoot == ".")
                {
                    cacheRoot = Path.Combine(Path.GetTempPath(), "rimworld-opengl");
                }

                cacheDirectory = Path.Combine(cacheRoot, "glcache");
            }

            Directory.CreateDirectory(cacheDirectory);
            string version = GL.GetString(StringName.Version) ?? "";
            string vendor = GL.GetString(StringName.Vendor) ?? "";
            string renderer = GL.GetString(StringName.Renderer) ?? "";
            contextKey = $"{version}|{vendor}|{renderer}";
        }
        catch
        {
            cacheDirectory = "";
            contextKey = "";
        }
    }

    private static string CachePath(string vertexSource, string fragmentSource)
    {
        if (string.IsNullOrEmpty(cacheDirectory) || string.IsNullOrEmpty(contextKey))
        {
            return null;
        }

        try
        {
            string keyMaterial = $"v2\n{contextKey}\n{vertexSource}\n---\n{fragmentSource}";
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(keyMaterial));
            string name = Convert.ToHexString(hash).ToLowerInvariant() + ".bin";
            return Path.Combine(cacheDirectory, name);
        }
        catch
        {
            return null;
        }
    }

    private static bool TryLoad(string path, out int program)
    {
        program = 0;
        try
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < Magic.Length + 8)
            {
                return false;
            }

            for (int i = 0; i < Magic.Length; i++)
            {
                if (data[i] != Magic[i])
                {
                    return false;
                }
            }

            BinaryFormat format = (BinaryFormat)BitConverter.ToInt32(data, Magic.Length);
            int length = BitConverter.ToInt32(data, Magic.Length + 4);
            if (length <= 0 || data.Length < Magic.Length + 8 + length)
            {
                return false;
            }

            byte[] binary = new byte[length];
            System.Buffer.BlockCopy(data, Magic.Length + 8, binary, 0, length);
            int candidate = GL.CreateProgram();
            GL.ProgramBinary(candidate, format, binary, length);
            GL.GetProgram(candidate, GetProgramParameterName.LinkStatus, out int status);
            if (status == 0)
            {
                GL.DeleteProgram(candidate);
                return false;
            }

            program = candidate;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TrySave(string path, int program)
    {
        try
        {
            GL.GetProgram(program, (GetProgramParameterName)0x8741, out int length);
            if (length <= 0)
            {
                return false;
            }

            byte[] binary = new byte[length];
            GL.GetProgramBinary(program, length, out int written, out BinaryFormat format, binary);
            if (written <= 0)
            {
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            string temp = path + "." + Environment.ProcessId + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Magic);
                writer.Write((int)format);
                writer.Write(written);
                writer.Write(binary, 0, written);
            }

            File.Move(temp, path, true);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
