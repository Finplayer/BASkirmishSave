using System;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppBrokenArrow.Client.Ecs.SaveSystem;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby;
using Il2CppNetworkCommon.Enums;

[assembly: MelonInfo(typeof(BASkirmishSave.Mod), "BA Skirmish Save", "1.0.0", "Jalfrez Factory")]
[assembly: MelonGame("SteelBalalaikaStudio", "BrokenArrow")]

namespace BASkirmishSave;

// When the player is alone in a Skirmish lobby and presses Start, the match is started through the
// game's own (unused) local path NetworkLobbyService.TryLaunchSingleplayerLobby()
// instead of on a game server. Without a network room the game's own saving (Esc → Saves) is available.
// The lobby also gets a LOAD SAVE panel that loads a save with the game's own SaveSystemService.Load.
public class Mod : MelonMod
{
    internal static MelonLogger.Instance Log;
    internal static NetworkLobbyService Lobby;
    internal static SaveSystemService Saves;
    internal static LobbyScreen Screen;

    internal static void SetLobby(NetworkLobbyService lobby, string from)
    {
        if (lobby == null) return;
        if (!Is<NetworkLobbyService>(lobby)) { Log.Warning($"Ignored object of wrong type ({from}): {Il2CppTypeName(lobby)}"); return; }
        if (Lobby == null || Lobby.Pointer != lobby.Pointer) Log.Msg("Lobby found");
        Lobby = lobby;
    }

    /// <summary>Is the object really of type T (IL2CPP class pointer), not just what Harmony's __instance claims.</summary>
    internal static bool Is<T>(Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase o) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        try
        {
            if (o == null || o.Pointer == IntPtr.Zero) return false;
            return Il2CppInterop.Runtime.IL2CPP.il2cpp_object_get_class(o.Pointer) == Il2CppInterop.Runtime.Il2CppClassPointerStore<T>.NativeClassPtr;
        }
        catch { return false; }
    }

    internal static string Il2CppTypeName(Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase o)
    {
        try { return System.Runtime.InteropServices.Marshal.PtrToStringAnsi(Il2CppInterop.Runtime.IL2CPP.il2cpp_class_get_name(Il2CppInterop.Runtime.IL2CPP.il2cpp_object_get_class(o.Pointer))) ?? "?"; }
        catch { return "?"; }
    }

    /// <summary>
    /// The local start (TryLaunchSingleplayerLobby / Load) does not pass the lobby deck: MissionLoader
    /// reads the player's deck from PreloadSharedPlayerDeck.ScenarioStartDeck (like the Scenarios tab),
    /// and when it is empty the game uses the demo deck (99 of every card). Copy the lobby's network deck there.
    /// </summary>
    internal static void ApplyLobbyDeck(string from)
    {
        try
        {
            var screen = Screen;
            var ds = (screen != null && !screen.WasCollected) ? screen._deckService : null;
            if (ds == null) { Log.Warning($"Deck ({from}): deck service not found, the game will use its demo deck"); return; }
            var deck = ds.NetworkDeck;
            if (deck == null) { Log.Warning($"Deck ({from}): lobby deck not found, the game will use its demo deck"); return; }
            Il2CppBrokenArrow.Client.Ecs.Decks_v2.PreloadSharedPlayerDeck.ScenarioStartDeck =
                deck.Cast<Il2CppBrokenArrow.Client.Ecs.Decks.Models.IDeckDataModel>();
            Log.Msg($"Deck ({from}): player deck set to '{deck.Name}'");
        }
        catch (Exception e) { Log.Error($"Setting the deck ({from}) failed: {e}"); }
    }

    internal static void SetSaves(SaveSystemService saves, string from)
    {
        if (saves == null) return;
        if (!Is<SaveSystemService>(saves)) { Log.Warning($"Ignored object of wrong type ({from}): {Il2CppTypeName(saves)}"); return; }
        if (Saves == null || Saves.Pointer != saves.Pointer)
            Log.Msg("Save system found");
        Saves = saves;
    }

    public override void OnInitializeMelon()
    {
        Log = LoggerInstance;
        Log.Msg("BA Skirmish Save 1.0.0 loaded. Solo skirmish only, start the game with Steam \"anticheat off\".");
        try
        {
            // The game's own log is written with a delay and is lost on a crash: mirror Unity logs into the MelonLoader log.
            System.Action<string, string, UnityEngine.LogType> cb = OnUnityLog;
            UnityEngine.Application.add_logMessageReceived(cb);
        }
        catch (Exception e) { Log.Warning("Could not hook the Unity log: " + e.Message); }
    }

    internal static float MirrorSince;
    internal static bool MirrorAll; // mirror every line while a save is loading

    private static void OnUnityLog(string msg, string stack, UnityEngine.LogType type)
    {
        try
        {
            // Only while a save is loading (until the map is ready or 3 minutes have passed).
            if (!MirrorAll) return; // only during a load (for troubleshooting)
            if (MirrorAll && (msg.Contains("Apply loaded scene settings") || UnityEngine.Time.realtimeSinceStartup - MirrorSince > 180f))
            {
                MirrorAll = false;
                Log.Msg("Save loaded.");
            }
            string line = $"[Unity {type}] {msg}";
            if (type == UnityEngine.LogType.Exception || type == UnityEngine.LogType.Error) line += "\n" + stack;
            Log.Msg(line);
        }
        catch { }
    }

    public override void OnUpdate()
    {
        NativeButton.Update(LoadPanel.Visible(), LoadPanel.IsOpen);
        LoadPanel.Update();
    }

    public override void OnGUI()
    {
        LoadPanel.Draw();
    }

    /// <summary>Local start is allowed only when the player is the host and the only human in a Skirmish lobby.</summary>
    internal static bool IsSoloSkirmishLobby(NetworkLobbyService lobby, out string why)
    {
        why = null;
        var state = lobby?.State;
        var options = state?.Options;
        if (state == null || options == null) { why = "no lobby"; return false; }
        if (options.LobbyType != LobbyType.Skirmish) { why = "not a Skirmish lobby"; return false; }
        if (!lobby.IsHost) { why = "you are not the lobby host"; return false; }
        if (state.PlayersCount != 1) { why = $"{state.PlayersCount} human players in lobby (solo only)"; return false; }
        return true;
    }
}

