// SPDX-License-Identifier: GPL-3.0-only
// The XMIDI driver shell, after revenloft-re's src/platform/audio/pfa_seq.c (itself written from the behaviour of AIL 2.14's
// XMIDI.ASM), with the parts the game reaches: registration, start, stop, resume, status, volume and tempo with their ramps, the
// note queue, FOR / NEXT loops and the logged controllers. Names follow pfa_seq.c and AIL.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Audio.Music
{
    /// <summary>
    /// The XMIDI sequencer with the FM driver model behind it (revenloft-re pfa_seq.c, pfa_fm.c and the registration
    /// and timbre loading of src/engine/audio/music.c). Facts it keeps, as the music depends on them: one service per
    /// 1/120 s; the tempo percentage is a DDA (one interval per 100); a delay byte d holds the sequence for max(d, 1)
    /// intervals; a note-on carries its duration and the 32-entry note queue turns it off that many intervals later,
    /// at the start of an interval, before its events (a full queue overwrites entry 0 without a note-off); at the end
    /// of the track the sequence's sustain and voice protection are released and it is done, but notes still queued
    /// stay on; FOR (116) and NEXT (117) loop in four levels, count 0 for ever, a NEXT below 64 is ignored; volume and
    /// tempo ramps step every 10 · ms / delta units of 100 µs, 83 units per service.
    /// Not built, because the game never reaches them: branches (RBRN), channel locks and their protection
    /// (controllers 110, 111), the callback (119), the beat and bar count (118 and the time signature and tempo meta
    /// events, which the driver keeps for the beat and bar queries only), the indirect controller prefix (115), the
    /// controller, channel-map and channel-lock queries and the release of a sequence while it plays.
    /// Song k of the loaded group is sequence handle k, as the group's songs are registered in order.
    /// </summary>
    [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "struct pfa_seq_state")]
    public sealed class XmidiSequencer : IMusicSource
    {
        /// <summary>Sequence handles (AIL: 8).</summary>
        public const int Sequences = 8;
        const int NChans = 16, MaxNotes = 32, ForNest = 4, NumControls = 9;
        const int QuantTime = 8333;                                 // µs per interval
        const int CcPartVolume = 7, CcModulation = 1, CcPanpot = 10, CcExpression = 11, CcSustain = 64, CcPatchBankSel = 114,
                  CcChanLock = 110, CcChanProtect = 111, CcVoiceProtect = 112, CcIndirect = 115, CcForLoop = 116,
                  CcNextLoop = 117, CcClearBeatBar = 118, CcCallback = 119;
        const int IdxPv = 0, IdxSus = 4, IdxVProt = 8;
        const int MinTrueChan = 2, MaxRecChan = 10;                 // channels 2..10 play
        static readonly byte[] LoggedCtrls = { CcPartVolume, CcModulation, CcPanpot, CcExpression, CcSustain, CcPatchBankSel, CcChanLock, CcChanProtect, CcVoiceProtect };
        static readonly byte[] CtrlDefault = { 127, 0, 64, 127, 0, 0, 0, 0, 0 };
        static readonly int[] PrgDefault = { 68, 48, 95, 78, 41, 3, 110, 122, -1 };   // (Roland defaults) channels 2..10

        /// <summary>One sequence's state (XMIDI.ASM state_table; revenloft-re struct pfa_seq_state).</summary>
        sealed class SeqState
        {
            public bool Registered, SeqStarted;
            public XmidiSequence X;
            public int Ptr;                                         // EVNT_ptr: offset into EVNT
            public SequenceStatus Status;
            public int IntervalCnt, NoteCount;
            public int VolPercent, VolTarget; public uint VolAccum, VolPeriod;
            public int TempoError, TempoPercent, TempoTarget; public uint TempoAccum, TempoPeriod;
            public readonly int[] ForPtr = new int[ForNest], ForCnt = new int[ForNest];
            public readonly byte[] ChanProgram = new byte[NChans], ChanPitchL = new byte[NChans], ChanPitchH = new byte[NChans];
            public readonly byte[,] Controls = new byte[NumControls, NChans];   // 0xFF: never set
            public readonly byte[] NoteChan = new byte[MaxNotes], NoteNum = new byte[MaxNotes];
            public readonly int[] NoteTime = new int[MaxNotes];
        }

        readonly SeqState[] seq = new SeqState[Sequences];
        readonly FmDriver fm;
        TimbreLibrary library;
        byte[] data;
        bool serviceActive;

        /// <inheritdoc/>
        public IOplChip Chip { get; }

        /// <summary>Driver services run so far (pfa_service_count); the time stamp of <see cref="MidiTrace"/> and <see cref="EventTrace"/>.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa.c", "pfa_service_count")]
        public uint Services { get; private set; }

        /// <summary>For tests and tools: every MIDI message the sequencer sends, with the service it was sent in (pfa_trace.midi). Set after construction, so the driver's start messages are not in it.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa.c", "pfa_set_trace")]
        public Action<uint, int, int, int> MidiTrace { get; set; }

        /// <summary>For tests and tools: note-offs from the queue are in <see cref="MidiTrace"/>; here loops ("loop", the FOR's offset) and ends ("end": the offset after the event; "overrun": the offset of the event that runs off the chunk, or the chunk's end) (pfa_trace.seq_event).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa.c", "pfa_set_trace")]
        public Action<uint, int, string, long> EventTrace { get; set; }

        /// <summary>
        /// The driver's start: the FM model on <paramref name="chip"/> (null: sequences run, nothing sounds), then the
        /// controllers, pitch wheels and default programs of channels 2..10 sent as the driver does.
        /// <paramref name="library"/> is the timbre library a group's missing timbres come from (null: none installed).
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_init")]
        public XmidiSequencer(IOplChip chip, TimbreLibrary library)
        {
            Chip = chip;
            this.library = library;
            for (int h = 0; h < Sequences; h++) seq[h] = new SeqState();
            fm = new FmDriver(chip);
            for (int k = 0; k < NumControls; k++)                   // controllers to their defaults, channels 2..10
                for (int ch = MinTrueChan - 1; ch <= MaxRecChan - 1; ch++)
                    MidiOut(0xB0 | ch, LoggedCtrls[k], CtrlDefault[k]);
            for (int ch = MinTrueChan - 1; ch <= MaxRecChan - 1; ch++)
            {                                                       // pitch wheels centred, default programs
                MidiOut(0xE0 | ch, 0x00, 0x40);
                if (PrgDefault[ch - 1] >= 0) MidiOut(0xC0 | ch, PrgDefault[ch - 1], 0);
            }
        }

        /// <summary>
        /// The timbre library a group's missing timbres come from when <see cref="LoadGroup"/> runs (null: none installed),
        /// as music.c reads g_snd_timbre_bank. Timbres already installed stay in the driver's cache: a run plays one game's music.
        /// </summary>
        public TimbreLibrary Library { get => library; set => library = value; }

        /// <summary>The FM driver model, for tests (timbre cache) and tools.</summary>
        public FmDriver Fm => fm;

        /// <summary>The sequencer's one way to the FM model; without a chip the message only goes to the trace.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa.c", "pfa_midi_out")]
        void MidiOut(int status, int d1, int d2)
        {
            MidiTrace?.Invoke(Services, status & 0xFF, d1 & 0xFF, d2 & 0xFF);
            if (Chip != null) fm.Midi(status, d1, d2);
        }

        [PortedFrom("revenloft-re", "src/platform/audio/pfa.c", "pfa_event")]
        void Event(int h, string what, long value) => EventTrace?.Invoke(Services, h, what, value);

        static int CtrlIndex(int c)
        {
            for (int k = 0; k < NumControls; k++) if (LoggedCtrls[k] == c) return k;
            return -1;
        }

        bool Valid(int h) => h >= 0 && h < Sequences && seq[h].Registered;

        // ------------------------------------------------------------------ rewind_seq

        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "rewind_seq")]
        static void RewindSeq(SeqState s)
        {
            for (int k = 0; k < ForNest; k++) s.ForCnt[k] = -1;
            for (int k = 0; k < NChans; k++) s.ChanProgram[k] = s.ChanPitchL[k] = s.ChanPitchH[k] = 0xFF;
            for (int k = 0; k < NumControls; k++) for (int ch = 0; ch < NChans; ch++) s.Controls[k, ch] = 0xFF;
            for (int k = 0; k < MaxNotes; k++) s.NoteChan[k] = 0xFF;
            s.IntervalCnt = 0; s.NoteCount = 0;
            s.VolPercent = s.VolTarget = 100;                       // DEF_SYNTH_VOL
            s.TempoPercent = s.TempoTarget = 100; s.TempoError = 0;
        }

        // ------------------------------------------------------------------ note queue

        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "note_off_entry")]
        void NoteOffEntry(SeqState s, int k)
        {
            int chan = s.NoteChan[k];
            s.NoteChan[k] = 0xFF;
            MidiOut(0x80 | chan, s.NoteNum[k], 0);
        }

        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "flush_note_queue")]
        void FlushNoteQueue(SeqState s)
        {
            for (int k = 0; k < MaxNotes; k++) if (s.NoteChan[k] != 0xFF) NoteOffEntry(s, k);
            s.NoteCount = 0;
        }

        // ------------------------------------------------------------------ reset_sequence / restore_sequence

        /// <summary>On stop or end: sustain and voice protection the sequence set are released.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "reset_sequence")]
        void ResetSequence(SeqState s)
        {
            for (int ch = 0; ch < NChans; ch++)
            {
                if ((sbyte)s.Controls[IdxSus, ch] >= 64) MidiOut(0xB0 | ch, CcSustain, 0);
                if ((sbyte)s.Controls[IdxVProt, ch] >= 64) MidiOut(0xB0 | ch, CcVoiceProtect, 0);
            }
        }

        /// <summary>On resume: the logged controllers in the driver's order, then pitch wheels and programs.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "restore_sequence")]
        void RestoreSequence(int h)
        {
            SeqState s = seq[h];
            for (int k = 0; k < NumControls; k++)
            {
                if (LoggedCtrls[k] == CcChanLock) continue;
                for (int ch = 0; ch < NChans; ch++)
                    if (s.Controls[k, ch] != 0xFF) XmidiControl(h, ch, LoggedCtrls[k], s.Controls[k, ch]);
            }
            for (int ch = 0; ch < NChans; ch++)
            {
                if (s.ChanPitchL[ch] != 0xFF && s.ChanPitchH[ch] != 0xFF) MidiOut(0xE0 | ch, s.ChanPitchL[ch], s.ChanPitchH[ch]);
                if (s.ChanProgram[ch] != 0xFF) MidiOut(0xC0 | ch, s.ChanProgram[ch], 0);
            }
        }

        // ------------------------------------------------------------------ XMIDI_volume / XMIDI_control

        /// <summary>Sends each channel's volume (controller 7) scaled by the sequence's volume percentage, at most 127.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "xmidi_volume")]
        void XmidiVolume(SeqState s)
        {
            for (int ch = 0; ch < NChans; ch++)
            {
                if (s.Controls[IdxPv, ch] == 0xFF) continue;
                long v = (long)s.Controls[IdxPv, ch] * s.VolPercent / 100;
                if (v >= 127) v = 127;
                MidiOut(0xB0 | ch, CcPartVolume, (int)v);
            }
        }

        /// <summary>
        /// A controller event: logged when the driver logs it; volume scaled by the sequence's percentage; FOR and NEXT
        /// run the loops; everything else goes to the FM model. Controllers 110, 111, 115, 118 and 119 do nothing here.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "xmidi_control")]
        [NotOriginal(NotOriginalKind.Inferred, "controllers 110, 111, 115, 118 and 119 (channel lock and protection, indirect prefix, beat and bar reset, callback) only end the event: none of them is in the game's music, so their effects are not built")]
        void XmidiControl(int h, int chan, int con, int val)
        {
            SeqState s = seq[h];
            chan &= 0x0F; con &= 0xFF; val &= 0xFF;
            int k = CtrlIndex(con);
            if (k >= 0) s.Controls[k, chan] = (byte)val;
            switch (con)
            {
                case CcPartVolume:
                    if (s.VolPercent != 100)
                    {
                        long v = (long)val * s.VolPercent / 100;
                        val = v >= 127 ? 127 : (int)v;
                    }
                    break;
                case CcForLoop:
                    for (k = 0; k < ForNest; k++)
                        if (s.ForCnt[k] == -1) { s.ForCnt[k] = val; s.ForPtr[k] = s.Ptr; break; }
                    return;
                case CcNextLoop:
                    if (val < 64) return;                           // a BREAK: ignored
                    for (k = ForNest - 1; k >= 0 && s.ForCnt[k] == -1; k--) { }
                    if (k < 0) return;
                    if (s.ForCnt[k] != 0 && --s.ForCnt[k] == 0) { s.ForCnt[k] = -1; return; }
                    s.Ptr = s.ForPtr[k];                            // back to the FOR event (the caller steps over it)
                    Event(h, "loop", s.Ptr);
                    return;
                case CcChanLock:
                case CcChanProtect:
                case CcIndirect:
                case CcClearBeatBar:
                case CcCallback:
                    return;
            }
            MidiOut(0xB0 | chan, con, val);
        }

        // ------------------------------------------------------------------ the event interpreter

        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "read_vln")]
        bool ReadVln(SeqState s, ref int p, out uint v)
        {
            uint x = 0; v = 0;
            for (int k = 0; k < 5 && p < s.X.EvntSize; k++)
            {
                byte b = data[s.X.EvntAt + p++];
                x = x << 7 | (uint)(b & 0x7F);
                if ((b & 0x80) == 0) { v = x; return true; }
            }
            return false;
        }

        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "end_sequence")]
        void EndSequence(int h, string why)
        {
            SeqState s = seq[h];
            ResetSequence(s);
            s.Status = SequenceStatus.Done;
            Event(h, why, s.Ptr);
        }

        /// <summary>A note-on with its duration: into the note queue and to the FM model. The event's size, 0 if it runs off the chunk.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "note_on")]
        int NoteOn(SeqState s)
        {
            int p = s.Ptr + 3;
            if (p > s.X.EvntSize || !ReadVln(s, ref p, out uint dur)) return 0;
            int e = s.X.EvntAt + s.Ptr;
            int chan = data[e] & 0x0F, k;
            for (k = 0; k < MaxNotes && s.NoteChan[k] != 0xFF; k++) { }
            if (k == MaxNotes) k = 0;                               // queue full: entry 0 is overwritten
            else s.NoteCount++;
            s.NoteChan[k] = (byte)chan;
            s.NoteNum[k] = data[e + 1];
            s.NoteTime[k] = unchecked((int)(dur - 1));              // predecremented: the queue watches for < 0
            MidiOut(0x90 | chan, data[e + 1], data[e + 2]);
            return p - s.Ptr;
        }

        const int EndOfTrack = -1;

        /// <summary>A meta event: the end of track ends the sequence; the others are stepped over. The event's size, 0 if malformed, <see cref="EndOfTrack"/> at the end.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "meta")]
        int Meta(int h)
        {
            SeqState s = seq[h];
            int p = s.Ptr + 2;
            if (p > s.X.EvntSize || !ReadVln(s, ref p, out uint len) || len > (uint)(s.X.EvntSize - p)) return 0;
            int type = data[s.X.EvntAt + s.Ptr + 1];
            if (type == 0x2F) { s.Ptr = p + (int)len; EndSequence(h, "end"); return EndOfTrack; }
            return p - s.Ptr + (int)len;
        }

        /// <summary>System exclusive: no FM driver sends it, so it is stepped over. The event's size, 0 if malformed.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "sysex")]
        int Sysex(SeqState s)
        {
            int p = s.Ptr + 1;
            if (!ReadVln(s, ref p, out uint len) || len > (uint)(s.X.EvntSize - p)) return 0;
            return p - s.Ptr + (int)len;
        }

        /// <summary>The events of one interval, up to the next delay byte; false when the sequence stopped.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "run_events")]
        bool RunEvents(int h)
        {
            SeqState s = seq[h];
            for (;;)
            {
                int n = s.X.EvntSize, size = 0, e = s.X.EvntAt;
                if (s.Ptr >= n) { EndSequence(h, "overrun"); return false; }
                int b = data[e + s.Ptr];
                if (b < 0x80) { s.Ptr++; s.IntervalCnt = b; return true; }
                int st = b & 0xF0, ch = b & 0x0F;
                int d1 = s.Ptr + 1 < n ? data[e + s.Ptr + 1] : 0;
                int d2 = s.Ptr + 2 < n ? data[e + s.Ptr + 2] : 0;
                if (st == 0xF0)
                {
                    size = ch == 0x0F ? Meta(h) : Sysex(s);
                    if (size == EndOfTrack) return false;
                }
                else if (st == 0xB0)
                {
                    if (s.Ptr + 3 <= n) { XmidiControl(h, ch, d1, d2); size = 3; }
                }
                else if (st >= 0xC0 && st <= 0xE0)
                {
                    size = st == 0xE0 ? 3 : 2;
                    if (st == 0xE0) { s.ChanPitchL[ch] = (byte)d1; s.ChanPitchH[ch] = (byte)d2; }
                    if (st == 0xC0) s.ChanProgram[ch] = (byte)d1;
                    if (s.Ptr + size > n) size = 0;
                    else MidiOut(st | ch, d1, size == 3 ? d2 : 0);
                }
                else if (st == 0xA0)
                {
                    size = s.Ptr + 3 <= n ? 3 : 0;
                    if (size != 0) MidiOut(st | ch, d1, d2);
                }
                else size = NoteOn(s);
                if (size == 0) { EndSequence(h, "overrun"); return false; }
                s.Ptr += size;
                if (s.Status != SequenceStatus.Playing) return false;
            }
        }

        /// <summary>A ramp step of serve_driver's tempo and volume gradients: the whole periods in the accumulator, one percent each, towards the target. True if the value changed.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "ramp")]
        static bool Ramp(ref int percent, int target, ref uint accum, uint period)
        {
            bool below = percent < target; int cx = 0; int acc = unchecked((int)(accum + QuantTime / 100));
            for (;;)
            {
                accum = unchecked((uint)acc);
                acc -= unchecked((int)period);
                if (acc < 0) break;
                cx++;
            }
            if (cx == 0) return false;
            if (below) percent = percent + cx > target ? target : percent + cx;
            else percent = percent - cx < target ? target : percent - cx;
            return true;
        }

        // ------------------------------------------------------------------ serve_driver

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa.c", "pfa_service")]
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_serve")]
        public void Service()
        {
            Services++;
            if (serviceActive) return;
            serviceActive = true;
            for (int h = 0; h < Sequences; h++)
            {
                SeqState s = seq[h];
                if (!s.Registered || s.Status != SequenceStatus.Playing) continue;
                s.TempoError += s.TempoPercent;
                bool ended = false;
                while (s.TempoError - 100 >= 0)
                {                                                   // one interval per 100 of the tempo DDA
                    s.TempoError -= 100;
                    for (int k = 0; k < MaxNotes && s.NoteCount != 0; k++)  // expired notes off
                        if (s.NoteChan[k] != 0xFF && --s.NoteTime[k] < 0) { NoteOffEntry(s, k); s.NoteCount--; }
                    if (--s.IntervalCnt <= 0 && !RunEvents(h)) { ended = true; break; }   // ended: no gradients
                }
                if (ended) continue;
                if (s.TempoPercent != s.TempoTarget)
                    Ramp(ref s.TempoPercent, s.TempoTarget, ref s.TempoAccum, s.TempoPeriod);
                if (s.VolPercent != s.VolTarget && Ramp(ref s.VolPercent, s.VolTarget, ref s.VolAccum, s.VolPeriod))
                    XmidiVolume(s);
            }
            serviceActive = false;
        }

        // ------------------------------------------------------------------ the API calls

        /// <summary>Registers sequence <paramref name="num"/> of the loaded group in the first free handle; -1 when none is free or there is no such sequence.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_register")]
        int Register(int offset, int count, int num)
        {
            int h;
            for (h = 0; h < Sequences && seq[h].Registered; h++) { }
            if (h == Sequences) return -1;
            if (data == null || !XmidiFile.Find(data, offset, count, num, out XmidiSequence x)) return -1;
            SeqState s = seq[h];
            s.X = x; s.Registered = true; s.SeqStarted = false; s.Status = SequenceStatus.Stopped; s.Ptr = 0;
            s.VolAccum = s.VolPeriod = s.TempoAccum = s.TempoPeriod = 0;
            RewindSeq(s);
            return h;
        }

        /// <summary>The first timbre in <paramref name="h"/>'s TIMB chunk that is not in the timbre cache, as bank · 256 + patch; 0xFFFF for none.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_timbre_request")]
        public int TimbreRequest(int h)
        {
            if (!Valid(h)) return 0xFFFF;
            SeqState s = seq[h];
            if (s.X.TimbAt < 0 || s.X.TimbSize < 2) return 0xFFFF;
            int t = s.X.TimbAt;
            int cnt = data[t] | data[t + 1] << 8;
            for (int k = 0; k < cnt && 2 + 2 * k + 2 <= s.X.TimbSize; k++)
            {
                int num = data[t + 2 + 2 * k], bank = data[t + 3 + 2 * k];
                if (fm.IndexTimbre(bank, num) < 0) return bank << 8 | num;
            }
            return 0xFFFF;
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_load_song")]
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_register")]
        [NotOriginal(NotOriginalKind.Addition, "stops asking for a song's timbres when one could not be installed (bigger than the cache, or every resident timbre protected) and after as many installs as its TIMB chunk has entries (a song needing more timbres than the cache holds evicts its own), where the original asks for ever")]
        public int LoadGroup(byte[] data, int offset, int count)
        {
            ReleaseGroup();
            this.data = null;
            if (data == null || offset < 0 || count < 0 || count > data.Length - offset) return -1;
            int songs = XmidiFile.Count(data, offset, count);
            if (songs < 0) return -1;
            this.data = data;
            if (songs > Sequences) songs = Sequences;
            for (int k = 0; k < songs; k++)
            {
                int h = Register(offset, count, k);
                if (library == null) continue;
                int request, installs = TimbCount(h);
                while ((request = TimbreRequest(h)) != 0xFFFF && installs-- > 0)
                {                                                   // a timbre missing from the library leaves the song as it is
                    int bank = request / 256, patch = request % 256;
                    int at = library.Find(bank, patch);
                    if (at < 0) break;
                    fm.InstallTimbre(bank, patch, library.Data, at);
                    if (fm.IndexTimbre(bank, patch) < 0) break;     // not installed: the original would ask for ever
                }
            }
            return songs;
        }

        /// <summary>The number of entries in <paramref name="h"/>'s TIMB chunk, 0 without one.</summary>
        int TimbCount(int h)
        {
            SeqState s = seq[h];
            return s.X.TimbAt < 0 || s.X.TimbSize < 2 ? 0 : data[s.X.TimbAt] | data[s.X.TimbAt + 1] << 8;
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_release")]
        [NotOriginal(NotOriginalKind.Addition, "a song still playing is stopped before it is released; the original defers the release to the song's end, and the game releases only stopped or finished songs")]
        public void ReleaseGroup()
        {
            for (int h = 0; h < Sequences; h++)
            {
                if (!seq[h].Registered) continue;
                Stop(h);
                seq[h].Registered = false;
            }
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_stop")]
        public void Stop(int song)
        {
            if (!Valid(song) || seq[song].Status != SequenceStatus.Playing) return;
            SeqState s = seq[song];
            FlushNoteQueue(s);
            ResetSequence(s);
            s.Status = SequenceStatus.Stopped;
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_start")]
        public void Start(int song)
        {
            if (!Valid(song)) return;
            SeqState s = seq[song];
            if (s.Status == SequenceStatus.Playing) Stop(song);
            RewindSeq(s);
            s.Ptr = 0;
            s.Status = SequenceStatus.Playing; s.SeqStarted = true;
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_resume")]
        public void Resume(int song)
        {
            if (!Valid(song) || seq[song].Status != SequenceStatus.Stopped || !seq[song].SeqStarted) return;
            RestoreSequence(song);
            seq[song].Status = SequenceStatus.Playing;
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_status")]
        public SequenceStatus Status(int song) => Valid(song) ? seq[song].Status : SequenceStatus.Stopped;

        /// <inheritdoc/>
        /// <remarks>-1 for a song not loaded, as the driver answers for a handle not registered.</remarks>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_volume")]
        public int Volume(int song) => Valid(song) ? seq[song].VolPercent : -1;

        /// <inheritdoc/>
        /// <remarks>-1 for a song not loaded.</remarks>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_tempo")]
        public int Tempo(int song) => Valid(song) ? seq[song].TempoPercent : -1;

        /// <summary>Sets a ramp's target: at once when <paramref name="ms"/> is 0, else a step of 1 % every 10 · ms / delta units of 100 µs.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "set_ramp")]
        static void SetRamp(ref int percent, ref int target, ref uint accum, ref uint period, int value, int ms)
        {
            target = value;
            if (ms == 0) { percent = value; return; }
            int delta = target - percent;
            if (delta == 0) return;
            if (delta < 0) delta = -delta;
            period = unchecked(10u * (uint)ms) / (uint)delta;       // 100 µs units per step
            if (period == 0) period = 1;
            accum = 0;
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_set_tempo")]
        public void SetTempo(int song, int percent, int ms)
        {
            if (!Valid(song)) return;
            SeqState s = seq[song];
            SetRamp(ref s.TempoPercent, ref s.TempoTarget, ref s.TempoAccum, ref s.TempoPeriod, percent, ms);
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "pfa_seq_set_volume")]
        public void SetVolume(int song, int percent, int ms)
        {
            if (!Valid(song)) return;
            SeqState s = seq[song];
            SetRamp(ref s.VolPercent, ref s.VolTarget, ref s.VolAccum, ref s.VolPeriod, percent, ms);
            if (ms == 0) XmidiVolume(s);
        }
    }
}
