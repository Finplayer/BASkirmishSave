using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using Il2CppBrokenArrow.Client.Ecs.SaveSystem;

namespace BASkirmishSave;

/// <summary>IMGUI panel drawn in the lobby: LOAD SAVE → list of skirmish saves → load.</summary>
internal static class LoadPanel
{
    private sealed class SaveEntry
    {
        public string Path;
        public string Name;
        public string ScenarioId;
        public string Scenario;
        public string GameVersion;
        public int Type;
        public DateTime Modified;
        public bool ThisMap;
        public int Location = 1;
    }

    private static bool _open;
    private static List<SaveEntry> _entries = new();
    private static string _status;
    private static float _statusUntil;
    private static int _page;
    private static string _lastError;
    private static GUIStyle _button, _label, _box;
    private static int _styleForHeight;
    private static Font _styleFont;
    private static Texture2D _bgTex, _btnTex, _btnHoverTex;

    private static Texture2D SolidTex(ref Texture2D tex, Color c)
    {
        bool alive; try { alive = tex != null && !tex.WasCollected; } catch { alive = false; }
        if (alive) return tex;
        tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, c);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }
    private static string _scenarioId;

    internal static bool IsOpen => _open;

    /// <summary>The lobby LOAD SAVE button (native clone or IMGUI fallback) opens/closes the list.</summary>
    internal static void Toggle()
    {
        _open = !_open;
        if (_open) { _page = 0; Refresh(_scenarioId); }
    }

    internal static bool Visible() => ShouldShow(out _scenarioId, out _);

    internal static void Close() { _open = false; }

    private static void Status(string msg, float seconds = 8f)
    {
        _status = msg;
        _statusUntil = Time.realtimeSinceStartup + seconds;
        Mod.Log.Msg(msg);
    }

    private static string _lastReason;

    private static bool Hide(string reason)
    {
        if (reason != _lastReason) { _lastReason = reason; Mod.Log.Msg("Load panel hidden: " + reason); }
        return false;
    }

    private static bool ShouldShow(out string scenarioId, out string scenarioName)
    {
        scenarioId = scenarioName = null;
        if (Mod.Lobby == null) return Hide("no lobby service");
        if (Mod.Screen == null) return Hide("no lobby screen");
        bool active;
        try { active = Mod.Screen.gameObject.activeInHierarchy; }
        catch { Mod.Screen = null; return Hide("lobby screen destroyed"); }
        if (!active) return Hide("lobby screen not active");
        var state = Mod.Lobby.State;
        if (state == null) return Hide("Lobby.State null");
        if (state.Options == null) return Hide("Lobby.State.Options null");
        if (state.Options.LobbyType != Il2CppNetworkCommon.Enums.LobbyType.Skirmish)
            return Hide("lobby type " + state.Options.LobbyType);
        var meta = state.ScenarioMeta;
        if (meta != null) { scenarioId = meta.Id.ToString(); scenarioName = meta.Name; }
        if (_lastReason != "OK") { _lastReason = "OK"; Mod.Log.Msg($"Load panel available (lobby map {scenarioName})"); }
        return true;
    }

    private static void EnsureStyles()
    {
        var font = NativeButton.GameFont();
        if (_button != null && _styleForHeight == Screen.height && _styleFont == font) return;
        _styleForHeight = Screen.height;
        _styleFont = font;
        int fs = Math.Max(14, Screen.height / 70);
        _button = new GUIStyle(GUI.skin.button) { fontSize = fs };
        _label = new GUIStyle(GUI.skin.label) { fontSize = fs, wordWrap = true };
        _box = new GUIStyle(GUI.skin.box);
        _box.normal.background = SolidTex(ref _bgTex, new Color(0.05f, 0.05f, 0.05f, 0.97f));
        _box.border = new RectOffset(0, 0, 0, 0);
        _button.normal.background = SolidTex(ref _btnTex, new Color(0.16f, 0.16f, 0.16f, 1f));
        _button.hover.background = SolidTex(ref _btnHoverTex, new Color(0.27f, 0.27f, 0.27f, 1f));
        _button.active.background = _button.hover.background;
        _button.border = new RectOffset(0, 0, 0, 0);
        _button.normal.textColor = _button.hover.textColor = _button.active.textColor = new Color(0.92f, 0.92f, 0.92f);
        if (font != null) { _button.font = font; _label.font = font; }
    }

    internal static void Draw()
    {
        try
        {
            if (!ShouldShow(out var scenarioId, out var scenarioName)) { _open = false; return; }
            _scenarioId = scenarioId;
            EnsureStyles();

            float w = Screen.width, h = Screen.height;
            float bw = w * 0.13f, bh = h * 0.04f;
            // Bottom-left corner, above the "ADDITIONAL SETTINGS" row.
            var btnRect = new Rect(w * 0.037f, h * 0.855f, bw, bh);
            bool native = NativeButton.Active;
            if (native) btnRect = NativeButton.ScreenRect;
            else if (GUI.Button(btnRect, new GUIContent(_open ? "Close saves" : "Load save"), _button))
                Toggle();

            if (_open)
            {
                // GUI.* calls only: GUILayout.BeginScrollView is stripped from the game's IL2CPP build.
                float pw = w * 0.30f, ph = h * 0.45f, pad = h * 0.008f;
                var panel = native
                    ? new Rect(btnRect.center.x - pw / 2f, btnRect.y - ph - h * 0.01f, pw, ph) // above the native button
                    : new Rect(btnRect.x, btnRect.y - ph - h * 0.01f, pw, ph);                 // above the fallback button
                GUI.Box(panel, new GUIContent(""), _box);
                float x = panel.x + pad, y = panel.y + pad, iw = panel.width - 2 * pad;
                float rowH = bh, gap = h * 0.005f;

                GUI.Label(new Rect(x, y, iw, rowH), new GUIContent("Skirmish saves (click one to load)"), _label);
                y += rowH + gap;

                float footerH = rowH * 2;
                float listH = panel.yMax - pad - footerH - rowH - gap - y; // room for the paging buttons
                int perPage = Math.Max(1, (int)(listH / (rowH + gap)));
                int pages = Math.Max(1, (_entries.Count + perPage - 1) / perPage);
                _page = Math.Clamp(_page, 0, pages - 1);

                if (_entries.Count == 0)
                    GUI.Label(new Rect(x, y, iw, rowH * 2), new GUIContent("No skirmish saves yet. Save during a match: Esc → Saves."), _label);

                for (int i = _page * perPage; i < Math.Min(_entries.Count, (_page + 1) * perPage); i++)
                {
                    var e = _entries[i];
                    string kind = e.Type switch { 0 => "auto", 1 => "checkpoint", 2 => "quick", _ => "manual" };
                    string map = (e.Scenario ?? "?").Replace("_Skirmish", "");
                    string text = $"{e.Name}   [{map}]  {kind}, {e.Modified:yyyy-MM-dd HH:mm}";
                    if (e.GameVersion != Application.version) text += $"  [version {e.GameVersion}]";
                    if (GUI.Button(new Rect(x, y, iw, rowH), new GUIContent(text), _button))
                        LoadSave(e);
                    y += rowH + gap;
                }

                float navY = panel.yMax - pad - footerH - rowH - gap;
                if (pages > 1)
                {
                    float nbw = iw * 0.25f;
                    if (_page > 0 && GUI.Button(new Rect(x, navY, nbw, rowH), new GUIContent("< Prev"), _button)) _page--;
                    GUI.Label(new Rect(x + nbw + gap, navY, iw - 2 * (nbw + gap), rowH), new GUIContent($"Page {_page + 1}/{pages}"), _label);
                    if (_page < pages - 1 && GUI.Button(new Rect(x + iw - nbw, navY, nbw, rowH), new GUIContent("Next >"), _button)) _page++;
                }

                GUI.Label(new Rect(x, panel.yMax - pad - footerH, iw, footerH),
                    new GUIContent("The save's own map is loaded. Keep the lobby's AI slots, decks and difficulty the same as when you saved."), _label);
            }

            if (_status != null && Time.realtimeSinceStartup < _statusUntil)
                GUI.Label(native && !_open
                    ? new Rect(btnRect.center.x - w * 0.2f, btnRect.y - bh * 2 - 5, w * 0.4f, bh * 2)
                    : new Rect(btnRect.xMax + 15, btnRect.y, w * 0.4f, bh * 2), new GUIContent(_status), _label);
        }
        catch (Exception ex)
        {
            string err = ex.ToString();
            if (err != _lastError) { _lastError = err; Mod.Log.Error("Load panel error: " + err); }
            _open = false;
        }
    }

    private static void Refresh(string scenarioId)
    {
        _entries = new List<SaveEntry>();
        string root = null;
        try { root = SaveSystemService.SavesPath; } catch { }
        if (string.IsNullOrEmpty(root))
            root = Path.Combine(Application.persistentDataPath, "Saves");
        if (!Directory.Exists(root)) { Status("Save folder not found: " + root); return; }

        foreach (var file in Directory.EnumerateFiles(root, "*.basave", SearchOption.AllDirectories))
        {
            try
            {
                using var zip = ZipFile.OpenRead(file);
                var head = zip.GetEntry("head.json");
                if (head == null) continue;
                using var s = head.Open();
                using var doc = JsonDocument.Parse(s);
                var r = doc.RootElement;
                var entry = new SaveEntry
                {
                    Path = Path.GetFullPath(file),
                    Name = Path.GetFileNameWithoutExtension(file),
                    ScenarioId = r.TryGetProperty("scenarioIdentifier", out var id) ? id.GetString() : null,
                    Scenario = r.TryGetProperty("scenario", out var sc) ? sc.GetString() : null,
                    GameVersion = r.TryGetProperty("gameVersion", out var gv) ? gv.GetString() : null,
                    Type = r.TryGetProperty("type", out var t) ? t.GetInt32() : 3,
                    Location = r.TryGetProperty("location", out var loc) && loc.ValueKind == JsonValueKind.Number ? loc.GetInt32() : 1,
                    Modified = File.GetLastWriteTime(file),
                };
                entry.ThisMap = scenarioId != null && entry.ScenarioId == scenarioId;
                bool skirmish = entry.ThisMap || (entry.Scenario?.EndsWith("_Skirmish", StringComparison.OrdinalIgnoreCase) ?? false)
                    || Path.GetFileName(Path.GetDirectoryName(file) ?? "").EndsWith("_Skirmish", StringComparison.OrdinalIgnoreCase);
                if (skirmish) _entries.Add(entry);
            }
            catch (Exception ex)
            {
                Mod.Log.Warning($"Could not read save ({file}): {ex.Message}");
            }
        }
        _entries = _entries.OrderByDescending(e => e.ThisMap).ThenByDescending(e => e.Modified).ToList();
        Mod.Log.Msg($"Found {_entries.Count} skirmish saves in {root}");
    }

    private static SaveEntry _pending;
    private static int _pendingFrames;

    /// <summary>A click in OnGUI only marks the load; the actual load runs in Update (not in the middle of IMGUI drawing).</summary>
    private static void LoadSave(SaveEntry e)
    {
        if (_pending != null) return;
        _pending = e;
        _pendingFrames = 2;
        _open = false;
        Status($"Loading: {e.Name} ...", 30f);
    }

    internal static void Update()
    {
        if (_pending == null) return;
        if (--_pendingFrames > 0) return;
        var e = _pending;
        _pending = null;

        var lobby = Mod.Lobby;
        if (!Mod.IsSoloSkirmishLobby(lobby, out var why)) { Status("Cannot load: " + why); return; }
        if (Mod.Saves == null || !Mod.Is<SaveSystemService>(Mod.Saves)) { Status("Save system not ready yet. Try again in a moment."); return; }

        try
        {
            Mod.MirrorSince = Time.realtimeSinceStartup;
            Mod.MirrorAll = true;
            Mod.Log.Msg($"Loading save: {e.Path}");
            // Same preparation the game's own TryLaunchSingleplayerLobby does before loading the map.
            lobby.SetPublicOptions();
            var options = lobby.State.Options;
            var campaign = lobby._campaignService;
            if (campaign != null)
                campaign.Difficulty = (Il2CppBrokenArrow.Shared.Ecs.Enums.DifficultyLevel)options.Difficulty;

            Mod.ApplyLobbyDeck("Load");
            Mod.Saves.Load(e.Path, null, null);
        }
        catch (Exception ex)
        {
            Status("Loading failed: " + ex.Message);
            Mod.Log.Error(ex.ToString());
        }
    }
}
