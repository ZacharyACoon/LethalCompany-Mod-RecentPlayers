using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace RecentPlayers
{
    public class RecentPlayer
    {
        public string steamId;   // stored as string so JSON readers don't lose 64-bit precision
        public string username;
        public string lastSeenUtc;
    }

    public class ModInfo
    {
        public string name = Mod.ModName;
        public string version = Mod.Version;
    }

    public class RecentPlayersFile
    {
        public ModInfo mod = new ModInfo();   // written before "players"
        public List<RecentPlayer> players = new List<RecentPlayer>();
    }

    /// <summary>Most-recent-first list of players, persisted to JSON.</summary>
    internal class RecentPlayersStore
    {
        private readonly string path;
        private readonly int capacity;
        private readonly List<RecentPlayer> players = new List<RecentPlayer>();

        // The game re-announces every player each time someone joins; only count
        // each player once per lobby so the order isn't reshuffled.
        private readonly HashSet<ulong> seenThisSession = new HashSet<ulong>();
        private ulong sessionKey;

        public RecentPlayersStore(string path, int capacity)
        {
            this.path = path;
            this.capacity = capacity;
        }

        public IReadOnlyList<RecentPlayer> Players => players;

        public void Load() => LoadFile(path);

        /// <summary>Reads another file (e.g. the old file name) and saves it under the current name.</summary>
        public void ImportFrom(string otherPath)
        {
            LoadFile(otherPath);
            if (players.Count > 0) Save();
        }

        private void LoadFile(string path)
        {
            if (!File.Exists(path)) return;
            try
            {
                var file = JsonConvert.DeserializeObject<RecentPlayersFile>(File.ReadAllText(path));
                players.Clear();
                if (file?.players == null) return;

                foreach (RecentPlayer p in file.players)
                {
                    if (p == null || !ulong.TryParse(p.steamId, out _)) continue;
                    if (players.Exists(x => x.steamId == p.steamId)) continue;
                    players.Add(p);
                    if (players.Count == capacity) break;
                }
            }
            catch (Exception e)
            {
                Mod.Log.LogError($"Could not read {path}: {e.Message}");
            }
        }

        /// <summary>Records a player. Returns true if the list changed.</summary>
        public bool Encounter(ulong steamId, string username, ulong session)
        {
            if (steamId == 0) return false; // LAN / no Steam

            if (session != sessionKey)
            {
                sessionKey = session;
                seenThisSession.Clear();
            }
            if (!seenThisSession.Add(steamId)) return false;

            string id = steamId.ToString();
            players.RemoveAll(p => p.steamId == id);
            players.Insert(0, new RecentPlayer
            {
                steamId = id,
                username = string.IsNullOrEmpty(username) ? "Unknown" : username,
                lastSeenUtc = DateTime.UtcNow.ToString("o"),
            });
            if (players.Count > capacity) players.RemoveRange(capacity, players.Count - capacity);

            Save();
            return true;
        }

        /// <summary>
        /// Records that these players just left (or that you left them): last seen becomes now and
        /// they move to the front, keeping their order. They count as new again if they rejoin this lobby.
        /// Returns true if the list changed.
        /// </summary>
        public bool Left(ICollection<ulong> steamIds)
        {
            var moved = new List<RecentPlayer>();
            string now = DateTime.UtcNow.ToString("o");
            foreach (RecentPlayer p in players)
            {
                if (!ulong.TryParse(p.steamId, out ulong id) || !steamIds.Contains(id)) continue;
                p.lastSeenUtc = now;
                moved.Add(p);
            }
            foreach (ulong id in steamIds) seenThisSession.Remove(id);
            if (moved.Count == 0) return false;

            players.RemoveAll(moved.Contains);
            players.InsertRange(0, moved);
            Save();
            return true;
        }

        private void Save()
        {
            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(new RecentPlayersFile { mod = new ModInfo(), players = players }, Formatting.Indented));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Mod.Log.LogError($"Could not write {path}: {e.Message}");
            }
        }
    }
}
