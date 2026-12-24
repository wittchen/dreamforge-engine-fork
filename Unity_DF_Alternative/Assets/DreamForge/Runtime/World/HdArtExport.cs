// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DreamForge.Simulation;
using DreamForge.Formats;
using DreamForge.Games;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// "Export ALL remaining art for HD": every picture of the 2D-art files (RES0, RES1, RES2, RES7, RES8; RES3
    /// and RES4 have their own export) written as PNG with transparency to "HD folder\originals\&lt;RES&gt;\",
    /// named like the override files (<see cref="HdArt.FileName"/>), with "manifest.txt" per RES saying what each
    /// picture is and whether the engine draws it. Fonts (RES0 0-10) are exported glyph by glyph and flagged.
    /// Every picture has the colours of the screen that shows it (Games.HdScreenArt), the sky's (RES8) those of the levels
    /// and, where they differ, a file for each (Games.HdSkyArt);
    /// the play screen's frame is see-through where the 3D view shows. The output is game art: it must never be committed.
    /// </summary>
    public static class HdArtExport
    {
        public static readonly string[] Files = { "RES0", "RES1", "RES2", "RES7", "RES8" };

        public static string Run(LevelLoader loader)
        {
            string hd = loader.HdFolder;
            if (hd == null) { Debug.LogWarning("[HD] no HD folder"); return null; }
            string colorsPath = DataPaths.Resolve(loader.Game, "COLORS", loader.DataFolderOverride, out string ce);
            if (colorsPath == null) { Debug.LogWarning($"[HD] {ce}"); return null; }
            var colors = ColorsFile.Open(colorsPath);
            var screens = new HdScreenArt(loader.Profile, colors, loader.ReadGameFile);
            var summary = new StringBuilder();
            foreach (string res in Files)
            {
                string path = DataPaths.Resolve(loader.Game, res, loader.DataFolderOverride, out _);
                if (path == null) continue;
                var file = ResFile.Open(path);
                ILookup<int, ArtFile> sky = null;
                if (res == loader.Profile.View?.SkyPictures)
                {
                    var uses = loader.SkyUses();
                    sky = uses.Files(uses, HdSkyArt.Colours(file, res, colors)).ToLookup(f => f.Entry);
                }
                var r = ExportFile(res, file, loader, colors, screens, sky, Path.Combine(hd, "originals", res));
                summary.Append($"{res}: {r}\n");
            }
            string s = summary.ToString().TrimEnd();
            Debug.Log($"[HD] exported 2D art to {Path.Combine(hd, "originals")}\n{s}");
            return s;
        }

        /// <param name="sky">For the sky's pictures the files of the entries the levels show, each with its name and palette set; else null.</param>
        static string ExportFile(string res, ResFile file, LevelLoader loader, ColorsFile colors, HdScreenArt screens, ILookup<int, ArtFile> sky, string outDir)
        {
            var items = loader.ItemTypes;
            var screen = loader.Profile.Screen;
            int group = int.Parse(res.Substring(3));
            Directory.CreateDirectory(outDir);
            var manifest = new StringBuilder();
            manifest.AppendLine($"{res}: every picture, as PNG with transparency, in the colours of the {(sky == null ? "screen that shows it" : "levels that show it, else in palette 0")}. Override one by putting a file of the same name in <HD folder>\\{res}\\.");
            manifest.AppendLine("Names: <entry>.png for an entry of one picture, <entry>_<frame>.png for each picture of an entry of several.");
            if (sky != null) manifest.AppendLine("<entry>_p<set>.png: the entry in the colours of palette set <set> (COLORS), where they are others than those of <entry>.png.");
            manifest.AppendLine("Columns: file, size, transparency, drawn by the engine, what it is.");
            manifest.AppendLine();
            int entries = 0, pictures = 0, fonts = 0, blank = 0, failed = 0; long bytes = 0;
            for (int e = 0; e < file.Entries.Count; e++)
            {
                byte[] data;
                try { data = file.ReadEntry(file.Entries[e]); } catch (Exception) { continue; }
                if (data.Length < 3 || data[0] != 'E' || data[1] != 'H' || (data[2] != SpriteSheet.Type && data[2] != SpriteSheet.TableType)) continue;
                SpriteSheet sheet;
                try { sheet = SpriteSheet.Decode(data); }
                catch (Exception) { failed++; manifest.AppendLine($"{e}\t-\t-\t-\theader only, no pixels"); continue; }
                entries++;
                bool font = HdArt.IsFont(res, e);
                if (sky != null && sky.Contains(e))
                {
                    var pic = Picture.Of(sheet, 0);
                    foreach (var f in sky[e])
                    {
                        byte[] png = HdArt.Png(HdArt.PictureRgba(pic, colors.Get(f.PaletteSet)), pic.Width, pic.Height);
                        File.WriteAllBytes(Path.Combine(outDir, f.Name + ".png"), png);
                        bytes += png.Length;
                        pictures++;
                        manifest.AppendLine($"{f.Name}.png\t{pic.Width}x{pic.Height}\t{(pic.Transparent != SpriteSheet.NoTransparency ? "transparent" : "opaque")}\tdrawn\t{SkyUse(f)}");
                    }
                    continue;
                }
                var palette = sky == null ? screens.Colours(group, e) : colors.Get(0);
                bool frameOfView = screen != null && HdFrameArt.IsFrame(screen, group, e);
                foreach (var (frame, pic0) in HdArt.Pictures(sheet))
                {
                    var pic = pic0;
                    if (HdArt.AllTransparent(pic)) { blank++; continue; }
                    string name = HdArt.FileName(e, frame, sheet.Count);
                    byte[] rgba = HdArt.PictureRgba(pic, palette);
                    if (frameOfView && screen.SeeThroughColour >= 0)
                        for (int i = 0; i < pic.Width * pic.Height; i++) if (pic.Pixels[pic.Start + i] == screen.SeeThroughColour) rgba[i * 4 + 3] = 0;
                    byte[] png = HdArt.Png(rgba, pic.Width, pic.Height);
                    File.WriteAllBytes(Path.Combine(outDir, name + ".png"), png);
                    bytes += png.Length;
                    pictures++;
                    if (font) fonts++;
                    bool transparent = pic.Transparent != SpriteSheet.NoTransparency;
                    manifest.AppendLine($"{name}.png\t{pic.Width}x{pic.Height}\t{(transparent ? "transparent" : "opaque")}\t{(Drawn(res, e) ? "drawn" : "-")}\t{What(res, e, frame, items)}");
                }
            }
            manifest.Insert(0, $"{entries} entries, {pictures} pictures ({fonts} font glyphs), {blank} blank pictures skipped, {failed} header-only entries.\n");
            File.WriteAllText(Path.Combine(outDir, "manifest.txt"), manifest.ToString());
            return $"{entries} entries, {pictures} pictures ({fonts} of them font glyphs, flagged), {blank} blank skipped, {failed} header-only; {bytes / 1024} KB";
        }

        static readonly Dictionary<int, string> Res2Names = new Dictionary<int, string>
        {
            { 0, "character screen: statistics column (its top 114 rows also head the paperdoll view)" },
            { 2, "character screen: empty party slot (spider web)" },
            { 5, "character screen: paperdoll/statistics switch box" },
            { 6, "character screen: armour class shield" },
            { 7, "character screen: weight clock" },
            { 10, "character screen: backpack grid" },
            { 11, "character screen: mage spell book in the backpack" },
            { 12, "mannequin: drow man with panther" }, { 13, "mannequin: centaur (with its own backpack grid)" },
            { 14, "mannequin: kenku" }, { 15, "mannequin: tall man" }, { 16, "mannequin: tall woman" },
            { 17, "mannequin: short man" }, { 18, "mannequin: short woman" }, { 19, "mannequin: short woman (copy of 18, not drawn)" },
            { 95, "play screen, set 0 (its viewport is made see-through when drawn)" },
        };

        static readonly string[] CursorNames =
        {
            "pointer", "talk", "attack", "turn left", "forward", "turn right", "turn around left", "turn around right",
            "strafe left", "back", "strafe right", "hand",
        };

        /// <summary>RES1 entry of the picture of an item worn on the figure = its icon + this. INFERRED from data:
        /// the 17 helm icons 163-179 line up with the 17 helm pictures 523-539, and the four pieces seen in the
        /// original (elven chain mail 200 -> 560, padded armour 190 -> 550, long sword 40 -> 400, mace 37 -> 397,
        /// shield 31 -> 391, helms 172 -> 532 and 168 -> 528) all match pixel for pixel.</summary>
        const int WornPictureOffset = 360;

        /// <summary>Whether the engine draws this entry somewhere (as of this version).</summary>
        static bool Drawn(string res, int e)
        {
            switch (res)
            {
                case "RES0": return e == 0 || e == 1 || e == MouseControls.CursorEntry || PortraitEffects.Sets.Contains(e);
                case "RES1": return true;   // icons, worn pictures, portraits: any may be drawn depending on the party
                case "RES2": return Res2Names.ContainsKey(e) && e != 19;
            }
            return false;
        }

        static string What(string res, int e, int frame, ItemTypes items)
        {
            if (res == "RES0")
            {
                if (HdArt.IsFont(res, e))
                {
                    char c = (char)Math.Max(0, frame);
                    string ch = c > 32 && c < 127 ? $" '{c}'" : "";
                    return $"FONT {e}, glyph {frame}{ch} - FLAGGED: not overridden unless HD fonts are switched on; upscalers make small text worse" +
                           (e == 0 ? " (font 0: the character screen's white text)" : e == 1 ? " (font 1: the black AC digits)" : "");
                }
                if (e == MouseControls.CursorEntry) return $"cursor {frame}: {(frame >= 0 && frame < CursorNames.Length ? CursorNames[frame] : "not used")}";
                if (PortraitEffects.Sets.Contains(e)) return $"portrait effect, frame {frame} (drawn over a portrait; which spell or state is not known)";
                return "not drawn by the engine; use not known";
            }
            if (res == "RES1")
            {
                var parts = new List<string>();
                if (items != null)
                {
                    var icon = Enumerable.Range(0, items.Count).Select(i => items[i]).Where(t => t != null && t.Icon == e && t.Name.Length > 0).Select(t => t.Name).Distinct().ToList();
                    if (icon.Count > 0) parts.Add("item icon: " + Few(icon));
                    var worn = Enumerable.Range(0, items.Count).Select(i => items[i]).Where(t => t != null && t.Icon + WornPictureOffset == e && t.Name.Length > 0).Select(t => t.Name).Distinct().ToList();
                    if (worn.Count > 0) parts.Add("worn on the figure: " + Few(worn) + " (tall figures)");
                    var shortPic = Enumerable.Range(0, items.Count).Select(i => items[i]).Where(t => t != null && (t.Kind == EquipRules.KindArmour || t.Kind == EquipRules.KindCloak) && t.Icon + WornPictureOffset + 1 == e && t.Name.Length > 0).Select(t => t.Name).Distinct().ToList();
                    if (shortPic.Count > 0) parts.Add("worn on the figure: " + Few(shortPic) + " (short figures)");
                }
                if (e >= 720 && e <= 767) parts.Add($"portrait (men's faces 720-767), number {e - 720}");
                else if (e >= 768 && e <= 802) parts.Add($"portrait (women's faces 768-802), number {e - 768}");
                return parts.Count > 0 ? string.Join("; ", parts) : "use not known (not an item icon, worn picture or party portrait)";
            }
            if (res == "RES2") return Res2Names.TryGetValue(e, out var n) ? n + (frame >= 0 ? $", frame {frame}" : "") : "not drawn by the engine; use not known";
            return "not drawn by the engine; use not known";
        }

        /// <summary>"cloud tile by day; levels 11": what a sky picture is and which levels show it in these colours.</summary>
        static string SkyUse(ArtFile f)
        {
            var uses = f.Uses.Select(u => u.Split(new[] { ": " }, 2, StringSplitOptions.None)).ToList();     // "L11: cloud tile by day"
            var levels = uses.Select(u => int.Parse(u[0].Substring(1))).Distinct().OrderBy(n => n);
            return $"{string.Join(", ", uses.Select(u => u[1]).Distinct())}; levels {string.Join(",", levels)}";
        }

        static string Few(List<string> names) => names.Count <= 3 ? string.Join(", ", names) : $"{string.Join(", ", names.Take(3))} and {names.Count - 3} more";
    }
}
