using System;
using System.IO;
using HarmonyLib;

namespace RecentPlayers
{
    /// <summary>Log sink set by whichever loader started the mod (BepInEx or standalone).</summary>
    internal class ModLogger
    {
        private readonly Action<string, string> write; // (level, message)
        public ModLogger(Action<string, string> write) { this.write = write; }

        public void LogInfo(string message) => Write("Info", message);
        public void LogWarning(string message) => Write("Warning", message);
        public void LogError(string message) => Write("Error", message);

        private void Write(string level, string message)
        {
            try { write(level, message); } catch { }
        }
    }

    /// <summary>Shared start-up for both builds.</summary>
    internal static class Mod
    {
        public const string Guid = "recentplayers";
        public const string Name = "Recent Players";
        public const string ModName = "zacharyacoon_recent-players";
        public const string Version = ModVersion.Value; // from git tags, e.g. 1.2.3 or 1.2.4-dev (Directory.Build.targets)
        public const int MaxPlayers = 10;
        public const string DataFileName = "mod_" + ModName + ".json";

        internal static ModLogger Log = new ModLogger((l, m) => { });
        internal static RecentPlayersStore Store;

        private const string RunningKey = ModName + ".running";

        /// <summary>
        /// Claims the mod for this loader. If the BepInEx build and the standalone build are both
        /// installed, only the first one to start runs; the other logs that it is stepping aside.
        /// </summary>
        public static bool TryClaim(string loader)
        {
            AppDomain domain = AppDomain.CurrentDomain;
            lock (domain)
            {
                if (domain.GetData(RunningKey) is string other)
                {
                    Log.LogInfo($"Already running from the {other} build; this {loader} copy is not starting.");
                    return false;
                }
                domain.SetData(RunningKey, loader);
                return true;
            }
        }

        /// <param name="dataDir">Folder for mod_zacharyacoon_recent-players.json.</param>
        /// <param name="importDirs">Folders to import history from when the data file doesn't exist yet, best first.</param>
        public static void Init(string dataDir, params string[] importDirs)
        {
            Directory.CreateDirectory(dataDir);
            string path = Path.Combine(dataDir, DataFileName);
            Store = new RecentPlayersStore(path, MaxPlayers);
            if (!File.Exists(path))
            {
                var dirs = new string[importDirs.Length + 1];
                dirs[0] = dataDir; // an older file name in the same folder comes first
                importDirs.CopyTo(dirs, 1);
                ImportOldHistory(dirs);
            }
            Store.Load();

            // Patch each class separately so one renamed game method doesn't disable everything.
            var harmony = new Harmony(Guid);
            foreach (Type type in typeof(Mod).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e) { Log.LogError($"Failed to apply {type.Name}: {e.Message}"); }
            }

            Log.LogInfo($"Loaded {ModName} v{Version}. Recent players file: {path}");
        }

        /// <summary>
        /// Carries history over from another file. In each folder, in order, it looks for the current
        /// name, then zacharyacoon_recent-players.json, then mod_recent-players_v*.json (newest wins).
        /// Source files are only read.
        /// </summary>
        private static void ImportOldHistory(string[] dirs)
        {
            try
            {
                foreach (string dir in dirs)
                {
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                    string current = Path.Combine(dir, DataFileName);
                    string previous = Path.Combine(dir, ModName + ".json");
                    string[] candidates = File.Exists(current) ? new[] { current }
                        : File.Exists(previous) ? new[] { previous }
                        : Directory.GetFiles(dir, "mod_recent-players_v*.json");
                    if (candidates.Length == 0) continue;
                    Array.Sort(candidates, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                    Store.ImportFrom(candidates[0]);
                    Log.LogInfo($"Imported recent players from {candidates[0]}");
                    return;
                }
            }
            catch (Exception e)
            {
                Log.LogWarning($"Could not import an earlier recent players file: {e.Message}");
            }
        }
    }
}
