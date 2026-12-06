using System;
using HarmonyLib;
using Steamworks;

namespace RecentPlayers
{
    /// <summary>
    /// QuickMenuManager.AddUserToPlayerList(steamId, playerName, playerObjectId) runs on the host
    /// and every client whenever player Steam IDs/names are synced on join, so it covers both roles.
    /// </summary>
    [HarmonyPatch(typeof(QuickMenuManager), "AddUserToPlayerList")]
    internal static class RecordPlayerPatch
    {
        private static void Postfix(object[] __args)
        {
            try
            {
                if (__args.Length < 2 || !(__args[0] is ulong steamId)) return;
                string name = __args[1] as string;

                if (SteamClient.IsValid && steamId == SteamClient.SteamId.Value) return; // skip yourself

                GameNetworkManager gnm = GameNetworkManager.Instance;
                ulong session = gnm != null && gnm.currentLobby.HasValue ? gnm.currentLobby.Value.Id.Value : 0;

                Presence.Joined(steamId);
                Mod.Store.Encounter(steamId, name, session);
                RecentPlayersMenu.RefreshIfOpen(); // also re-sorts who's in the lobby
            }
            catch (Exception e)
            {
                Mod.Log.LogError($"RecordPlayerPatch: {e}");
            }
        }
    }

    [HarmonyPatch(typeof(QuickMenuManager), "Start")]
    internal static class QuickMenuStartPatch
    {
        private static void Postfix(QuickMenuManager __instance) => SafeAttach(__instance);

        internal static void SafeAttach(QuickMenuManager qm)
        {
            try { RecentPlayersMenu.Attach(qm); }
            catch (Exception e) { Mod.Log.LogError($"Menu attach failed: {e}"); }
        }
    }

    [HarmonyPatch(typeof(QuickMenuManager), "OpenQuickMenu")]
    internal static class QuickMenuOpenPatch
    {
        private static void Postfix(QuickMenuManager __instance)
        {
            QuickMenuStartPatch.SafeAttach(__instance); // fallback if Start wasn't patched
            RecentPlayersMenu.Hide();
        }
    }

    [HarmonyPatch(typeof(QuickMenuManager), "CloseQuickMenu")]
    internal static class QuickMenuClosePatch
    {
        private static void Postfix() => RecentPlayersMenu.Hide();
    }
}
