using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace RecentPlayers.Standalone
{
    /// <summary>
    /// Standalone build entry point, called by the version.dll loader once the game's scripts have
    /// loaded. Uses the Harmony that's already loaded (for example BepInEx's) so patches stack with
    /// other mods; otherwise loads the copy embedded in this DLL.
    /// </summary>
    public static class Entry
    {
        private static bool started;
        private static string logPath;
        private static readonly object logLock = new object();

        public static void Start()
        {
            if (started) return;
            started = true;

            // The mod DLL sits in the game folder, next to version.dll.
            string gameDir = Path.GetDirectoryName(typeof(Entry).Assembly.Location);

            logPath = Path.Combine(gameDir, Mod.ModName + ".log");
            try { File.WriteAllText(logPath, ""); } catch { }
            Mod.Log = new ModLogger(WriteLog);

            AppDomain.CurrentDomain.AssemblyResolve += ResolveHarmony;

            try { StartMod(gameDir); }
            catch (Exception e) { Mod.Log.LogError($"Start-up failed: {e}"); }
        }

        // Kept out of Start so Harmony isn't needed until the resolver above is in place.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StartMod(string gameDir)
        {
            if (!Mod.TryClaim("standalone")) return;
            // First run: copy history from the old zacharyacoon_recent-players subfolder, else from
            // the BepInEx build's file, if there is one (read only).
            Mod.Init(gameDir, Path.Combine(gameDir, Mod.ModName), Path.Combine(gameDir, "BepInEx", "config"));
        }

        private static Assembly ResolveHarmony(object sender, ResolveEventArgs args)
        {
            if (new AssemblyName(args.Name).Name != "0Harmony") return null;

            foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
                if (loaded.GetName().Name == "0Harmony") return loaded;

            using (Stream s = typeof(Entry).Assembly.GetManifestResourceStream("0Harmony.dll"))
            {
                if (s == null) return null;
                var bytes = new byte[s.Length];
                int read = 0;
                while (read < bytes.Length) read += s.Read(bytes, read, bytes.Length - read);
                Assembly harmony = Assembly.Load(bytes);
                Mod.Log.LogInfo($"Using bundled Harmony {harmony.GetName().Version}");
                return harmony;
            }
        }

        private static void WriteLog(string level, string message)
        {
            lock (logLock)
            {
                File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}{Environment.NewLine}");
            }
        }
    }
}
