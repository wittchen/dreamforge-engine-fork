// SPDX-License-Identifier: GPL-3.0-only
// Shows the original game as playing in Steam while the engine runs (issue #1, docs/data-setup.md, "Steam presence").
// The only code that uses Steamworks.NET; Presentation and the layers below know nothing of Steam.
using System;
using System.Globalization;
using System.IO;
using DreamForge.Core;
using DreamForge.World;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DreamForge.Steam
{
    [NotOriginal(NotOriginalKind.Addition, "Steam presence from Valve's Steamworks documentation; the original knows no Steam")]
    public sealed class SteamPresence : MonoBehaviour
    {
        /// <summary>Valve's file for the app id, read from the working folder (in the editor: the Unity project folder).</summary>
        const string AppIdFile = "steam_appid.txt";

        /// <summary>The object that keeps the Steam API running; null while there is no Steam presence.</summary>
        static SteamPresence running;

        // Statics survive Play in the editor when "Enter Play Mode" skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            running = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        /// <summary>
        /// When the game starts: after the first scene's Awake if that scene has a LevelLoader (Play in a game scene, or
        /// "-game" in a player); otherwise (the game list) after the first scene that has one, the game chosen there.
        /// Either way after the LevelLoader's Awake, so it has its game. Once per process: Steam reads the app id once.
        /// Scenes without a LevelLoader get no Steam presence and no log line.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (running != null || TryBegin()) return;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (TryBegin()) SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        /// <summary>Decides and starts the presence for the scene's LevelLoader; false when no scene has one yet.</summary>
        static bool TryBegin()
        {
            var loader = FindAnyObjectByType<LevelLoader>();
            if (loader == null) return false;
            uint? appId;
            try { appId = loader.Profile.SteamAppId; }
            catch (ArgumentException) { appId = null; }   // unknown game key; the loader reports it

            var plan = SteamLaunch.Decide(Environment.GetEnvironmentVariable, appId, Application.isEditor);
            if (!SteamLaunch.Start(plan, Native, line => Debug.Log("[Steam] " + line))) return true;

            var go = new GameObject("Steam presence");
            DontDestroyOnLoad(go);
            running = go.AddComponent<SteamPresence>();
            return true;
        }

        // Steamworks.NET's calls. SteamAPI.RestartAppIfNecessary is never called: it would start the original.
        static readonly SteamNative Native = new SteamNative
        {
            IsRunning = SteamAPI.IsSteamRunning,
            SetAppId = HandOverAppId,
            Init = () =>
            {
                ESteamAPIInitResult result = SteamAPI.InitEx(out string message);
                return result == ESteamAPIInitResult.k_ESteamAPIInitResult_OK ? null : $"{result}: {message}";
            },
        };

        /// <summary>
        /// Gives Steam the app id: the environment variables in every case; in the editor also steam_appid.txt in the
        /// project folder, because Steamworks.NET writes one with 480 (Valve's test app) there and Valve lets that
        /// file override what Steam provides. The file is in .gitignore and never goes into a build.
        /// </summary>
        static void HandOverAppId(uint appId)
        {
            string id = appId.ToString(CultureInfo.InvariantCulture);
            Environment.SetEnvironmentVariable(SteamLaunch.SteamAppIdVariable, id);
            Environment.SetEnvironmentVariable(SteamLaunch.SteamGameIdVariable, id);
            if (Application.isEditor)
                File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), AppIdFile), id);
        }

        void Update()
        {
            if (running == this) SteamAPI.RunCallbacks();
        }

        // Play stop in the editor calls both; a player calls OnApplicationQuit on quitting.
        void OnApplicationQuit() => Stop();
        void OnDestroy() => Stop();

        void Stop()
        {
            if (running != this) return;
            running = null;
            try
            {
                SteamAPI.Shutdown();
                Debug.Log("[Steam] Steam presence off");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Steam] shutting down: {e.GetType().Name}: {e.Message}");
            }
        }
    }
}
