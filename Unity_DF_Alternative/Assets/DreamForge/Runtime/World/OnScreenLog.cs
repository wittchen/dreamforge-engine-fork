// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DreamForge.World
{
    /// <summary>
    /// A few lines in the top-left corner showing what just happened (doors, switches, exits, level loads),
    /// so play-testing doesn't need the Unity console. L toggles it. Lines fade out after a while. Only in the editor
    /// (SystemKeys.DeveloperHelps); a player build shows none of them.
    /// It also shows the engine's one notice (<see cref="Announce"/>), over everything and in a player build too, until it is read.
    /// </summary>
    public sealed class OnScreenLog : MonoBehaviour
    {
        [SerializeField, Min(1)] int maxLines = 6;
        [SerializeField, Min(1f)] float secondsShown = 8f;
        [SerializeField] bool visible = true;

        struct Line { public string Text; public float Time; }
        readonly List<Line> lines = new List<Line>();
        GUIStyle style, shadow;

        public bool Visible { get => visible; set => visible = value; }

        /// <summary>The lines now kept, oldest first (for tests).</summary>
        public IEnumerable<string> Lines { get { foreach (var l in lines) yield return l.Text; } }

        public void Add(string text)
        {
            lines.Add(new Line { Text = text, Time = Time.unscaledTime });
            while (lines.Count > maxLines) lines.RemoveAt(0);
        }

        // ---- the notice: an error the player has to know of ----

        /// <summary>How long a notice stands at least, so a key or click meant for the game doesn't take it away unread.</summary>
        const float NoticeSeconds = 2f;

        // Static: the notice of a game that broke off is read after its scene has been loaded anew.
        static string notice;
        static Action noticeRead;
        static float noticeSince;
        GUIStyle noticeStyle;

        // Statics survive Play in the editor when "Enter Play Mode" skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetNotice()
        {
            notice = null;
            noticeRead = null;
        }

        /// <summary>A notice stands and waits for a key or a click; the game stands still meanwhile (SimulationHost).</summary>
        public static bool NoticeOpen => notice != null;

        /// <summary>
        /// Shows <paramref name="text"/> with the place of the log file until a key or a click, after which
        /// <paramref name="read"/> runs; <paramref name="then"/> says what comes then ("to go on"), both in the program's
        /// language (ProgramText). In place of a notice that stands.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "an error of the program is told to the player; the original's stopped or went on without a word")]
        public static void Announce(string text, string then, Action read = null)
        {
            string log = Application.consoleLogPath;
            notice = text + (string.IsNullOrEmpty(log) ? "" : ProgramText.In($"\n\nDetails are in the log:\n{log}", $"\n\nEinzelheiten stehen im Protokoll:\n{log}"))
                     + ProgramText.In($"\n\nPress a key or click {then}.", $"\n\nDrück eine Taste oder klicke, {then}.");
            noticeRead = read;
            noticeSince = Time.unscaledTime;
        }

        // A key counts when it goes down (the host keeps it from the game), a mouse button when it is let go, so its press
        // doesn't reach the game either.
        static void ReadNotice()
        {
            if (Time.unscaledTime - noticeSince < NoticeSeconds) return;
            var kb = SystemKeys.EngineKeyboard;
            var mouse = Mouse.current;
            if (!(kb != null && kb.anyKey.wasPressedThisFrame)
                && !(mouse != null && (mouse.leftButton.wasReleasedThisFrame || mouse.rightButton.wasReleasedThisFrame))) return;
            var read = noticeRead;
            ResetNotice();
            read?.Invoke();
        }

        void DrawNotice()
        {
            noticeStyle ??= new GUIStyle(GUI.skin.label) { richText = false, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            noticeStyle.normal.textColor = Color.white;
            noticeStyle.fontSize = Mathf.Max(14, Screen.height / 36);
            float w = Screen.width * 0.8f, pad = noticeStyle.fontSize;
            float h = Mathf.Min(noticeStyle.CalcHeight(new GUIContent(notice), w - 2 * pad) + 2 * pad, Screen.height);
            var box = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.08f, 0.09f, 0.11f), 0, 0);
            GUI.Label(new Rect(box.x + pad, box.y + pad, w - 2 * pad, h - 2 * pad), notice, noticeStyle);
        }

        void Update()
        {
            if (NoticeOpen)
            {
                ReadNotice();
                return;
            }
            var kb = SystemKeys.DeveloperKeyboard;
            if (kb != null && !SimulationKeys.TextEntry && kb.lKey.wasPressedThisFrame) visible = !visible;
        }

        void OnGUI()
        {
            if (NoticeOpen)
            {
                GUI.depth = -50;   // over the screens' whole-window layers (ScreenOverlay), under the pointer
                DrawNotice();
                return;
            }
            if (!SystemKeys.DeveloperHelps || !visible || lines.Count == 0) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { richText = false };
                shadow = new GUIStyle(style);
                shadow.normal.textColor = Color.black;
            }
            style.fontSize = shadow.fontSize = Mathf.Max(12, Screen.height / 45);   // each time: the window can be resized
            float h = style.fontSize + 6, y = 8;
            foreach (var l in lines)
            {
                float age = Time.unscaledTime - l.Time;
                if (age > secondsShown) continue;
                float a = Mathf.Clamp01((secondsShown - age) / 1.5f);
                var r = new Rect(10, y, Screen.width - 20, h);
                shadow.normal.textColor = new Color(0, 0, 0, a);
                GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), l.Text, shadow);
                style.normal.textColor = new Color(1, 1, 0.85f, a);
                GUI.Label(r, l.Text, style);
                y += h;
            }
        }
    }
}
