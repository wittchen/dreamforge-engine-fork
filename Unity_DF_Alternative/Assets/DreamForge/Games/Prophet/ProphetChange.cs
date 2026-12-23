// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the other shape of the eighth people, which its members take and leave at will and leave in death. The
// addresses are the original program's (prophet-code2).
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetChange
    {
        /// <summary>The flag that says the other shape is on, which the bare hands (<see cref="ProphetCombat.WeaponHit"/>) and what is said ask for.</summary>
        public const int OtherShape = 0x38;
        /// <summary>The faces from the own one to the other shape's.</summary>
        const int OwnFace = 0x3a, OtherFace = 0x43;
        const int ChangeSound = 0x52, SoundTicks = 0x24, FaceTicks = 10;

        /// <summary>
        /// Member <paramref name="member"/> takes the other shape or, already in it, its own again: the portrait goes through
        /// the faces between, the flag says so at the end. Only the way into it is heard.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0003dc28")]
        internal static IEnumerable<Request> Turn(GameState g, int member)
        {
            var c = g.Party[member];
            bool back = c.Portrait == OtherFace;
            if (!back)
            {
                SoundQueue.Queue(g, g.WorldSoundBase + ChangeSound, SoundQueue.FullVolume, 0, 1);
                SoundQueue.Flush(g);
                yield return Request.Frame(SoundTicks);
            }
            for (int step = 0; step <= OtherFace - OwnFace; step++)
            {
                Ticks.FrameMark(g);
                c.Portrait = back ? OtherFace - step : OwnFace + step;
                yield return Request.Frame(FaceTicks);
            }
            if (back) g.ClearQuestFlag(OtherShape);
            else g.SetQuestFlag(OtherShape);
        }

        /// <summary>Who dies in the other shape lies there in its own.</summary>
        [PortedFrom("prophet-code2", "0x000219b0")]
        [OriginalBug("DF-E668", "death turned a member of the eighth people whatever its shape, so one who died in its own lay there in the other and still had it when it was raised",
                     "Thomas, 23.12.2026: only the other shape ends with death", "0x00021acd")]
        public static IEnumerable<Request> Dies(GameState g, int member)
        {
            var c = g.Party[member];
            if (c.Race == ProphetCombat.ShifterRace && c.Portrait == OtherFace) yield return Request.Call(Turn(g, member));
        }
    }
}
