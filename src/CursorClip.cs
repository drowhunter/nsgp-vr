using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace NsgpVr {
// Keeps the mouse inside the game window while the game is the foreground window, so a click near the
// edge (or a second monitor) can't move focus away and leave the headset without input. Released as
// soon as the game loses focus, and on quit.
internal sealed class CursorClip : MonoBehaviour {
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hWnd, ref POINT pt);
    [DllImport("user32.dll")] static extern bool ClipCursor(ref RECT rect);
    [DllImport("user32.dll")] static extern bool ClipCursor(IntPtr rect);

    readonly uint pid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    internal static bool Foreground;   // the game owns the foreground window (for the status log)
    bool clipped;
    RECT last;

    void LateUpdate() {
        try {
            var fg = GetForegroundWindow();
            uint fgPid = 0;
            Foreground = fg != IntPtr.Zero && GetWindowThreadProcessId(fg, out fgPid) != 0 && fgPid == pid;
            if (!Plugin.C.ClipCursor.Value || !Foreground) { Release(); return; }
            RECT client;
            var tl = new POINT();
            if (!GetClientRect(fg, out client) || !ClientToScreen(fg, ref tl)) { Release(); return; }
            var r = new RECT { Left = tl.X, Top = tl.Y, Right = tl.X + client.Right, Bottom = tl.Y + client.Bottom };
            if (r.Right <= r.Left || r.Bottom <= r.Top) { Release(); return; }   // minimised
            if (clipped && r.Left == last.Left && r.Top == last.Top && r.Right == last.Right && r.Bottom == last.Bottom) return;
            if (ClipCursor(ref r)) { clipped = true; last = r; }
        } catch (Exception e) {
            Plugin.Warn("cursor clip failed, turning it off: " + e.Message);
            Plugin.C.ClipCursor.Value = false;
            Release();
        }
    }

    void Release() {
        if (!clipped) return;
        ClipCursor(IntPtr.Zero);
        clipped = false;
    }

    void OnDisable() { Release(); }
    void OnApplicationQuit() { Release(); }
}
}
