using System;
using System.IO;
using System.Text;

namespace ClientPlugin.Probe;

internal static class LogFiles
{
    /// <summary>
    /// A new name.log in the folder; the one before is kept as name.previous.log. Null without a folder, and after a
    /// warning when the file cannot be written.
    /// </summary>
    public static StreamWriter StartNew(string dataDir, string name, string what)
    {
        if (string.IsNullOrEmpty(dataDir)) return null;
        try
        {
            Directory.CreateDirectory(dataDir);
            string path = Path.Combine(dataDir, name + ".log");
            if (File.Exists(path)) File.Copy(path, Path.Combine(dataDir, name + ".previous.log"), overwrite: true);
            return new StreamWriter(path, append: false, Encoding.UTF8) { AutoFlush = true };
        }
        catch (Exception e)
        {
            ProbeLog.Warn($"Cannot write the {what}: {e.Message}");
            return null;
        }
    }
}
