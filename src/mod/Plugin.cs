using BepInEx;

namespace RecentPlayers
{
    /// <summary>
    /// BepInEx build entry point. The standalone build starts from src\Standalone\Entry.cs instead.
    /// Marked vanilla-compatible (AssemblyMetadata in RecentPlayers.csproj), so the Vanilla Compatible mod
    /// keeps hosted lobbies labeled unmodded when every loaded mod is vanilla-compatible.
    /// </summary>
    [BepInPlugin(Mod.Guid, Mod.Name, ModVersion.Numeric)] // BepInEx needs plain X.Y.Z
    [BepInDependency("zacharyacoon.vanillacompatible")]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            var log = Logger;
            Mod.Log = new ModLogger((level, message) =>
            {
                switch (level)
                {
                    case "Error": log.LogError(message); break;
                    case "Warning": log.LogWarning(message); break;
                    default: log.LogInfo(message); break;
                }
            });

            // If the standalone build is installed, it does the work; don't run twice.
            string game = Paths.GameRootPath;
            if (System.IO.File.Exists(System.IO.Path.Combine(game, "version.dll")) &&
                System.IO.Directory.GetFiles(game, "mod_" + Mod.ModName + "_v*.dll").Length > 0)
            {
                Mod.Log.LogInfo($"Standalone build found in {game}; this BepInEx copy is not starting.");
                return;
            }

            if (!Mod.TryClaim("BepInEx")) return;
            Mod.Init(Paths.ConfigPath, Paths.ConfigPath);
        }
    }
}
