// SPDX-License-Identifier: GPL-3.0-only
// The window's first size on a Mac whose display has double density (docs/data-setup.md, section 5).
using System;
using System.Runtime.InteropServices;
using DreamForge.Core;
using UnityEngine;

namespace DreamForge.Launcher
{
    /// <summary>
    /// The project's window of 1280 x 800 counts the screen's pixels, so on a Retina display it is half as wide and high as
    /// on Windows. While the window still has that size, it is made as large as 1280 x 800 of macOS's points, at most nine
    /// tenths of the display. A size the player dragged, which Unity remembers, and one from -screen-width stay.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the engine's window; the original ran on the whole DOS screen")]
    static class MacWindow
    {
        const int Width = 1280, Height = 800;   // defaultScreenWidth and defaultScreenHeight in ProjectSettings.asset
        const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Fit()
        {
            if (Application.platform != RuntimePlatform.OSXPlayer || Application.isBatchMode) return;
            if (Screen.width != Width || Screen.height != Height) return;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-screen-width") >= 0) return;
            IntPtr mode = CGDisplayCopyDisplayMode(CGMainDisplayID());
            if (mode == IntPtr.Zero) return;
            float points = (ulong)CGDisplayModeGetWidth(mode), pixels = (ulong)CGDisplayModeGetPixelWidth(mode), high = (ulong)CGDisplayModeGetPixelHeight(mode);
            CGDisplayModeRelease(mode);
            if (points <= 0) return;
            float scale = Mathf.Min(pixels / points, 0.9f * pixels / Width, 0.9f * high / Height);
            if (scale <= 1) return;
            int w = Mathf.RoundToInt(Width * scale), h = Mathf.RoundToInt(Height * scale);
            Debug.Log($"[Window] {w} x {h} pixels on a display of {pixels} x {high} ({pixels / points:0.##} pixels a point)");
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
        }

        [DllImport(CoreGraphics)] static extern uint CGMainDisplayID();
        [DllImport(CoreGraphics)] static extern IntPtr CGDisplayCopyDisplayMode(uint display);
        [DllImport(CoreGraphics)] static extern UIntPtr CGDisplayModeGetWidth(IntPtr mode);
        [DllImport(CoreGraphics)] static extern UIntPtr CGDisplayModeGetPixelWidth(IntPtr mode);
        [DllImport(CoreGraphics)] static extern UIntPtr CGDisplayModeGetPixelHeight(IntPtr mode);
        [DllImport(CoreGraphics)] static extern void CGDisplayModeRelease(IntPtr mode);
    }
}
