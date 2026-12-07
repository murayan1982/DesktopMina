using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal sealed class WaveRecording : IDisposable
{
    internal const int LimitSeconds = 30;
    internal const int SampleRate = 16000;
    internal const int BytesPerSample = 2;
    private const int BufferSize = SampleRate * BytesPerSample * LimitSeconds;
    private IntPtr device;
    private IntPtr buffer;
    private IntPtr header;
    private bool prepared;

    public WaveRecording()
    {
        try
        {
            OpenDevice(out device);
            buffer = Marshal.AllocHGlobal(BufferSize);
            header = Marshal.AllocHGlobal((int)HeaderSize);
            Marshal.StructureToPtr(new WaveHeader { Data = buffer, BufferLength = BufferSize }, header, false);
            Check(waveInPrepareHeader(device, header, HeaderSize));
            prepared = true;
            Check(waveInAddBuffer(device, header, HeaderSize));
            Check(waveInStart(device));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public byte[] Stop()
    {
        Check(waveInReset(device));
        var captured = (WaveHeader)Marshal.PtrToStructure(header, typeof(WaveHeader));
        var length = (int)Math.Min(captured.BytesRecorded, BufferSize);
        length -= length % BytesPerSample;
        if (length == 0)
            return null;

        var samples = new byte[length];
        Marshal.Copy(buffer, samples, 0, length);
        return EncodeWave(samples, length);
    }

    internal static byte[] EncodeWave(byte[] samples, int length)
    {
        using (var wave = new MemoryStream(44 + length))
        using (var writer = new BinaryWriter(wave))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + length);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write(SampleRate);
            writer.Write(SampleRate * BytesPerSample);
            writer.Write((ushort)BytesPerSample);
            writer.Write((ushort)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(length);
            writer.Write(samples, 0, length);
            return wave.ToArray();
        }
    }

    public void Dispose()
    {
        if (device != IntPtr.Zero)
        {
            waveInReset(device);
            // The driver may still own the header if unplugging the device prevented a reset.
            if (prepared && waveInUnprepareHeader(device, header, HeaderSize) != 0)
                return;
            prepared = false;
            waveInClose(device);
            device = IntPtr.Zero;
        }
        if (header != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(header);
            header = IntPtr.Zero;
        }
        if (buffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(buffer);
            buffer = IntPtr.Zero;
        }
    }

    internal static void OpenDevice(out IntPtr device)
    {
        var format = new WaveFormat
        {
            FormatTag = 1, Channels = 1, SamplesPerSecond = SampleRate,
            BytesPerSecond = SampleRate * BytesPerSample, BlockAlign = BytesPerSample, BitsPerSample = 16
        };
        Check(waveInOpen(out device, new UIntPtr(uint.MaxValue), ref format, IntPtr.Zero, IntPtr.Zero, 0));
    }

    internal static void Check(uint result)
    {
        if (result != 0)
            throw new InvalidOperationException("The Windows microphone could not be used.");
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        public ushort FormatTag, Channels;
        public uint SamplesPerSecond, BytesPerSecond;
        public ushort BlockAlign, BitsPerSample, ExtraSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WaveHeader
    {
        public IntPtr Data;
        public uint BufferLength, BytesRecorded;
        public UIntPtr User;
        public uint Flags, Loops;
        public IntPtr Next;
        public UIntPtr Reserved;
    }

    internal static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(WaveHeader));

    [DllImport("winmm.dll")] private static extern uint waveInOpen(out IntPtr device, UIntPtr deviceId, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] internal static extern uint waveInPrepareHeader(IntPtr device, IntPtr header, uint size);
    [DllImport("winmm.dll")] internal static extern uint waveInAddBuffer(IntPtr device, IntPtr header, uint size);
    [DllImport("winmm.dll")] internal static extern uint waveInStart(IntPtr device);
    [DllImport("winmm.dll")] internal static extern uint waveInReset(IntPtr device);
    [DllImport("winmm.dll")] internal static extern uint waveInUnprepareHeader(IntPtr device, IntPtr header, uint size);
    [DllImport("winmm.dll")] internal static extern uint waveInClose(IntPtr device);
}
