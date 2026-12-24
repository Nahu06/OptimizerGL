using System.Runtime.InteropServices;

namespace RimWorld.Engine;

public static class OggDecoder
{
    private const int VorbisFileStructBytes = 2048;
    private const int SfmRead = 0x10;
    private const int SeekSet = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct VorbisInfo
    {
        public int Version;
        public int Channels;
        public nint Rate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SfInfo
    {
        public long Frames;
        public int SampleRate;
        public int Channels;
        public int Format;
        public int Sections;
        public int Seekable;
    }

    [DllImport("libvorbisfile.so.3", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int ov_fopen([MarshalAs(UnmanagedType.LPUTF8Str)] string path, IntPtr vf);

    [DllImport("libvorbisfile.so.3", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern IntPtr ov_info(IntPtr vf, int link);

    [DllImport("libvorbisfile.so.3", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern long ov_pcm_total(IntPtr vf, int i);

    [DllImport("libvorbisfile.so.3", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int ov_pcm_seek(IntPtr vf, long pos);

    [DllImport("libvorbisfile.so.3", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern nint ov_read(IntPtr vf, IntPtr buffer, int length, int bigendianp, int word, int sgned, out int bitstream);

    [DllImport("libvorbisfile.so.3", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int ov_clear(IntPtr vf);

    [DllImport("libsndfile.so.1", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern IntPtr sf_open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int mode, ref SfInfo sfinfo);

    [DllImport("libsndfile.so.1", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern long sf_readf_short(IntPtr sndfile, IntPtr ptr, long frames);

    [DllImport("libsndfile.so.1", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern long sf_seek(IntPtr sndfile, long frames, int whence);

    [DllImport("libsndfile.so.1", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int sf_close(IntPtr sndfile);

    public static bool Probe(string path, out int channels, out int sampleRate, out long totalFrames)
    {
        channels = 1;
        sampleRate = 44100;
        totalFrames = 44100;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return false;
        }

        if (TryProbeVorbis(path, out channels, out sampleRate, out totalFrames))
        {
            return true;
        }

        SfInfo info = default;
        IntPtr handle = IntPtr.Zero;
        try
        {
            handle = sf_open(path, SfmRead, ref info);
            if (handle == IntPtr.Zero)
            {
                return false;
            }

            channels = Math.Max(1, info.Channels);
            sampleRate = Math.Max(1, info.SampleRate);
            totalFrames = Math.Max(1, info.Frames);
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (handle != IntPtr.Zero)
            {
                sf_close(handle);
            }
        }
    }

    public static bool DecodeAllPcm16(string path, out int channels, out int sampleRate, out short[] pcm16)
    {
        channels = 1;
        sampleRate = 44100;
        pcm16 = Array.Empty<short>();
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return false;
        }

        using var reader = new StreamReader();
        if (!reader.Open(path))
        {
            return false;
        }

        channels = reader.Channels;
        sampleRate = reader.SampleRate;
        long estFrames = Math.Max(0, reader.TotalFrames);
        var chunks = new List<short[]>();
        int totalSamples = 0;
        int chunkFrames = estFrames > 0 && estFrames < 524288 ? (int)estFrames + 1024 : 8192;
        while (true)
        {
            short[] chunk = new short[chunkFrames * channels];
            int readFrames = reader.ReadFrames(chunk, chunkFrames);
            if (readFrames <= 0)
            {
                break;
            }

            int samples = readFrames * channels;
            if (samples < chunk.Length)
            {
                Array.Resize(ref chunk, samples);
            }

            chunks.Add(chunk);
            totalSamples += samples;
            chunkFrames = 8192;
        }

        if (totalSamples == 0)
        {
            pcm16 = new short[channels];
            return true;
        }

        if (chunks.Count == 1)
        {
            pcm16 = chunks[0];
            return true;
        }

        pcm16 = new short[totalSamples];
        int offset = 0;
        for (int i = 0; i < chunks.Count; i++)
        {
            short[] c = chunks[i];
            Array.Copy(c, 0, pcm16, offset, c.Length);
            offset += c.Length;
        }

        return true;
    }

    public static short[] DownmixToMono(short[] interleaved, int channels)
    {
        if (channels <= 1 || interleaved is null || interleaved.Length == 0)
        {
            return interleaved ?? Array.Empty<short>();
        }

        int frames = interleaved.Length / channels;
        short[] mono = new short[frames];
        for (int i = 0; i < frames; i++)
        {
            int sum = 0;
            int baseIdx = i * channels;
            for (int ch = 0; ch < channels; ch++)
            {
                sum += interleaved[baseIdx + ch];
            }

            int avg = sum / channels;
            if (avg > short.MaxValue)
            {
                avg = short.MaxValue;
            }
            else if (avg < short.MinValue)
            {
                avg = short.MinValue;
            }

            mono[i] = (short)avg;
        }

        return mono;
    }

    private static bool TryProbeVorbis(string path, out int channels, out int sampleRate, out long totalFrames)
    {
        channels = 1;
        sampleRate = 44100;
        totalFrames = 44100;
        IntPtr vf = AllocZeroed(VorbisFileStructBytes);
        bool opened = false;
        try
        {
            if (ov_fopen(path, vf) != 0)
            {
                return false;
            }

            opened = true;
            IntPtr infoPtr = ov_info(vf, -1);
            if (infoPtr == IntPtr.Zero)
            {
                return false;
            }

            var info = Marshal.PtrToStructure<VorbisInfo>(infoPtr);
            long total = ov_pcm_total(vf, -1);
            channels = Math.Max(1, info.Channels);
            sampleRate = Math.Max(1, (int)info.Rate);
            totalFrames = total > 0 ? total : sampleRate;
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (opened)
            {
                ov_clear(vf);
            }

            Marshal.FreeHGlobal(vf);
        }
    }

    private static IntPtr AllocZeroed(int bytes)
    {
        IntPtr ptr = Marshal.AllocHGlobal(bytes);
        byte[] zeros = new byte[bytes];
        Marshal.Copy(zeros, 0, ptr, bytes);
        return ptr;
    }

    public sealed class StreamReader : IDisposable
    {
        private IntPtr vf;
        private IntPtr sndFile;
        private bool isVorbis;
        private IntPtr scratchPtr;
        private int scratchBytes;
        private byte[] managedBytes;
        private bool disposed;

        public int Channels { get; private set; } = 1;
        public int SampleRate { get; private set; } = 44100;
        public long TotalFrames { get; private set; }

        public bool Open(string path)
        {
            Close();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return false;
            }

            IntPtr candidateVf = AllocZeroed(VorbisFileStructBytes);
            try
            {
                if (ov_fopen(path, candidateVf) == 0)
                {
                    IntPtr infoPtr = ov_info(candidateVf, -1);
                    if (infoPtr != IntPtr.Zero)
                    {
                        var info = Marshal.PtrToStructure<VorbisInfo>(infoPtr);
                        long total = ov_pcm_total(candidateVf, -1);
                        Channels = Math.Max(1, info.Channels);
                        SampleRate = Math.Max(1, (int)info.Rate);
                        TotalFrames = Math.Max(0, total);
                        vf = candidateVf;
                        isVorbis = true;
                        return true;
                    }

                    ov_clear(candidateVf);
                }
            }
            catch
            {
            }

            Marshal.FreeHGlobal(candidateVf);

            SfInfo sfInfo = default;
            try
            {
                IntPtr handle = sf_open(path, SfmRead, ref sfInfo);
                if (handle != IntPtr.Zero)
                {
                    Channels = Math.Max(1, sfInfo.Channels);
                    SampleRate = Math.Max(1, sfInfo.SampleRate);
                    TotalFrames = Math.Max(0, sfInfo.Frames);
                    sndFile = handle;
                    isVorbis = false;
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        public void SeekFrame(long frame)
        {
            long target = Math.Max(0, frame);
            if (TotalFrames > 0 && target >= TotalFrames)
            {
                target = TotalFrames - 1;
            }

            if (isVorbis && vf != IntPtr.Zero)
            {
                ov_pcm_seek(vf, target);
            }
            else if (!isVorbis && sndFile != IntPtr.Zero)
            {
                sf_seek(sndFile, target, SeekSet);
            }
        }

        public int ReadFrames(short[] destination, int maxFrames)
        {
            if (destination is null || maxFrames <= 0)
            {
                return 0;
            }

            int frameBytes = Channels * 2;
            int neededBytes = Math.Min(destination.Length * 2, maxFrames * frameBytes);
            if (neededBytes <= 0)
            {
                return 0;
            }

            EnsureScratch(neededBytes);
            if (isVorbis && vf != IntPtr.Zero)
            {
                int totalRead = 0;
                while (totalRead < neededBytes)
                {
                    int remaining = neededBytes - totalRead;
                    int got = (int)ov_read(vf, IntPtr.Add(scratchPtr, totalRead), remaining, 0, 2, 1, out _);
                    if (got == 0)
                    {
                        break;
                    }

                    if (got < 0)
                    {
                        if (got == -3)
                        {
                            continue;
                        }

                        break;
                    }

                    totalRead += got;
                }

                int framesRead = totalRead / frameBytes;
                int bytesToCopy = framesRead * frameBytes;
                if (bytesToCopy > 0)
                {
                    Marshal.Copy(scratchPtr, managedBytes, 0, bytesToCopy);
                    Buffer.BlockCopy(managedBytes, 0, destination, 0, bytesToCopy);
                }

                return framesRead;
            }

            if (!isVorbis && sndFile != IntPtr.Zero)
            {
                long read = sf_readf_short(sndFile, scratchPtr, maxFrames);
                if (read <= 0)
                {
                    return 0;
                }

                int bytesToCopy = (int)read * frameBytes;
                Marshal.Copy(scratchPtr, managedBytes, 0, bytesToCopy);
                Buffer.BlockCopy(managedBytes, 0, destination, 0, bytesToCopy);
                return (int)read;
            }

            return 0;
        }

        private void EnsureScratch(int bytes)
        {
            if (scratchBytes >= bytes)
            {
                return;
            }

            if (scratchPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(scratchPtr);
            }

            scratchPtr = Marshal.AllocHGlobal(bytes);
            managedBytes = new byte[bytes];
            scratchBytes = bytes;
        }

        public void Close()
        {
            if (vf != IntPtr.Zero)
            {
                ov_clear(vf);
                Marshal.FreeHGlobal(vf);
                vf = IntPtr.Zero;
            }

            if (sndFile != IntPtr.Zero)
            {
                sf_close(sndFile);
                sndFile = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            Close();
            if (scratchPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(scratchPtr);
                scratchPtr = IntPtr.Zero;
                scratchBytes = 0;
            }
        }
    }
}
