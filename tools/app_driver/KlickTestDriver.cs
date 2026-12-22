// Template of a throwaway class that steers a player build without a mouse (tools/README.md, "Development helpers").
// Copy it to Unity_DF_Alternative/Assets/DreamForge/Runtime/Launcher/ before a test build and take it out again after it:
// it must never be committed there or be in a build that is passed on. Without DREAMFORGE_KLICKTEST it does nothing.
// Commands, one per line: play GAME | leave | dev | drive | pointer COL ROW | button MASK | shot FILE | state
//   play: a game as the list's Play button starts it; leave: what the grey menu's Quit calls; dev: the developer start,
//   past intro and title; drive: from now on pointer and button go to the game, not the mouse; shot: a picture to FILE.
using System;
using System.IO;
using DreamForge.Audio;
using DreamForge.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DreamForge.Launcher
{
    sealed class KlickTestDriver : MonoBehaviour
    {
        static string dir;
        int pid;
        bool drive;
        Vector2Int pointer = new Vector2Int(160, 132);
        int buttons;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Make()
        {
            dir = Environment.GetEnvironmentVariable("DREAMFORGE_KLICKTEST");
            if (string.IsNullOrEmpty(dir)) return;
            var go = new GameObject("Klicktest");
            DontDestroyOnLoad(go);
            go.AddComponent<KlickTestDriver>();
        }

        void Awake()
        {
            pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            Say("start " + string.Join(" ", Environment.GetCommandLineArgs()));
        }

        void Say(string line) => File.AppendAllText(Path.Combine(dir, "out-" + pid + ".txt"), DateTime.Now.ToString("HH:mm:ss.fff ") + line + "\n");

        void Update()
        {
            Application.targetFrameRate = 20;
            var host = FindAnyObjectByType<SimulationHost>();
            if (drive && host != null) { host.Pointer = pointer; host.Buttons = buttons; }
            string file = Path.Combine(dir, "cmd-" + pid + ".txt");
            if (!File.Exists(file)) return;
            string[] lines = File.ReadAllLines(file);
            File.Delete(file);
            foreach (string line in lines)
            {
                try { Run(line.Split(' '), host); }
                catch (Exception e) { Say("error " + line + ": " + e.GetType().Name + ": " + e.Message); }
            }
        }

        void Run(string[] w, SimulationHost host)
        {
            switch (w[0])
            {
                case "play": Say("play " + w[1]); GameStart.BeginFromList(w[1]); break;
                case "leave": Say("leave"); GameStart.Leave(0); break;
                case "dev":
                    var loader = FindAnyObjectByType<LevelLoader>();
                    bool ok = loader.StartSimulation(loader.GetComponent<PartyPanel>().Save, false);
                    Say("dev start " + ok);
                    break;
                case "drive":
                    FindAnyObjectByType<MouseControls>().enabled = false;
                    drive = true;
                    Say("drive");
                    break;
                case "pointer": pointer = new Vector2Int(int.Parse(w[1]), int.Parse(w[2])); break;
                case "button": buttons = int.Parse(w[1]); break;
                case "shot": ScreenCapture.CaptureScreenshot(w[1]); Say("shot"); break;
                case "state":
                    var g = host != null ? host.State : null;
                    string game = g == null ? "no state" : "level " + g.Level + " page " + g.Screen.PageOpen + " menu " + g.MenuOpen
                        + " entry " + (g.Spells.Menu != null ? g.Input.PointerCol / g.Spells.Menu.EntryCols : -1);
                    Say("state scene " + SceneManager.GetActiveScene().name + " | key " + (GameStart.Key ?? "null") + " | list " + (FindAnyObjectByType<GameLauncher>() != null)
                        + " | " + game + " | sound " + (FindAnyObjectByType<SoundOutput>() != null) + " | cursor " + Cursor.lockState + " " + Cursor.visible
                        + " | focus " + Application.isFocused + " | window " + Screen.width + "x" + Screen.height + " at " + Screen.mainWindowPosition + " on " + Screen.mainWindowDisplayInfo.name);
                    break;
                default: Say("unknown " + w[0]); break;
            }
        }
    }
}
