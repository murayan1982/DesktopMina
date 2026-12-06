using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Threading;

[DataContract]
internal sealed class ChatHistoryEntry
{
    [DataMember] public Guid TurnId { get; set; }
    [DataMember] public bool IsReply { get; set; }
    [DataMember] public string Text { get; set; }
}

internal sealed class ChatHistory
{
    private readonly string directory;
    private readonly string filename;
    private readonly string temporary;
    private readonly string mutexName;
    private readonly List<ChatHistoryEntry> sessionEntries;

    public ChatHistory()
    {
        sessionEntries = new List<ChatHistoryEntry>();
    }

    public ChatHistory(string directory)
    {
        this.directory = directory;
        filename = Path.Combine(directory, "history.json");
        temporary = filename + ".tmp";
        using (var identity = WindowsIdentity.GetCurrent())
            mutexName = @"Global\DesktopMina.History." + identity.User.Value;
    }

    public bool TryRead(out List<ChatHistoryEntry> entries)
    {
        List<ChatHistoryEntry> loaded = null;
        var success = TryUse(delegate
        {
            loaded = sessionEntries == null ? Read() : new List<ChatHistoryEntry>(sessionEntries);
        });
        entries = loaded;
        return success;
    }

    public bool TryAppend(Guid turnId, bool isReply, string text)
    {
        return TryUse(delegate
        {
            var entries = Read();
            // A reply arriving after the user cleared this turn must not repopulate it.
            if (isReply && !entries.Exists(entry => entry.TurnId == turnId && !entry.IsReply))
                return;

            entries.Add(new ChatHistoryEntry { TurnId = turnId, IsReply = isReply, Text = text });
            if (sessionEntries != null)
                return;

            Directory.CreateDirectory(directory);
            try
            {
                using (var stream = File.Create(temporary))
                {
                    Serializer().WriteObject(stream, entries);
                    stream.Flush(true);
                }
                if (File.Exists(filename))
                    File.Replace(temporary, filename, null);
                else
                    File.Move(temporary, filename);
            }
            finally { File.Delete(temporary); }
        });
    }

    public bool TryClear()
    {
        return TryUse(delegate
        {
            if (sessionEntries != null)
                sessionEntries.Clear();
            else if (Directory.Exists(directory))
            {
                File.Delete(temporary);
                File.Delete(filename);
            }
        });
    }

    private List<ChatHistoryEntry> Read()
    {
        if (sessionEntries != null)
            return sessionEntries;

        if (!File.Exists(filename))
            return new List<ChatHistoryEntry>();

        using (var stream = File.OpenRead(filename))
        {
            var entries = (List<ChatHistoryEntry>)Serializer().ReadObject(stream);
            if (entries == null || entries.Exists(entry => entry == null || String.IsNullOrEmpty(entry.Text)))
                throw new SerializationException("Invalid DesktopMina history.");
            return entries;
        }
    }

    private static DataContractJsonSerializer Serializer()
    {
        return new DataContractJsonSerializer(typeof(List<ChatHistoryEntry>));
    }

    private bool TryUse(Action action)
    {
        if (sessionEntries != null)
        {
            action();
            return true;
        }

        try
        {
            using (var mutex = new Mutex(false, mutexName))
            {
                try
                {
                    if (!mutex.WaitOne(1000))
                        return false;
                }
                catch (AbandonedMutexException) { }

                try { action(); }
                finally { mutex.ReleaseMutex(); }
            }
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (SerializationException) { return false; }
    }
}
