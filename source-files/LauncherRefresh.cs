using System.Security.Cryptography;
using System.Runtime.Versioning;
using System.Text;

namespace OrbitMenu;

[SupportedOSPlatform("windows")]
internal static class LauncherRefresh
{
    // Only use resources compiled into the running plugin. Never run a downloaded setup script.
    static readonly string[] Files = { "InstallerSupport.ps1", "EpicPreflight.cs", "Launch.ps1" };
    static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    internal static void Apply(string game, string launcher, string desktop, string plugin)
    {
        game = Path.TrimEndingDirectorySeparator(Path.GetFullPath(game));
        if (!File.Exists(Path.Combine(game, "Among Us.exe"))) return;
        string key = Hash(Encoding.UTF8.GetBytes(game.ToUpperInvariant()))[..8];
        string marker = Path.Combine(launcher, "games", key + ".refresh");
        string receipt = plugin + ".release";
        if (!File.Exists(receipt)) return;
        var lines = File.ReadAllLines(receipt);
        if (lines.Length != 3 || lines[1].Length != 64) return;
        if (File.Exists(marker) && File.ReadAllText(marker) == lines[1]) return;
        if (Hash(File.ReadAllBytes(plugin)) != lines[1]) return;
        using var mutex = new Mutex(false, "Local\\OrbitLauncherRefresh");
        try { if (!mutex.WaitOne(TimeSpan.FromSeconds(10))) throw new IOException("Launcher busy."); }
        catch (AbandonedMutexException) { }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
            var store = Directory.Exists(Path.Combine(game, ".egstore")) ? "Epic" :
                string.Equals(Directory.GetParent(game)?.Name, "common", StringComparison.OrdinalIgnoreCase)
                && File.Exists(Path.Combine(game, "..", "..", "appmanifest_945360.acf")) ? "Steam" : "Standalone";
            var backup = Path.Combine(launcher, "backups", key, Guid.NewGuid().ToString("N"));
            foreach (var name in Files)
            {
                using var input = typeof(LauncherRefresh).Assembly.GetManifestResourceStream("Orbit." + name)
                    ?? throw new IOException("Missing " + name);
                using var memory = new MemoryStream();
                input.CopyTo(memory);
                var bytes = memory.ToArray();
                var target = Path.Combine(launcher, name);
                if (File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(bytes)) continue;
                var tmp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllBytes(tmp, bytes);
                    if (File.Exists(target))
                    {
                        Directory.CreateDirectory(backup);
                        File.Replace(tmp, target, Path.Combine(backup, name));
                    }
                    else File.Move(tmp, target);
                }
                finally { File.Delete(tmp); }
            }
            if (File.Exists(Path.ChangeExtension(marker, ".no-shortcuts")))
            {
                File.WriteAllText(marker, lines[1]);
                return;
            }
            if (!Directory.Exists(desktop)) throw new IOException("Desktop unavailable.");
            var script = Path.Combine(launcher, "Launch.ps1");
            var host = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\WindowsPowerShell\v1.0\powershell.exe");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
            foreach (var mode in new[] { "Orbit", "Vanilla", "Choose" })
            {
                var title = mode == "Choose" ? "Choose mode" : mode;
                string path = Path.Combine(desktop, $"Among Us - {title} - {store} {key}.lnk");
                string args = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -STA -File \"{script}\" -Mode {mode} -GamePath \"{game}\"";
                if (File.Exists(path))
                {
                    dynamic current = shell.CreateShortcut(path);
                    string existing = current.Arguments;
                    if (!existing.Contains(script, StringComparison.OrdinalIgnoreCase) ||
                        !existing.Contains($"\"{game}\"", StringComparison.OrdinalIgnoreCase)) continue;
                    if (existing == args && string.Equals((string)current.TargetPath,host,StringComparison.OrdinalIgnoreCase)) continue;
                }
                string stage = Path.Combine(desktop, "Orbit-" + Guid.NewGuid().ToString("N") + ".lnk");
                try
                {
                    dynamic link = shell.CreateShortcut(stage);
                    link.TargetPath = host;
                    link.Arguments = args;
                    link.WorkingDirectory = launcher;
                    link.IconLocation = Path.Combine(game, "Among Us.exe") + ",0";
                    link.Description = $"Launch Among Us on {store} in {mode} mode.";
                    link.Save();
                    File.Move(stage, path, true);
                }
                finally { File.Delete(stage); }
            }
            File.WriteAllText(Path.ChangeExtension(marker, ".txt"), game);
            File.WriteAllText(marker, lines[1]);
        }
        finally { mutex.ReleaseMutex(); }
    }
}
