using System;
using System.IO;
using System.Runtime.InteropServices;

internal sealed class StartupShortcut
{
    private const string ShortcutName = "DesktopMina.lnk";
    private const string OwnerDescription = "DesktopMina Windows sign-in startup";

    private readonly string directory;
    private readonly string executable;

    public StartupShortcut(string directory, string executable)
    {
        this.directory = directory;
        this.executable = executable;
    }

    public bool IsRegistered()
    {
        return ReadRegistration() == true;
    }

    public void SetEnabled(bool enabled)
    {
        var registration = ReadRegistration();
        if (enabled)
        {
            if (registration == false)
                throw new IOException("スタートアップに同名のショートカットがあります。");
            if (!registration.HasValue)
            {
                Directory.CreateDirectory(directory);
                var temporary = Path.Combine(Path.GetTempPath(), "DesktopMina-" + Guid.NewGuid().ToString("N") + ".lnk");
                try
                {
                    AccessShortcut(temporary, true);
                    File.Move(temporary, ShortcutPath());
                }
                finally { File.Delete(temporary); }
            }
        }
        else if (registration == true)
            File.Delete(ShortcutPath());
    }

    private bool? ReadRegistration()
    {
        var path = ShortcutPath();
        try { File.GetAttributes(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        return AccessShortcut(path, false);
    }

    private string ShortcutPath()
    {
        if (String.IsNullOrWhiteSpace(directory))
            throw new IOException("ユーザーのスタートアップフォルダーが見つかりません。");
        return Path.Combine(directory, ShortcutName);
    }

    private bool AccessShortcut(string path, bool create)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        try
        {
            dynamic shortcut = shell.CreateShortcut(path);
            try
            {
                if (create)
                {
                    shortcut.TargetPath = executable;
                    shortcut.WorkingDirectory = Path.GetDirectoryName(executable);
                    shortcut.Description = OwnerDescription;
                    shortcut.Save();
                }
                return String.Equals((string)shortcut.Description, OwnerDescription, StringComparison.Ordinal);
            }
            finally { Marshal.FinalReleaseComObject(shortcut); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
}
