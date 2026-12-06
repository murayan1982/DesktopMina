using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Threading;

internal sealed class ReplyTextAnimation
{
    private readonly TextBox view;
    private readonly DispatcherTimer timer;
    private string text;
    private int[] boundaries;
    private int next;
    private int revealed;

    public ReplyTextAnimation(TextBox view)
    {
        this.view = view;
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
        timer.Tick += delegate { RevealNext(); };
    }

    public void Start(string reply)
    {
        Stop();
        view.Clear();
        view.ScrollToHome();
        if (String.IsNullOrEmpty(reply))
            return;

        boundaries = CharacterBoundaries(reply);
        if (boundaries == null)
        {
            view.Text = reply;
            return;
        }

        text = reply;
        timer.Start();
        RevealNext();
    }

    public bool RevealAll()
    {
        if (text == null)
            return false;

        view.AppendText(text.Substring(revealed));
        Stop();
        return true;
    }

    public void Stop()
    {
        timer.Stop();
        text = null;
        boundaries = null;
        next = 0;
        revealed = 0;
    }

    private void RevealNext()
    {
        if (text == null)
            return;

        var atEnd = view.VerticalOffset + view.ViewportHeight >= view.ExtentHeight - 1;
        var end = boundaries[next++];
        view.AppendText(text.Substring(revealed, end - revealed));
        revealed = end;
        if (atEnd)
            view.ScrollToEnd();
        if (next == boundaries.Length)
            Stop();
    }

    private static int[] CharacterBoundaries(string value)
    {
        // Windows ICU handles extended grapheme clusters, including joined emoji.
        // If ICU is unavailable, display the complete reply without splitting it.
        var pinned = GCHandle.Alloc(value, GCHandleType.Pinned);
        var iterator = IntPtr.Zero;
        try
        {
            const int character = 0;
            const int done = -1;
            var error = 0;
            iterator = ubrk_open(character, IntPtr.Zero, pinned.AddrOfPinnedObject(), value.Length, ref error);
            if (iterator == IntPtr.Zero || error > 0)
                return null;

            var ends = new List<int>();
            for (var end = ubrk_next(iterator); end != done; end = ubrk_next(iterator))
                ends.Add(end);
            return ends.Count > 0 && ends[ends.Count - 1] == value.Length ? ends.ToArray() : null;
        }
        catch (DllNotFoundException) { return null; }
        catch (EntryPointNotFoundException) { return null; }
        finally
        {
            if (iterator != IntPtr.Zero)
                ubrk_close(iterator);
            pinned.Free();
        }
    }

    [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr ubrk_open(int type, IntPtr locale, IntPtr text, int length, ref int error);

    [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int ubrk_next(IntPtr iterator);

    [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern void ubrk_close(IntPtr iterator);
}
