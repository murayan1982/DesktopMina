using System;
using System.Collections.Generic;
using System.IO;

internal sealed class SpeechDetector
{
    // Prototype defaults. Tune the RMS threshold and silence duration with a real microphone.
    internal const double SpeechRmsThreshold = 0.025;
    internal const int EndSilenceMilliseconds = 1200;
    internal const int FrameMilliseconds = 20;
    internal const int LeadInMilliseconds = 200;
    internal const int StartSpeechMilliseconds = 100;
    internal const int FrameBytes = WaveRecording.SampleRate * WaveRecording.BytesPerSample * FrameMilliseconds / 1000;
    private const int MaxBytes = WaveRecording.SampleRate * WaveRecording.BytesPerSample * WaveRecording.LimitSeconds;

    private readonly Queue<byte[]> leadIn = new Queue<byte[]>();
    private MemoryStream phrase;
    private int loudFrames;
    private int quietFrames;

    public bool IsSpeaking { get { return phrase != null; } }

    public byte[] AddFrame(byte[] frame)
    {
        var loud = IsLoud(frame);
        if (!IsSpeaking)
        {
            if (leadIn.Count == LeadInMilliseconds / FrameMilliseconds)
                leadIn.Dequeue();
            leadIn.Enqueue(frame);
            loudFrames = loud ? loudFrames + 1 : 0;
            if (loudFrames < StartSpeechMilliseconds / FrameMilliseconds)
                return null;
            phrase = new MemoryStream();
            while (leadIn.Count != 0)
                Append(leadIn.Dequeue());
            return null;
        }

        Append(frame);
        quietFrames = loud ? 0 : quietFrames + 1;
        if (phrase.Length < MaxBytes && quietFrames < EndSilenceMilliseconds / FrameMilliseconds)
            return null;

        if (quietFrames >= EndSilenceMilliseconds / FrameMilliseconds)
            phrase.SetLength(phrase.Length - (EndSilenceMilliseconds - LeadInMilliseconds) / FrameMilliseconds * FrameBytes);
        var wave = WaveRecording.EncodeWave(phrase.GetBuffer(), (int)phrase.Length);
        phrase.Dispose();
        phrase = null;
        loudFrames = 0;
        quietFrames = 0;
        return wave;
    }

    private void Append(byte[] frame)
    {
        phrase.Write(frame, 0, frame.Length);
    }

    private static bool IsLoud(byte[] frame)
    {
        long squares = 0;
        for (int i = 0; i < frame.Length; i += WaveRecording.BytesPerSample)
        {
            var sample = (short)(frame[i] | (frame[i + 1] << 8));
            squares += (long)sample * sample;
        }
        var threshold = SpeechRmsThreshold * 32768;
        return squares >= threshold * threshold * (frame.Length / WaveRecording.BytesPerSample);
    }
}
