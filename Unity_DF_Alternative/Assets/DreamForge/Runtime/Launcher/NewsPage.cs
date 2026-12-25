// SPDX-License-Identifier: GPL-3.0-only
// The game list's page "What's new": what each release brought, the newest first, from Resources/News.md, which goes out
// with the app, so the page needs no network; Resources/News.de.md is the same in German, point by point (NewsTests).
// A release starts with its entry in both (docs/distribution.md).
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DreamForge.Launcher
{
    /// <summary>Reads News.md and draws it as a page that scrolls (GameLauncher).</summary>
    sealed class NewsPage
    {
        const float ReleaseGap = 44, HeadingHeight = 60, LineGap = 14, Indent = 36, BarWidth = 20;
        const float Wheel = 40;   // the canvas's pixels for one step of the mouse wheel

        sealed class Release
        {
            public string Version, Date;
            public readonly List<string> Lines = new List<string>();
        }

        readonly List<Release> releases = new List<Release>();
        /// <summary>The page is in German, else in English.</summary>
        public readonly bool German;

        float scroll;

        /// <summary>News.md: "## version, date" starts a release, "- text" is one of its points, with **bold** and *slanted* words.</summary>
        /// <param name="language">"de" for the German text, else the English one.</param>
        public NewsPage(string language)
        {
            German = language == "de";
            foreach (string raw in Resources.Load<TextAsset>(German ? "News.de" : "News").text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("## "))
                {
                    var parts = line.Substring(3).Split(new[] { ", " }, 2, StringSplitOptions.None);
                    releases.Add(new Release { Version = parts[0], Date = parts[1] });
                }
                else if (line.StartsWith("- "))
                    releases[releases.Count - 1].Lines.Add(Regex.Replace(Regex.Replace(line.Substring(2), @"\*\*(.+?)\*\*", "<b>$1</b>"), @"\*(.+?)\*", "<i>$1</i>"));
            }
        }

        /// <summary>The version of the newest release.</summary>
        public string Newest => releases[0].Version;

        /// <summary>From the newest release on.</summary>
        public void ToTop() => scroll = 0;

        /// <summary>Draws the page into <paramref name="area"/>; <paramref name="running"/> is the version of this app, whose release says so.</summary>
        public void Draw(Rect area, string running, GUIStyle heading, GUIStyle date, GUIStyle current, GUIStyle text, GUIStyle bar, GUIStyle thumb)
        {
            float width = area.width - BarWidth - 40, height = Lay(width, false);
            float most = Mathf.Max(0, height - area.height);
            var e = Event.current;
            if (e.type == EventType.ScrollWheel)
            {
                scroll += e.delta.y * Wheel;
                e.Use();
            }
            if (most > 0)
            {
                thumb.fixedHeight = Mathf.Max(60, area.height * area.height / height);
                scroll = GUI.VerticalSlider(new Rect(area.xMax - BarWidth, area.y, BarWidth, area.height), scroll, 0, most, bar, thumb);
            }
            scroll = Mathf.Clamp(scroll, 0, most);
            GUI.BeginGroup(area);
            Lay(width, true);
            GUI.EndGroup();

            // The height of all releases; draws them too with "draw".
            float Lay(float w, bool draw)
            {
                float y = draw ? -scroll : 0, top = y;
                foreach (var r in releases)
                {
                    if (draw)
                    {
                        float x = heading.CalcSize(new GUIContent(r.Version)).x + 24;
                        GUI.Label(new Rect(0, y, w, HeadingHeight), r.Version, heading);
                        GUI.Label(new Rect(x, y + 3, w - x, HeadingHeight), r.Date, date);
                        if (r.Version == running)
                            GUI.Label(new Rect(x + date.CalcSize(new GUIContent(r.Date)).x + 24, y + 3, 400, HeadingHeight), German ? "diese Fassung" : "this version", current);
                    }
                    y += HeadingHeight;
                    foreach (string line in r.Lines)
                    {
                        float h = text.CalcHeight(new GUIContent(line), w - Indent);
                        if (draw)
                        {
                            GUI.Label(new Rect(8, y, Indent, h), "\u2022", text);
                            GUI.Label(new Rect(Indent, y, w - Indent, h), line, text);
                        }
                        y += h + LineGap;
                    }
                    y += ReleaseGap;
                }
                return y - top - ReleaseGap;
            }
        }
    }
}
