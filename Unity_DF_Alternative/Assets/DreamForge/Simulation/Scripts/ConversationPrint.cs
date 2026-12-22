// SPDX-License-Identifier: GPL-3.0-only
// A conversation written down as it goes on, while the button on its screen is on: what the figure says and what the party
// answers, wrapped, with a line under each answer's branch. The original sent it to the printer; here it goes into a text
// file beside the automap's.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public sealed class ConversationPrint
    {
        /// <summary>What stands before the figure's lines, and before the party's.</summary>
        public const string FigureMark = "R:", PartyMark = "Q:";
        /// <summary>The characters a line has at most.</summary>
        public const int Width = 75;

        /// <summary>The file's name in the game's own folder (<see cref="AutomapState.FileFolder"/>).</summary>
        public string FileName;
        /// <summary>The button is on; it stays so from one conversation to the next.</summary>
        public bool On;

        [PortedFrom("menzo-code2", "0x00027e74")]
        public void Write(GameState g, string mark, string text)
        {
            var b = new StringBuilder(mark).Append('\n');
            foreach (string line in Lines(text)) b.Append(line).Append('\n');
            Append(g, b.Append('\n').ToString());
        }

        /// <summary>The line under what followed an answer.</summary>
        [PortedFrom("menzo-code2", "0x0002a7c4")]
        public void Rule(GameState g) => Append(g, new string('-', Width) + "\n\n");

        /// <summary><paramref name="text"/> in lines of whole words.</summary>
        public static IEnumerable<string> Lines(string text)
        {
            var line = new StringBuilder();
            foreach (string word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > Width)
                {
                    yield return line.ToString();
                    line.Clear();
                }
                if (line.Length > 0) line.Append(' ');
                line.Append(word);
            }
            if (line.Length > 0) yield return line.ToString();
        }

        [NotOriginal(NotOriginalKind.Addition, "a text file, behind what it holds already, instead of the printer (Thomas, 19 December 2026, for the automap); when it cannot be written the game beeps and the button goes off")]
        void Append(GameState g, string text)
        {
            if (!On) return;
            try
            {
                if (string.IsNullOrEmpty(g.Automap.FileFolder) || string.IsNullOrEmpty(FileName)) throw new IOException();
                Directory.CreateDirectory(g.Automap.FileFolder);
                File.AppendAllText(Path.Combine(g.Automap.FileFolder, FileName), text.Replace("\n", "\r\n"), new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                On = false;
                g.Events.Post(GameEventKind.Beep);
            }
        }
    }
}
