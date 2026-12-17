using System;
using Il2CppBrokenArrow.Client.Ecs.UI.BaseElements;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BASkirmishSave;

/// <summary>
/// The lobby "LOAD SAVE" button as a native game UI element: a clone of the lobby's "LEAVE LOBBY" button
/// (same font, style, hover and sound), placed to the left of LEAVE LOBBY.
/// </summary>
internal static class NativeButton
{
    private const string Label = "LOAD SAVE";
    private const string Label_Close = "CLOSE SAVES";

    private static GameObject _go;
    private static UiButton _ui;
    private static TextMeshProUGUI _text;
    private static IntPtr _builtFor;     // the LobbyScreen the button was built for
    private static bool _failed;         // failed → use the IMGUI fallback button
    internal static NetworkStatusTopPanel TopPanel;

    /// <summary>True when the native button is in use (the IMGUI fallback is not drawn).</summary>
    internal static bool Active => !_failed && Alive(_go);

    /// <summary>The button's screen rect (IMGUI coordinates, y flipped) for placing the panel.</summary>
    internal static Rect ScreenRect { get; private set; }

    private static bool Alive(UnityEngine.Object o)
    {
        try { return o != null && !o.WasCollected; } catch { return false; }
    }

    internal static void Update(bool show, bool open)
    {
        try
        {
            var screen = Mod.Screen;
            if (!show || !Alive(screen))
            {
                if (Alive(_go) && _go.activeSelf) _go.SetActive(false);
                return;
            }
            if (_failed) return;

            if (!Alive(_go) || _builtFor != screen.Pointer)
            {
                Build(screen);
                if (_failed) return;
            }

            if (!_go.activeSelf) _go.SetActive(true);
            Place();
            string want = open ? Label_Close : Label;
            if (Alive(_text) && _text.text != want) _text.text = want; // overrides any localization
        }
        catch (Exception ex)
        {
            _failed = true;
            Mod.Log.Error("Could not create the in-game LOAD SAVE button, using fallback button: " + ex);
        }
    }

    private static void Build(Il2CppBrokenArrow.Client.Ecs.UI.Menu.Network.Lobby.LobbyScreen screen)
    {
        if (Alive(_go)) UnityEngine.Object.Destroy(_go);
        _go = null; _ui = null; _text = null;

        var leave = screen._leaveLobbyButton;
        if (!Alive(leave)) { Mod.Log.Warning("LEAVE LOBBY button not found"); _failed = true; return; }

        var src = leave.gameObject;
        _go = UnityEngine.Object.Instantiate(src).Cast<GameObject>();
        _go.name = "BASkirmishSave_LoadButton";
        _go.transform.SetParent(src.transform.parent, false);

        // The clone must not inherit the LEAVE LOBBY action: clear the Unity Button's persistent listeners.
        foreach (var b in _go.GetComponentsInChildren<Button>(true))
            b.onClick = new Button.ButtonClickedEvent();

        // Remove localization components that would switch the text back to "LEAVE LOBBY".
        foreach (var c in _go.GetComponentsInChildren<Component>(true))
        {
            string n = c.GetIl2CppType().Name;
            if (n.IndexOf("Locali", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("I2", StringComparison.Ordinal) == 0)
                UnityEngine.Object.Destroy(c);
        }

        var le = _go.GetComponent<LayoutElement>() ?? _go.AddComponent<LayoutElement>();
        le.ignoreLayout = true;

        _ui = _go.GetComponent<UiButton>();
        _text = _ui != null ? _ui._text : null;
        if (!Alive(_text)) _text = _go.GetComponentInChildren<TextMeshProUGUI>(true);
        if (Alive(_text)) _text.text = Label;

        if (_ui != null)
        {
            Action<GameObject, PointerEventData.InputButton> onClick = (_, btn) =>
            {
                if (btn == PointerEventData.InputButton.Left) LoadPanel.Toggle();
            };
            _ui.add_ClickEvent(onClick);
        }
        else
        {
            var b = _go.GetComponentInChildren<Button>(true);
            if (b == null) throw new InvalidOperationException("button has neither UiButton nor Button");
            Action a = LoadPanel.Toggle;
            b.onClick.AddListener(a);
        }

        _builtFor = screen.Pointer;
        Mod.Log.Msg("LOAD SAVE button created");
    }

    /// <summary>Place the button to the left of LEAVE LOBBY.</summary>
    private static void Place()
    {
        var rt = _go.GetComponent<RectTransform>();
        if (rt == null) return;

        // To the left of LEAVE LOBBY on the same row.
        Vector3 target;
        var leave = Alive(Mod.Screen) ? Mod.Screen._leaveLobbyButton : null;
        var lrt = Alive(leave) ? leave.GetComponent<RectTransform>() : null;
        if (lrt != null)
        {
            var lc = new Il2CppStructArray<Vector3>(4);
            lrt.GetWorldCorners(lc);                          // 0 = bottom left, 2 = top right
            var myc = new Il2CppStructArray<Vector3>(4);
            rt.GetWorldCorners(myc);
            float myW = myc[2].x - myc[0].x, leaveW = lc[2].x - lc[0].x;
            float gap = leaveW * 0.25f;
            target = new Vector3(lc[0].x - gap - myW / 2f, (lc[0].y + lc[2].y) / 2f, rt.position.z);
        }
        else
        {
            target = new Vector3(Screen.width * 0.4f, Screen.height * 0.065f, rt.position.z);
        }
        // Respect the pivot: move the button's centre to the target.
        var c = new Il2CppStructArray<Vector3>(4);
        rt.GetWorldCorners(c);
        var center = (c[0] + c[2]) / 2f;
        rt.position += target - center;

        // The button's screen rect for the IMGUI panel (exact only for Screen Space Overlay).
        rt.GetWorldCorners(c);
        var cam = GetCanvasCamera(rt);
        Vector2 a0 = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
        Vector2 a2 = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
        ScreenRect = new Rect(a0.x, Screen.height - a2.y, a2.x - a0.x, a2.y - a0.y);
    }

    private static Camera GetCanvasCamera(RectTransform rt)
    {
        var canvas = rt.GetComponentInParent<Canvas>();
        if (canvas == null) return null;
        canvas = canvas.rootCanvas;
        return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    internal static Font GameFont()
    {
        try { return Alive(_text) && _text.font != null ? _text.font.sourceFontFile : null; } catch { return null; }
    }
}
