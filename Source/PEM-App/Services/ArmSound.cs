using System;
using System.IO;
using System.Media;
using System.Threading;

namespace CodKbmBridge.Services;

// Short tones for arming (rising) and disarming (falling), built in memory once.
// Play never blocks the caller: the input thread raises ArmedChanged.
public static class ArmSound
{
    private static readonly object Gate = new();
    private static SoundPlayer? _armed, _disarmed;

    public static readonly (double Hz, int Ms)[] ArmedNotes    = { (660, 60), (990, 90) };
    public static readonly (double Hz, int Ms)[] DisarmedNotes = { (990, 60), (520, 110) };

    public static void Play(bool armed)
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                lock (Gate)
                {
                    var player = armed ? (_armed ??= Make(ArmedNotes)) : (_disarmed ??= Make(DisarmedNotes));
                    player.Play();
                }
            }
            catch (Exception ex)
            {
                DebugLog.Write("app", "arm sound: " + ex.Message);
            }
        });
    }

    private static SoundPlayer Make((double Hz, int Ms)[] notes)
    {
        var p = new SoundPlayer(new MemoryStream(BuildWav(notes)));
        p.Load();
        return p;
    }

    public const int SampleRate = 44100;
    private const double Volume = 0.22;
    private const int FadeMs = 6;

    // 16-bit mono PCM WAV: the notes one after another, each faded in and out so it does not click.
    public static byte[] BuildWav((double Hz, int Ms)[] notes)
    {
        int total = 0;
        foreach (var (_, ms) in notes) total += SampleRate * ms / 1000;
        using var mem = new MemoryStream(44 + total * 2);
        using var w = new BinaryWriter(mem);
        w.Write("RIFF"u8); w.Write(36 + total * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(SampleRate); w.Write(SampleRate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(total * 2);
        int fade = SampleRate * FadeMs / 1000;
        foreach (var (hz, ms) in notes)
        {
            int n = SampleRate * ms / 1000;
            for (int i = 0; i < n; i++)
            {
                double env = Math.Min(1, Math.Min(i, n - 1 - i) / (double)fade);
                double v = Math.Sin(2 * Math.PI * hz * i / SampleRate) * Volume * env;
                w.Write((short)Math.Round(v * short.MaxValue));
            }
        }
        w.Flush();
        return mem.ToArray();
    }
}
