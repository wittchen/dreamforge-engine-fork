// SPDX-License-Identifier: GPL-3.0-only
// The Steam module's switch, app id and start (Unity_DF_Alternative/Assets/DreamForge/Runtime/Steam/SteamLaunch.cs,
// compiled into this project; docs/data-setup.md, "Steam presence"). Steam and the native library are fakes here.
using System;
using System.Collections.Generic;
using DreamForge.Steam;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class SteamLaunchTests
    {
        const uint Dlc = 1904570, Collection = 1904560;

        /// <summary>An environment with only the given variables set.</summary>
        static Func<string, string> Env(params (string name, string value)[] vars)
        {
            var map = new Dictionary<string, string>();
            foreach (var (name, value) in vars) map[name] = value;
            return name => map.TryGetValue(name, out string v) ? v : null;
        }

        /// <summary>A Steam client that records what the module asks of it.</summary>
        sealed class FakeSteam
        {
            public bool Running = true;
            public Exception Throws;
            public string InitFails;
            public readonly List<string> Calls = new List<string>();
            public readonly List<string> Log = new List<string>();

            public SteamNative Native => new SteamNative
            {
                IsRunning = () => { Calls.Add("running?"); if (Throws != null) throw Throws; return Running; },
                SetAppId = id => Calls.Add("appid " + id),
                Init = () => { Calls.Add("init"); return InitFails; },
            };

            public bool Start(SteamPlan plan) => SteamLaunch.Start(plan, Native, Log.Add);
        }

        [Test]
        public void OnByDefaultWithTheGamesAppId()
        {
            var plan = SteamLaunch.Decide(Env(), Dlc, inEditor: false);
            Assert.That((plan.Skip, plan.AppId, plan.SetAppId), Is.EqualTo(((string)null, Dlc, true)));
        }

        [TestCase("0"), TestCase("false"), TestCase("Off"), TestCase(" no ")]
        public void SwitchedOffBeforeEverythingElse(string value)
        {
            var plan = SteamLaunch.Decide(Env((SteamLaunch.SwitchVariable, value), (SteamLaunch.AppIdVariable, "1904560")), Dlc, inEditor: false);
            Assert.That(plan.Skip, Does.Contain(SteamLaunch.SwitchVariable));
        }

        [Test]
        public void AnyOtherSwitchValueLeavesItOn()
        {
            Assert.That(SteamLaunch.Decide(Env((SteamLaunch.SwitchVariable, "1")), Dlc, inEditor: false).Skip, Is.Null);
        }

        [Test]
        public void AppIdVariableReplacesTheGamesOwn()
        {
            var plan = SteamLaunch.Decide(Env((SteamLaunch.AppIdVariable, "1904560"), (SteamLaunch.SteamAppIdVariable, "480")), Dlc, inEditor: false);
            Assert.That((plan.AppId, plan.SetAppId), Is.EqualTo((Collection, true)));
            var noProfile = SteamLaunch.Decide(Env((SteamLaunch.AppIdVariable, "1904560")), null, inEditor: true);
            Assert.That((noProfile.Skip, noProfile.AppId), Is.EqualTo(((string)null, Collection)), "works for a game without an app id too");
        }

        [TestCase("abc"), TestCase("-5"), TestCase("0"), TestCase("1904560x")]
        public void BadAppIdVariableShowsNothing(string value)
        {
            var plan = SteamLaunch.Decide(Env((SteamLaunch.AppIdVariable, value)), Dlc, inEditor: false);
            Assert.That(plan.Skip, Does.Contain(SteamLaunch.AppIdVariable), "a typo must not fall back to another app");
        }

        [Test]
        public void SteamsOwnAppIdStaysInAPlayerStartedBySteam()
        {
            var player = SteamLaunch.Decide(Env((SteamLaunch.SteamAppIdVariable, "1904560")), Dlc, inEditor: false);
            Assert.That((player.AppId, player.SetAppId), Is.EqualTo((Collection, false)));
            var editor = SteamLaunch.Decide(Env((SteamLaunch.SwitchVariable, "1"), (SteamLaunch.SteamAppIdVariable, "1904560")), Dlc, inEditor: true);
            Assert.That((editor.AppId, editor.SetAppId), Is.EqualTo((Dlc, true)), "in the editor the variable is left from an earlier Play");
        }

        [Test]
        public void OffInTheEditorUnlessAskedFor()
        {
            Assert.That(SteamLaunch.Decide(Env(), Dlc, inEditor: true).Skip, Is.Not.Null, "a development run shows nothing in Steam");
            Assert.That(SteamLaunch.Decide(Env((SteamLaunch.SwitchVariable, "1")), Dlc, inEditor: true).AppId, Is.EqualTo(Dlc));
            Assert.That(SteamLaunch.Decide(Env((SteamLaunch.AppIdVariable, "1904560")), Dlc, inEditor: true).AppId, Is.EqualTo(Collection));
        }

        [Test]
        public void GameWithoutAppIdShowsNothing()
        {
            Assert.That(SteamLaunch.Decide(Env(), null, inEditor: false).Skip, Is.Not.Null);
        }

        /// <summary>Smoke test: without Steam the engine side carries on, with one log line and no further native call.</summary>
        [Test]
        public void StartsNormallyWithoutSteam()
        {
            var steam = new FakeSteam { Running = false };
            Assert.That(steam.Start(SteamLaunch.Decide(Env(), Dlc, inEditor: false)), Is.False);
            Assert.That(steam.Calls, Is.EqualTo(new[] { "running?" }));
            Assert.That(steam.Log, Has.Count.EqualTo(1).And.One.Contains("not running"));
        }

        [Test]
        public void MissingNativeLibraryIsOneLogLine()
        {
            var steam = new FakeSteam { Throws = new DllNotFoundException("steam_api") };
            Assert.That(() => steam.Start(SteamLaunch.Decide(Env(), Dlc, inEditor: false)), Throws.Nothing);
            Assert.That(steam.Log, Has.Count.EqualTo(1).And.One.Contains(nameof(DllNotFoundException)));
        }

        [Test]
        public void SwitchedOffMakesNoNativeCall()
        {
            var steam = new FakeSteam();
            Assert.That(steam.Start(SteamLaunch.Decide(Env((SteamLaunch.SwitchVariable, "0")), Dlc, inEditor: false)), Is.False);
            Assert.That(steam.Calls, Is.Empty);
            Assert.That(steam.Log, Has.Count.EqualTo(1));
        }

        [Test]
        public void HandsOverTheAppIdBeforeInit()
        {
            var steam = new FakeSteam();
            Assert.That(steam.Start(SteamLaunch.Decide(Env(), Dlc, inEditor: false)), Is.True);
            Assert.That(steam.Calls, Is.EqualTo(new[] { "running?", "appid " + Dlc, "init" }));

            var givenBySteam = new FakeSteam();
            givenBySteam.Start(SteamLaunch.Decide(Env((SteamLaunch.SteamAppIdVariable, "1904560")), Dlc, inEditor: false));
            Assert.That(givenBySteam.Calls, Is.EqualTo(new[] { "running?", "init" }), "Steam's own app id is not overwritten");
        }

        [Test]
        public void FailedInitIsOneLogLine()
        {
            var steam = new FakeSteam { InitFails = "k_ESteamAPIInitResult_FailedGeneric: not owned" };
            Assert.That(steam.Start(SteamLaunch.Decide(Env(), Dlc, inEditor: false)), Is.False);
            Assert.That(steam.Log, Has.Count.EqualTo(1).And.One.Contains("not owned"));
        }
    }
}
