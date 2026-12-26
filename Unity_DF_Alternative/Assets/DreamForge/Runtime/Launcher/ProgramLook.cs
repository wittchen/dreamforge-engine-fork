// SPDX-License-Identifier: GPL-3.0-only
// The look of the program's own screens, the game list and the menu in play: colours, text and buttons, and the canvas
// they are laid out on. IMGUI.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Settings;
using UnityEngine;

namespace DreamForge.Launcher
{
    /// <summary>The styles, made once inside OnGUI (they start from GUI.skin), with textures of their own: <see cref="Free"/> when the screen goes.</summary>
    [NotOriginal(NotOriginalKind.Addition, "the program's own screens; the original has none of them")]
    public sealed class ProgramLook
    {
        // Laid out on a 2560 x 1440 canvas and scaled to the window, as in the approved picture (launcher-b-grafik.png).
        public const float CanvasWidth = 2560, CanvasHeight = 1440;

        public static readonly Color Background = new Color(0.08f, 0.09f, 0.11f), Panel = new Color(0.14f, 0.15f, 0.19f);
        public static readonly Color TextColour = new Color(0.92f, 0.92f, 0.92f), Dim = new Color(0.55f, 0.57f, 0.62f);
        public static readonly Color ReadyColour = new Color(0.45f, 0.80f, 0.45f), WarningColour = new Color(0.95f, 0.75f, 0.30f);
        public static readonly Color ButtonColour = new Color(0.30f, 0.42f, 0.70f), ButtonOffColour = new Color(0.22f, 0.23f, 0.27f);

        /// <summary>Text from the largest to the smallest: 72, 34 (dim), 30, 26 and 24; <see cref="Version"/> is 26, dim and at the right.</summary>
        public readonly GUIStyle Heading, Subheading, Title, Small, Status, Version;
        /// <summary>A button to press or a switch that is on, and one in the background or a switch that is off.</summary>
        public readonly GUIStyle Button, ButtonOff;
        /// <summary><see cref="ButtonOff"/> with half its height: two over each other in its place.</summary>
        public readonly GUIStyle ButtonLow;
        /// <summary>A page that scrolls: its text, with bold and slanted words, and its bar.</summary>
        public readonly GUIStyle Page, PageBar, PageThumb;

        readonly List<Object> made = new List<Object>();
        readonly Dictionary<(GUIStyle, Color), GUIStyle> tinted = new Dictionary<(GUIStyle, Color), GUIStyle>();

        public ProgramLook()
        {
            Heading = Text(72);
            Subheading = Colour(Text(34), Dim);
            Title = Text(30);
            Status = Text(24);
            Small = Text(26);
            Version = Colour(Text(26), Dim);
            Version.alignment = TextAnchor.UpperRight;
            Button = MakeButton(ButtonColour, 34);
            ButtonOff = MakeButton(ButtonOffColour, 30);
            ButtonLow = MakeButton(ButtonOffColour, 24);
            Page = new GUIStyle(Small) { richText = true };
            PageBar = new GUIStyle { normal = { background = Solid(ButtonOffColour) } };
            PageThumb = new GUIStyle { normal = { background = Solid(Dim) }, fixedWidth = 20 };
        }

        /// <summary>Destroys the textures; the styles can't be used any more.</summary>
        public void Free()
        {
            foreach (var o in made)
                if (o != null) Object.Destroy(o);
            made.Clear();
        }

        /// <summary>GUI.matrix for drawing in the canvas's units: scaled to the window, in its middle.</summary>
        public static Matrix4x4 Canvas()
        {
            float scale = Mathf.Min(Screen.width / CanvasWidth, Screen.height / CanvasHeight);
            return Matrix4x4.TRS(new Vector3((Screen.width - CanvasWidth * scale) / 2, (Screen.height - CanvasHeight * scale) / 2, 0),
                                 Quaternion.identity, new Vector3(scale, scale, 1));
        }

        /// <summary><paramref name="style"/> with its text in <paramref name="colour"/>.</summary>
        public GUIStyle Colour(GUIStyle style, Color colour)
        {
            if (!tinted.TryGetValue((style, colour), out var s))
            {
                s = new GUIStyle(style);
                s.normal.textColor = s.hover.textColor = s.active.textColor = colour;
                tinted[(style, colour)] = s;
            }
            return s;
        }

        public static void Fill(Rect r, Color colour) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, colour, 0, 0);

        /// <summary>A bar filled up to <paramref name="part"/> (0 to 1).</summary>
        public static void Bar(Rect r, float part)
        {
            Fill(r, ButtonOffColour);
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(part), r.height), ButtonColour);
        }

        /// <summary>
        /// The switch English | Deutsch over <paramref name="r"/>, one half each; with <paramref name="usable"/> false the
        /// other language can't be clicked. The language clicked, for <see cref="ProgramText.Choose"/>, or null.
        /// </summary>
        public string LanguageSwitch(Rect r, bool usable = true)
        {
            float half = r.width / 2;
            return Side(new Rect(r.x, r.y, half, r.height), "English", !ProgramText.German) ? ProgramText.EnglishCode
                 : Side(new Rect(r.x + half, r.y, half, r.height), "Deutsch", ProgramText.German) ? ProgramText.GermanCode : null;

            bool Side(Rect side, string name, bool on)
            {
                if (usable || on) return GUI.Button(side, name, on ? Button : ButtonOff) && !on;
                GUI.Label(side, name, Colour(ButtonOff, Dim));
                return false;
            }
        }

        static GUIStyle Text(int size) => new GUIStyle(GUI.skin.label)
        {
            fontSize = size, wordWrap = true, clipping = TextClipping.Clip, alignment = TextAnchor.UpperLeft,
            normal = { textColor = TextColour },
        };

        GUIStyle MakeButton(Color colour, int size)
        {
            var style = new GUIStyle(GUI.skin.button) { fontSize = size, alignment = TextAnchor.MiddleCenter, border = new RectOffset() };
            style.normal.background = Solid(colour);
            style.hover.background = Solid(Color.Lerp(colour, Color.white, 0.12f));
            style.active.background = Solid(Color.Lerp(colour, Color.black, 0.15f));
            style.normal.textColor = style.hover.textColor = style.active.textColor = TextColour;
            return style;
        }

        Texture2D Solid(Color colour)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
            t.SetPixel(0, 0, colour);
            t.Apply();
            made.Add(t);
            return t;
        }
    }
}
