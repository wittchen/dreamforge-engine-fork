// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
// DreamForge.Simulation has its own Keyboard and Mouse (the original's input); here they are the Input System's.
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;

namespace DreamForge.Player
{
    /// <summary>
    /// The party's camera and the pointer's lock. The game's simulation moves the party (World.SimulationHost): the host
    /// places it (<see cref="Place"/>); no keys, no gravity and no collision here. Mouse look, a player's option
    /// (settings.json, M for the running game; MouseControls decides when it looks around): while the pointer is
    /// locked the mouse turns the party (<see cref="TakeLookTurn"/>) and tilts the view, which shifts the picture instead of
    /// tilting the camera (<see cref="Pitch"/>, Simulation.ViewShift).
    /// Uses the Input System directly; the project has the old Input Manager turned off.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [Tooltip("Mouse look: degrees per pixel of mouse movement (settings.json, presentation.lookSensitivity, sets it when a game starts).")]
        [SerializeField] float lookSensitivity = 0.12f;

        /// <summary>Mouse look is on for this game. Off, the view doesn't tilt, also while the game has captured the mouse.</summary>
        public bool MouseLook
        {
            get => mouseLook;
            set { mouseLook = value; if (!value) pitch = 0; }
        }
        /// <summary>Set by MouseControls each frame: the pointer is locked, and the mouse turns and tilts.</summary>
        public bool PointerLocked { get; set; }
        /// <summary>False in step mode: the mouse only tilts; turning stays with the keys, the panel and the zones.</summary>
        public bool MouseTurns { get; set; } = true;
        public float LookSensitivity { get => lookSensitivity; set => lookSensitivity = value; }
        /// <summary>
        /// Mouse look's tilt in degrees, positive looking down; 0 without mouse look. The camera stays level:
        /// LevelLoader shifts the picture by it (Simulation.ViewShift), within the original's view.
        /// </summary>
        public float Pitch => pitch;

        /// <summary>
        /// This frame's mouse look: tilts the view and returns the turn in degrees (clockwise
        /// seen from above), 0 while the mouse doesn't turn (step mode), the pointer is free or input is off.
        /// </summary>
        public float TakeLookTurn()
        {
            var mouse = Mouse.current;
            if (!InputEnabled || !PointerLocked || mouse == null) return 0;
            Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
            float focalY = Eye != null ? Eye.projectionMatrix.m11 : 1f;
            pitch = (float)ViewShift.ClampPitch(pitch - d.y, focalY);
            return MouseTurns ? d.x : 0;
        }

        /// <summary>Puts the feet at <paramref name="feet"/> facing <paramref name="yawDegrees"/>.</summary>
        public void Place(Vector3 feet, float yawDegrees) => transform.SetPositionAndRotation(feet, Quaternion.Euler(0, yawDegrees, 0));

        public Camera Eye { get; private set; }
        /// <summary>Whether input turns and tilts the view and reaches the game: not while the eye is off (the view from above, Tab).</summary>
        public bool InputEnabled => Eye == null || Eye.enabled;

        CharacterController cc;
        float pitch;
        bool mouseLook;

        /// <summary>
        /// Sizes the capsule and puts the eye camera at <paramref name="eye"/> relative to the feet (up, and back for an
        /// eye behind the party; it turns with the party). The capsule never collides: it is the size
        /// LevelLoader.ClearOfBlockers looks for room with.
        /// </summary>
        public void Configure(float height, float radius, Vector3 eye)
        {
            cc = GetComponent<CharacterController>();
            cc.height = height;
            cc.radius = radius;
            cc.center = new Vector3(0, height / 2f, 0);   // transform sits at the feet
            cc.stepOffset = Mathf.Min(0.3f, height * 0.25f);
            cc.skinWidth = Mathf.Max(0.01f, radius * 0.1f);
            cc.enabled = false;

            if (Eye == null)
            {
                var go = new GameObject("Eye");
                go.transform.SetParent(transform, false);
                Eye = go.AddComponent<Camera>();
                Eye.tag = "MainCamera";
                Eye.nearClipPlane = 0.05f;
                go.AddComponent<AudioListener>();
            }
            Eye.transform.localPosition = eye;
        }

        void Update()
        {
            if (PointerLocked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
