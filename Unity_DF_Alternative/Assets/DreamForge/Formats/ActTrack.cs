// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's event tracks (CINE/*.ACT, docs/formats/cutscenes.md): what is heard and said with each picture of the film
// of the same name.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>What an event of a film's track does.</summary>
    public enum ActEventKind
    {
        /// <summary>Song <see cref="ActEvent.Value"/> of the film's music group, or <see cref="ActTrack.FadeOut"/>, <see cref="ActTrack.StopMusic"/>.</summary>
        Music,
        /// <summary>Line <see cref="ActEvent.Value"/> of the film is said; <see cref="ActTrack.ClearLine"/> takes its caption away.</summary>
        Line,
        /// <summary>Sound <see cref="ActEvent.Value"/>.</summary>
        Sound,
    }

    public readonly struct ActEvent
    {
        public readonly ActEventKind Kind;
        public readonly int Value;
        public ActEvent(ActEventKind kind, int value) { Kind = kind; Value = value; }
    }

    /// <summary>
    /// A track: 16-bit numbers, little end first. The lines the film says, the sounds it plays, then the events of each
    /// picture as pairs of a code and a value; -1 ends each of these lists. A track may end before its film.
    /// </summary>
    [PortedFrom("prophet-code2", "0x00058794, 0x00058970")]
    public sealed class ActTrack
    {
        const short End = -1, MusicCode = -51, LineCode = -50, SoundCode = -52;
        /// <summary>The values of the music's events that start no song, and that of a line's that says nothing.</summary>
        public const int FadeOut = -4, StopMusic = -3, ClearLine = -2;

        static readonly ActEvent[] Nothing = new ActEvent[0];
        readonly List<ActEvent[]> frames = new List<ActEvent[]>();

        /// <summary>The lines the film says and the sounds it plays; an event with another one does nothing.</summary>
        public readonly List<int> Lines = new List<int>(), Sounds = new List<int>();

        /// <summary>The pictures the track has events for or passes over.</summary>
        public int Length => frames.Count;

        /// <summary>The events of picture <paramref name="frame"/>, in their order.</summary>
        public ActEvent[] At(int frame) => frame >= 0 && frame < frames.Count ? frames[frame] : Nothing;

        [NotOriginal(NotOriginalKind.Addition, "a track cut short ends there, where the original read on in memory")]
        public static ActTrack Read(byte[] data)
        {
            var track = new ActTrack();
            int at = 0, count = data.Length / 2;
            short Next() => (short)(data[2 * at] | data[2 * at++ + 1] << 8);
            foreach (var list in new[] { track.Lines, track.Sounds })
                while (at < count)
                {
                    int value = Next();
                    if (value == End) break;
                    list.Add(value);
                }
            var events = new List<ActEvent>();
            while (at < count)
            {
                int code = Next();
                if (code == End)
                {
                    track.frames.Add(events.Count == 0 ? Nothing : events.ToArray());
                    events.Clear();
                    continue;
                }
                if (at == count) break;
                int value = Next();
                if (code == MusicCode) events.Add(new ActEvent(ActEventKind.Music, value));
                else if (code == LineCode) events.Add(new ActEvent(ActEventKind.Line, value));
                else if (code == SoundCode) events.Add(new ActEvent(ActEventKind.Sound, value));
            }
            return track;
        }
    }
}
