using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows;
using Screen = System.Windows.Forms.Screen;

internal sealed class MascotPosition
{
    private readonly string path;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string adapter, int index, ref DisplayDevice device, int flags);

    public MascotPosition(string path)
    {
        this.path = path;
    }

    public static string GetMonitorId(Screen screen)
    {
        const int getDeviceInterfaceName = 1;
        const int active = 1;
        var monitor = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
        for (var index = 0; EnumDisplayDevices(screen.DeviceName, index, ref monitor, getDeviceInterfaceName); index++)
        {
            if ((monitor.StateFlags & active) != 0 && !String.IsNullOrWhiteSpace(monitor.Id))
                return monitor.Id;
        }
        return screen.DeviceName;
    }

    public bool TryLoad(out string monitorId, out Point offset)
    {
        monitorId = null;
        offset = new Point();
        try
        {
            using (var file = new StreamReader(path))
            {
                var screen = file.ReadLine();
                double x, y;
                if (String.IsNullOrWhiteSpace(screen) ||
                    !TryReadCoordinate(file.ReadLine(), out x) ||
                    !TryReadCoordinate(file.ReadLine(), out y))
                    return false;

                monitorId = screen;
                offset = new Point(x, y);
                return true;
            }
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (SecurityException) { return false; }
    }

    public void Save(string monitorId, Point offset)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                File.WriteAllLines(temporary, new[]
                {
                    monitorId,
                    offset.X.ToString("R", CultureInfo.InvariantCulture),
                    offset.Y.ToString("R", CultureInfo.InvariantCulture),
                });
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally { File.Delete(temporary); }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (SecurityException) { }
    }

    private static bool TryReadCoordinate(string text, out double value)
    {
        return Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
               !Double.IsNaN(value) && !Double.IsInfinity(value);
    }
}
