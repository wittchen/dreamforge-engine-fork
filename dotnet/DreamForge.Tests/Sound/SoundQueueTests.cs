// SPDX-License-Identifier: GPL-3.0-only
// The sound effects' queue and switch (Simulation/Sound/SoundQueue; revenloft-re src/engine/audio/sfx.c). Expected values
// from revenloft-re's tests/engine/audio/t_snd.c with tests/expected/code2/snd.txt ("sfx_queue", "flush").
using System.Collections.Generic;
using System.Linq;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Sound
{
    public class SoundQueueTests
    {
        static List<GameEvent> Taken(GameState g)
        {
            var list = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list;
        }

        static string Slot(SoundRequest s) => $"{s.Sample}/{s.Priority}";

        /// <summary>
        /// snd "sfx_queue ch0/ch1 once/twice pA pB": request 100 + a at priority A, then 200 + b at priority B, in the same
        /// slot: the second replaces the first unless the first's number is smaller; the other slot stays empty. The volume
        /// comes with the request that stays (the template's v= bytes: 50, or 60 + b).
        /// </summary>
        [TestCase(0, 1, -1, "100/1", 50)]
        [TestCase(0, 5, -1, "101/5", 50)]
        [TestCase(0, 9, -1, "102/9", 50)]
        [TestCase(0, 1, 1, "200/1", 60)]
        [TestCase(0, 1, 5, "100/1", 50)]
        [TestCase(0, 1, 9, "100/1", 50)]
        [TestCase(0, 5, 1, "200/1", 60)]
        [TestCase(0, 5, 5, "201/5", 61)]
        [TestCase(0, 5, 9, "101/5", 50)]
        [TestCase(0, 9, 1, "200/1", 60)]
        [TestCase(0, 9, 5, "201/5", 61)]
        [TestCase(0, 9, 9, "202/9", 62)]
        [TestCase(1, 5, 5, "201/5", 61)]
        [TestCase(1, 1, 5, "100/1", 50)]
        [TestCase(1, 9, 1, "200/1", 60)]
        public void ARequestStaysUnlessTheNewOneHasTheSameOrASmallerNumber(int slot, int first, int second, string want, int volume)
        {
            int[] priorities = { 1, 5, 9 };
            var g = new GameState();
            SoundQueue.Queue(g, 100 + System.Array.IndexOf(priorities, first), 50, slot, first);
            if (second >= 0) SoundQueue.Queue(g, 200 + System.Array.IndexOf(priorities, second), 60 + System.Array.IndexOf(priorities, second), slot, second);
            Assert.That((Slot(g.Sound.Slots[slot]), g.Sound.Slots[slot].Volume), Is.EqualTo((want, volume)));
            Assert.That(g.Sound.Slots[1 - slot].Sample, Is.EqualTo(SoundState.None), "the other slot");
            Assert.That(Taken(g), Is.Empty, "queueing plays nothing");
        }

        /// <summary>
        /// snd "flush q0=… q1=…": both slots filled, the smaller number plays, slot 1 on a tie (the template's cases all end
        /// at slot 1; slot 0 winning is sfx.c:434's other branch); one slot filled, that one; none, nothing. The queue is
        /// empty afterwards; the sample goes with its slot's volume (B087).
        /// </summary>
        [TestCase(-1, -1, 3, 3, "")]
        [TestCase(-1, 11, 3, 3, "11@64")]
        [TestCase(12, -1, 3, 3, "12@32")]
        [TestCase(11, 12, 3, 3, "12@64")]
        [TestCase(11, 12, 4, 3, "12@64")]
        [TestCase(11, 12, 6, 5, "12@64")]
        [TestCase(11, 12, 3, 4, "11@32")]
        public void AFlushPlaysOneRequestAndEmptiesTheQueue(int first, int second, int firstPriority, int secondPriority, string want)
        {
            var g = new GameState();
            g.Sound.Slots[0] = new SoundRequest { Sample = first, Volume = 32, Priority = firstPriority };
            g.Sound.Slots[1] = new SoundRequest { Sample = second, Volume = 64, Priority = secondPriority };
            SoundQueue.Flush(g);
            var played = Taken(g).Where(e => e.Kind == GameEventKind.PlaySample).Select(e => $"{e.Sound.Sample}@{e.Sound.Volume}");
            Assert.That(string.Join(" ", played), Is.EqualTo(want));
            Assert.That((g.Sound.Slots[0].Sample, g.Sound.Slots[1].Sample), Is.EqualTo((SoundState.None, SoundState.None)), "both slots empty");
        }

        /// <summary>
        /// sfx.c: with the effects off a request is still queued (snd_sfx_queue asks only whether they run) and a flush
        /// empties the queue, but nothing plays; switching them off stops the sample that plays; on again, the next
        /// request plays from the effects' RES file.
        /// </summary>
        [Test]
        public void SwitchedOffTheQueueEmptiesWithoutASample()
        {
            var g = new GameState();
            SoundQueue.SetEnabled(g, false);
            Assert.That(Taken(g).Select(e => e.Kind), Is.EqualTo(new[] { GameEventKind.StopSample }), "off stops the sample");
            SoundQueue.Queue(g, 7, SoundQueue.FullVolume, 1, 1);
            Assert.That(g.Sound.Slots[1].Sample, Is.EqualTo(7), "queued while off");
            SoundQueue.Flush(g);
            Assert.That((Taken(g).Count, g.Sound.Slots[1].Sample), Is.EqualTo((0, SoundState.None)), "nothing played, the slot emptied");
            SoundQueue.SetEnabled(g, true);
            SoundQueue.Queue(g, 8, SoundQueue.FullVolume, 0, 1);
            SoundQueue.Flush(g);
            var e = Taken(g).Single();
            Assert.That((e.Kind, e.Sound.Sample, e.Sound.File, e.Sound.Volume), Is.EqualTo((GameEventKind.PlaySample, 8, SoundQueue.EffectsFile, 0xff)));
        }

        /// <summary>
        /// snd_sfx_is_playing on the simulation's clock: a sample plays from its start for its length in ticks (the game
        /// data's), a stop ends it at once; a sample of unknown length plays until it is stopped; with the effects off
        /// nothing plays, and a voice is a sample of RES10.
        /// </summary>
        [Test]
        public void ASamplePlaysForItsLengthOrUntilItIsStopped()
        {
            var g = new GameState();
            g.Sound.SampleTicks = (file, n) => file == SoundQueue.EffectsFile && n == 1 ? 5 : -1;
            g.Clock.Ticks = 100;
            SoundQueue.Play(g, 1);
            g.Clock.Ticks = 104;
            Assert.That(SoundQueue.IsPlaying(g), Is.True, "4 of its 5 ticks");
            g.Clock.Ticks = 105;
            Assert.That(SoundQueue.IsPlaying(g), Is.False, "its 5 ticks are over");
            SoundQueue.PlayVoice(g, 1);
            g.Clock.Ticks = 5000;
            Assert.That(SoundQueue.IsPlaying(g), Is.True, "RES10 entry 1 has no known length: it plays until stopped");
            SoundQueue.Stop(g);
            Assert.That(SoundQueue.IsPlaying(g), Is.False, "stopped");
            SoundQueue.Play(g, 1);
            SoundQueue.SetEnabled(g, false);
            Assert.That(SoundQueue.IsPlaying(g), Is.False, "switched off, it stops");
            SoundQueue.Play(g, 1);
            Assert.That(SoundQueue.IsPlaying(g), Is.False, "off, nothing plays");
            var played = Taken(g).Where(e => e.Kind == GameEventKind.PlaySample).Select(e => (e.Sound.Sample, e.Sound.File));
            Assert.That(played, Is.EqualTo(new[] { (1, SoundQueue.EffectsFile), (1, SoundQueue.VoicesFile), (1, SoundQueue.EffectsFile) }));
        }

        /// <summary>The sound output gets the seven sound commands and the beep (SimulationHost hands it exactly these); the older kinds go to the log only.</summary>
        [Test]
        public void TheSoundOutputTakesTheSoundCommandsAndTheBeep()
        {
            var commands = new[]
            {
                GameEventKind.PlaySample, GameEventKind.StopSample, GameEventKind.PlayMusic, GameEventKind.FadeOutMusic,
                GameEventKind.StopMusic, GameEventKind.SetMusicVolume, GameEventKind.SetMusicTempo, GameEventKind.Beep,
            };
            var taken = System.Enum.GetValues(typeof(GameEventKind)).Cast<GameEventKind>().Where(k => new GameEvent(k).IsSoundCommand);
            Assert.That(taken, Is.EquivalentTo(commands));
        }

        sealed class Bytes : IOptionsStore
        {
            public byte[] File;
            public byte[] Read() => File;
            public bool Write(byte[] bytes) => false;
        }

        /// <summary>options_load (menu.c:127-136): the sound byte of GAME.OPT switches the effects, off and on again.</summary>
        [TestCase(0, false)]
        [TestCase(1, true)]
        public void TheOptionsFileSwitchesTheEffects(int sound, bool enabled)
        {
            var g = new GameState();
            g.Sound.Enabled = !enabled;
            g.Options.Store = new Bytes { File = new byte[] { 3, 1, 1, 1, 1, 70, (byte)sound, 1, 9, 0, 1, 0, 0, 0 } };
            Assert.That(OptionsFile.Load(g), Is.True);
            Assert.That(g.Sound.Enabled, Is.EqualTo(enabled));
        }
    }
}
