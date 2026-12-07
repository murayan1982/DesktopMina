using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal sealed class HandsFreeCapture : IDisposable
{
    private const int BufferCount = 16;
    private const uint BufferDone = 1;

    private sealed class Buffer
    {
        public IntPtr Data;
        public IntPtr Header;
        public bool Prepared;
    }

    private readonly Buffer[] buffers = new Buffer[BufferCount];
    private readonly SpeechDetector detector = new SpeechDetector();
    private readonly Stopwatch lastFrame = new Stopwatch();
    private IntPtr device;
    private int next;

    public HandsFreeCapture()
    {
        try
        {
            WaveRecording.OpenDevice(out device);
            for (var i = 0; i < buffers.Length; i++)
            {
                var buffer = new Buffer();
                buffers[i] = buffer;
                buffer.Data = Marshal.AllocHGlobal(SpeechDetector.FrameBytes);
                buffer.Header = Marshal.AllocHGlobal((int)WaveRecording.HeaderSize);
                Marshal.StructureToPtr(new WaveRecording.WaveHeader
                {
                    Data = buffer.Data, BufferLength = SpeechDetector.FrameBytes
                }, buffer.Header, false);
                WaveRecording.Check(WaveRecording.waveInPrepareHeader(device, buffer.Header, WaveRecording.HeaderSize));
                buffer.Prepared = true;
                Queue(buffer);
            }
            WaveRecording.Check(WaveRecording.waveInStart(device));
            lastFrame.Start();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool IsSpeaking { get { return detector.IsSpeaking; } }

    // Called from the window dispatcher. No WinMM callbacks are needed.
    public byte[] Poll()
    {
        for (var i = 0; i < buffers.Length; i++)
        {
            var buffer = buffers[next];
            var header = (WaveRecording.WaveHeader)Marshal.PtrToStructure(buffer.Header, typeof(WaveRecording.WaveHeader));
            if ((header.Flags & BufferDone) == 0)
                break;
            if (header.BytesRecorded != SpeechDetector.FrameBytes)
                throw new InvalidOperationException("The microphone returned an incomplete frame.");
            lastFrame.Restart();
            var frame = new byte[SpeechDetector.FrameBytes];
            Marshal.Copy(buffer.Data, frame, 0, frame.Length);
            var complete = detector.AddFrame(frame);
            if (complete != null)
                return complete;
            Queue(buffer);
            next = (next + 1) % buffers.Length;
        }
        if (lastFrame.ElapsedMilliseconds >= 2000)
            throw new InvalidOperationException("The microphone stopped delivering frames.");
        return null;
    }

    private void Queue(Buffer buffer)
    {
        WaveRecording.Check(WaveRecording.waveInAddBuffer(device, buffer.Header, WaveRecording.HeaderSize));
    }

    public void Dispose()
    {
        if (device == IntPtr.Zero)
            return;
        WaveRecording.waveInReset(device);
        foreach (var buffer in buffers)
        {
            if (buffer == null)
                continue;
            // Keep any buffer the driver still owns allocated after a device failure.
            if (buffer.Prepared && WaveRecording.waveInUnprepareHeader(device, buffer.Header, WaveRecording.HeaderSize) != 0)
                continue;
            Marshal.FreeHGlobal(buffer.Header);
            Marshal.FreeHGlobal(buffer.Data);
        }
        WaveRecording.waveInClose(device);
        device = IntPtr.Zero;
    }
}
