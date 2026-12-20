// SPDX-License-Identifier: GPL-3.0-only
// The FM music of the user's own game files through the sequencer and the FM model. Values derived from the data go to the
// local goldens file only (docs/architecture.md, "Testing").
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DreamForge.Audio;
using DreamForge.Audio.Music;
using DreamForge.Formats;
using NUnit.Framework;

namespace DreamForge.Tests.Music
{
    public class StrahdMusicDataTests
    {
        /// <summary>Services per song in the regression run: 30 seconds of music.</summary>
        const int Services = 30 * 120;

        [Test]
        public void EveryFmGroupLoadsWithAllItsTimbresAndSongZeroEndsAtOnce()
        {
            var res5 = ResFile.Open(GameData.Require("strahd", "RES5"));
            byte[] init = File.ReadAllBytes(GameData.Require("strahd", "INIT"));
            var library = new TimbreLibrary(File.ReadAllBytes(GameData.Require("strahd", "SAMPLE.AD")));
            Assert.That(library.Count, Is.GreaterThan(0), "SAMPLE.AD reads");
            int fmGroups = init[16] | init[17] << 8;               // below INIT's entry 8 the FM groups (music.c)
            Assert.That(fmGroups, Is.InRange(1, res5.Entries.Count));

            var chip = new RecordingChip(OplKind.Opl2);
            var seq = new XmidiSequencer(chip, library);
            var notes = new StringBuilder();
            seq.MidiTrace = (t, st, d1, d2) => { if ((st & 0xf0) == 0x90) notes.Append('n'); };
            var golden = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            int songsInAll = 0;
            for (int g = 0; g < fmGroups; g++)
            {
                var e = res5.Entries[g];
                Assert.That(e.Type, Is.EqualTo(3), $"group {g}: an XMIDI entry");
                byte[] entry = res5.ReadEntry(e);                   // "EH", type, header length, then u32 length and the file
                int at = 5 + e.HeaderLength;
                int length = entry[at] | entry[at + 1] << 8 | entry[at + 2] << 16 | entry[at + 3] << 24;
                Assert.That(at + 4 + length, Is.LessThanOrEqualTo(entry.Length), $"group {g}: its length fits the entry");
                int songs = seq.LoadGroup(entry, at + 4, length);
                Assert.That(songs, Is.InRange(1, XmidiSequencer.Sequences), $"group {g}: songs");
                songsInAll += songs;
                for (int s = 0; s < songs; s++)
                    Assert.That(seq.TimbreRequest(s), Is.EqualTo(0xffff), $"group {g} song {s}: a timbre missing from SAMPLE.AD");

                // song 0: the music's stop plays it and waits for its end (music.c, snd_music_stop)
                notes.Clear();
                seq.SetTempo(0, 100, 0); seq.Start(0); seq.Service();
                Assert.That(seq.Status(0), Is.EqualTo(SequenceStatus.Done), $"group {g}: song 0 done after one service");
                Assert.That(notes.Length, Is.Zero, $"group {g}: song 0 plays no note");

                for (int s = 1; s < songs; s++)
                {
                    int loops = 0;
                    seq.EventTrace = (t, h, what, v) => { if (what == "loop") loops++; };
                    chip.Clear();
                    seq.Start(s);
                    for (int k = 0; k < Services; k++) seq.Service();
                    seq.Stop(s);
                    seq.EventTrace = null;
                    golden[$"g{g:D2}s{s}"] = $"{chip.Writes} writes, {loops} loops, {GameData.Hash(chip.Log.ToString())}";
                }
            }
            golden["fm groups"] = fmGroups.ToString();
            golden["songs"] = songsInAll.ToString();
            GameData.MatchGoldens("music.fm30s", golden);
        }
    }
}
