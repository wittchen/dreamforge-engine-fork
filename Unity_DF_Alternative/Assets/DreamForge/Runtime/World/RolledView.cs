// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Core;
using DreamForge.Player;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The 3D view rolling upwards out of its window (<see cref="SceneFrame.RolledUp"/>): the picture the eye shows as it
    /// begins, held still and moved up, black below it, under the game's frame and everything else drawn over the view.
    /// Without the frame it fills the window as the view does.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the original moves the rows on the shown page and hides the pointer meanwhile; here the held picture moves and the pointer stays")]
    public sealed class RolledView : MonoBehaviour
    {
        const float ViewRows = 256;

        LevelLoader loader;
        GameFrame frame;
        RenderTexture held;
        int rows;

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            frame = GetComponent<GameFrame>();
        }

        /// <summary>Shows the view <paramref name="rolledUp"/> rows higher; with the first call the picture is taken, with 0 it is let go.</summary>
        public void Show(int rolledUp)
        {
            rows = rolledUp;
            if (rows == 0) Release();
            else if (held == null) Take();
        }

        void Take()
        {
            var eye = loader.Player != null ? loader.Player.Eye : null;
            if (eye == null) return;
            held = new RenderTexture(Screen.width, Screen.height, 24) { hideFlags = HideFlags.DontSave };
            var target = eye.targetTexture;
            eye.targetTexture = held;
            eye.Render();
            eye.targetTexture = target;
        }

        void Release()
        {
            if (held == null) return;
            held.Release();
            Destroy(held);
            held = null;
        }

        void OnGUI()
        {
            if (held == null || Event.current.type != EventType.Repaint || !loader.Player.Eye.enabled) return;
            GUI.depth = 20;   // over the 3D view, under the game frame
            var view = frame != null && frame.Showing ? GameFrame.ToGui(GameFrame.Viewport) : new Rect(0, 0, Screen.width, Screen.height);
            GUI.BeginClip(view);
            var colour = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, view.width, view.height), Texture2D.whiteTexture);
            GUI.color = colour;
            GUI.DrawTexture(new Rect(-view.x, -view.y - view.height * rows / ViewRows, Screen.width, Screen.height), held, ScaleMode.StretchToFill, false);
            GUI.EndClip();
        }

        void OnDestroy() => Release();
    }
}