[HarmonyPatch(typeof(NetworkLobbyService), nameof(NetworkLobbyService.ChangeLobbyStatus))]
internal static class Patch_ChangeLobbyStatus
{
    private static bool Prefix(NetworkLobbyService __instance, LobbyStatus status)
    {
        if (!Mod.Is<NetworkLobbyService>(__instance)) return true; // folded native code: not our call
        Mod.Lobby = __instance;
        try
        {
            var state = __instance.State;
            var options = state?.Options;
            if (status == LobbyStatus.Launching)
                Mod.Log.Msg($"Launch: lobby type {(options != null ? options.LobbyType.ToString() : "?")}, human players {state?.PlayersCount}, difficulty {options?.Difficulty}");

            if (status != LobbyStatus.Launching)
                return true; // other status changes (Pending, Searching, Cancelling) as usual

            if (options == null || options.LobbyType != LobbyType.Skirmish)
            {
                Mod.Log.Msg("Not a skirmish lobby: launching normally.");
                return true;
            }

            Mod.ApplyLobbyDeck("Launch");
            bool launched = __instance.TryLaunchSingleplayerLobby();
            Mod.Log.Msg(launched ? "Skirmish started locally." : "Local start failed.");
            if (launched)
                return false; // started locally, nothing is sent to the server

            // Safety lock: a modded match must never go to the game server.
            Mod.Log.Warning("Launch blocked so that a modded match never goes to the game server.");
            return false;
        }
        catch (Exception e)
        {
            Mod.Log.Error("Launch patch failed (launch blocked): " + e);
            return false; // block the server start even on failure
        }
    }
}

[HarmonyPatch(typeof(LobbyScreen), nameof(LobbyScreen.Init))]
internal static class Capture_LobbyScreen_Init
{
    private static void Postfix(LobbyScreen __instance)
    {
        if (!Mod.Is<LobbyScreen>(__instance)) return;
        Mod.Screen = __instance;
        try { Mod.SetLobby(__instance._lobbyService, "LobbyScreen.Init"); } catch (Exception e) { Mod.Log.Error(e.ToString()); }
    }
}

[HarmonyPatch(typeof(LobbyScreen), nameof(LobbyScreen.InitServices))]
internal static class Capture_LobbyScreen_Services
{
    private static void Postfix(LobbyScreen __instance)
    {
        if (!Mod.Is<LobbyScreen>(__instance)) return;
        Mod.Screen = __instance;
        try { Mod.SetLobby(__instance._lobbyService, "LobbyScreen.InitServices"); } catch (Exception e) { Mod.Log.Error(e.ToString()); }
    }
}

[HarmonyPatch(typeof(NetworkStatusTopPanel), nameof(NetworkStatusTopPanel.OnLobbyEvent))]
internal static class Capture_TopPanel_LobbyEvent
{
    private static void Postfix(NetworkStatusTopPanel __instance)
    {
        if (!Mod.Is<NetworkStatusTopPanel>(__instance)) return;
        try { NativeButton.TopPanel = __instance; Mod.SetLobby(__instance._lobbyService, "NetworkStatusTopPanel.OnLobbyEvent"); } catch (Exception e) { Mod.Log.Error(e.ToString()); }
    }
}

// NOTE: small methods (Bind, Unbind, GetScenarioSaves, NetworkLobbyService setters) are NOT patched.
// IL2CPP shares identical native code between many methods, so a Harmony hook also fires for calls from
// completely unrelated classes with an __instance of the wrong type (the cause of the v0.3.6 crashes). Every hook
// therefore checks the object's real IL2CPP type (Mod.Is<T>).

[HarmonyPatch(typeof(NetworkLobbyService), nameof(NetworkLobbyService.ExitLobby))]
internal static class Capture_Lobby_Exit { private static void Postfix(NetworkLobbyService __instance) { if (Mod.Is<NetworkLobbyService>(__instance)) LoadPanel.Close(); } }

[HarmonyPatch(typeof(SaveSystemService), nameof(SaveSystemService.Initialize))]
internal static class Capture_Saves_Init
{
    private static void Postfix(SaveSystemService __instance)
    {
        Mod.SetSaves(__instance, "Initialize");
    }
}

[HarmonyPatch(typeof(EscapeMenu), nameof(EscapeMenu.Initialize))]
internal static class Patch_EscapeMenu_Initialize
{
    private static void Postfix(EscapeMenu __instance)
    {
        if (!Mod.Is<EscapeMenu>(__instance)) return;
        try
        {
            if (__instance._saveService != null) Mod.SetSaves(__instance._saveService, "EscapeMenu");
            bool room = __instance._networkRoomService != null;
            if (room) Mod.Log.Msg("Online match: the game hides Saves here.");
        }
        catch (Exception e)
        {
            Mod.Log.Error("Escape menu hook failed: " + e);
        }
    }
}
