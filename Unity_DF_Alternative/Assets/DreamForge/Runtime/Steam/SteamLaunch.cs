// SPDX-License-Identifier: GPL-3.0-only
// The Steam module's decisions without Unity and without Steamworks.NET, so dotnet/DreamForge.Tests can run them
// (docs/data-setup.md, "Steam presence"). SteamPresence.cs wires them to Unity and the native Steam library.
using System;
using System.Globalization;
using DreamForge.Core;

namespace DreamForge.Steam
{
    /// <summary>What the Steam module will do for this run: which app id it shows, or why it shows nothing.</summary>
    public sealed class SteamPlan
    {
        /// <summary>The app Steam is to show; 0 when <see cref="Skip"/> is set.</summary>
        public uint AppId;
        /// <summary>
        /// True: the module hands <see cref="AppId"/> to Steam before the start. False: Steam started this process
        /// and already gave it its app id, which stays.
        /// </summary>
        public bool SetAppId;
        /// <summary>Why there is no Steam presence; null when there is one to start.</summary>
        public string Skip;

        public static SteamPlan Off(string why) => new SteamPlan { Skip = why };
    }

    /// <summary>The native steps, as delegates: Steamworks.NET in Unity, fakes in tests.</summary>
    public sealed class SteamNative
    {
        /// <summary>Is a Steam client running for this user (SteamAPI.IsSteamRunning)?</summary>
        public Func<bool> IsRunning;
        /// <summary>Hands the app id to Steam (environment variables, and steam_appid.txt in the editor).</summary>
        public Action<uint> SetAppId;
        /// <summary>Starts the Steam API (SteamAPI.InitEx); returns null on success, else the reason.</summary>
        public Func<string> Init;
    }

    /// <summary>The switch, the app id and the start of the Steam presence.</summary>
    [NotOriginal(NotOriginalKind.Addition, "Steam presence from Valve's Steamworks documentation; the original knows no Steam")]
    public static class SteamLaunch
    {
        /// <summary>
        /// "0" (or false, off, no) switches the Steam presence off. Without the variable it is on in a player and off in the
        /// editor, so development runs don't show up in Steam; any other value turns it on in the editor too.
        /// </summary>
        public const string SwitchVariable = "DREAMFORGE_STEAM";
        /// <summary>An app id that replaces the game's own, for trying out which id Steam shows.</summary>
        public const string AppIdVariable = "DREAMFORGE_STEAM_APPID";
        /// <summary>
        /// The app id Steam gives a process it starts, and the variables the module sets itself (used by Steamworks.NET's
        /// users and maintainer, issues #142 and #152; Valve's pages don't name them).
        /// </summary>
        public const string SteamAppIdVariable = "SteamAppId";
        public const string SteamGameIdVariable = "SteamGameId";

        static readonly string[] OffValues = { "0", "false", "off", "no" };

        /// <summary>
        /// Decides from the environment (<paramref name="env"/> reads one variable, null if unset) and the game's
        /// <paramref name="profileAppId"/>, in this order: switched off; <see cref="AppIdVariable"/>; an app id Steam
        /// gave this process (a player started by Steam, for example through launch options on Linux); the game's
        /// own. In the editor the presence is off unless <see cref="SwitchVariable"/> or <see cref="AppIdVariable"/> asks
        /// for it; Steam never starts the editor, and a <see cref="SteamAppIdVariable"/> there is left from an earlier
        /// Play in the same editor, so it is ignored.
        /// </summary>
        public static SteamPlan Decide(Func<string, string> env, uint? profileAppId, bool inEditor)
        {
            string on = env(SwitchVariable)?.Trim();
            if (!string.IsNullOrEmpty(on) && Array.Exists(OffValues, v => string.Equals(v, on, StringComparison.OrdinalIgnoreCase)))
                return SteamPlan.Off($"switched off ({SwitchVariable}={on})");

            string forced = env(AppIdVariable)?.Trim();
            if (!string.IsNullOrEmpty(forced))
                return TryAppId(forced, out uint id)
                    ? new SteamPlan { AppId = id, SetAppId = true }
                    : SteamPlan.Off($"{AppIdVariable}='{forced}' is not a Steam app id");

            if (inEditor && string.IsNullOrEmpty(on))
                return SteamPlan.Off($"off in the editor (set {SwitchVariable}=1 to try it)");

            if (!inEditor && TryAppId(env(SteamAppIdVariable), out uint fromSteam))
                return new SteamPlan { AppId = fromSteam, SetAppId = false };

            if (profileAppId is uint own && own > 0)
                return new SteamPlan { AppId = own, SetAppId = true };
            return SteamPlan.Off("this game has no Steam app id");
        }

        /// <summary>
        /// Starts the Steam presence by <paramref name="plan"/>. Writes exactly one line to <paramref name="log"/>,
        /// whatever happens, and never throws: without Steam, without the native library or without the game in
        /// the Steam library the engine carries on as if there were no Steam module. Never restarts through Steam
        /// (SteamAPI.RestartAppIfNecessary would start the original instead).
        /// </summary>
        public static bool Start(SteamPlan plan, SteamNative native, Action<string> log)
        {
            if (plan.Skip != null)
            {
                log("no Steam presence: " + plan.Skip);
                return false;
            }
            try
            {
                if (!native.IsRunning())
                {
                    log("no Steam presence: Steam is not running");
                    return false;
                }
                if (plan.SetAppId) native.SetAppId(plan.AppId);
                string failed = native.Init();
                if (failed != null)
                {
                    log($"no Steam presence for app {plan.AppId}: {failed}");
                    return false;
                }
                log($"Steam presence on for app {plan.AppId}" + (plan.SetAppId ? "" : " (given by Steam)"));
                return true;
            }
            catch (Exception e)
            {
                log($"no Steam presence: {e.GetType().Name}: {e.Message}");
                return false;
            }
        }

        static bool TryAppId(string text, out uint id)
        {
            id = 0;
            return text != null && uint.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
        }
    }
}
