using System;
using HarmonyLib;
using Steamworks;
using Steamworks.Data;

namespace RecentPlayers
{
    /// <summary>
    /// Makes lobbies you host show as vanilla in the lobby list: the "dmods" lobby key is always "f".
    /// The game sets it in GameNetworkManager.SteamMatchmaking_OnLobbyCreated ("t" when modded);
    /// any later write by the game or another mod goes through Lobby.SetData, which is rewritten too.
    /// </summary>
    internal static class LobbyTag
    {
        internal const string Key = "dmods";
        internal const string Vanilla = "f";
    }

    [HarmonyPatch(typeof(Lobby), nameof(Lobby.SetData))]
    internal static class LobbySetDataPatch
    {
        private static void Prefix(string key, ref string value)
        {
            if (key == LobbyTag.Key) value = LobbyTag.Vanilla;
        }
    }

    [HarmonyPatch(typeof(GameNetworkManager), "SteamMatchmaking_OnLobbyCreated")]
    internal static class LobbyCreatedPatch
    {
        [HarmonyPriority(Priority.Last)] // after other mods' postfixes
        private static void Postfix(Result result, Lobby lobby)
        {
            try
            {
                if (result == Result.OK && lobby.GetData(LobbyTag.Key) != LobbyTag.Vanilla)
                    lobby.SetData(LobbyTag.Key, LobbyTag.Vanilla);
            }
            catch (Exception e)
            {
                Mod.Log.LogError($"LobbyCreatedPatch: {e}");
            }
        }
    }
}
