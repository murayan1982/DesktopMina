using System;
using System.Globalization;
using System.IO;
using System.Security;

internal sealed class PlaybackVolumeSettings
{
    public const int DefaultPercent = 50;
    private readonly string path;

    public PlaybackVolumeSettings(string path)
    {
        this.path = path;
    }

    public int Load()
    {
        try
        {
            int percent;
            if (Int32.TryParse(File.ReadAllText(path), NumberStyles.Integer, CultureInfo.InvariantCulture, out percent) &&
                percent >= 0 && percent <= 100)
                return percent;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (SecurityException) { }
        return DefaultPercent;
    }

    public void Save(int percent)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                File.WriteAllText(temporary, percent.ToString(CultureInfo.InvariantCulture));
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
}
