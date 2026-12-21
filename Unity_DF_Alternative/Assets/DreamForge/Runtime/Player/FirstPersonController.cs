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
    /// First-person movement for walking a level. Keyboard: W/S or up/down forward and back, A/D or the
    /// left/right arrows strafe, keypad 7/9 turn (arrows strafing and keypad 9 turning are OBSERVED in the
    /// original), Shift to run; the keypad mirrors the play screen's arrow pad (7 turn left, 8 forward,
    /// 9 turn right, 4/6 turn around, 1/3 strafe, 2 back). Other code (the mouse zones) can
    /// drive it through <see cref="ExternalMove"/> and <see cref="ExternalTurn"/>. Mouse look, a player's option
    /// (settings.json, M for the running game; MouseControls decides when the pointer is locked): while the pointer is
    /// locked the mouse turns the party and tilts the view, which shifts the picture instead of tilting the camera
    /// (<see cref="Pitch"/>, Simulation.ViewShift). Gravity, no jumping.
    /// NOT FROM DATA: the keys; the original's key bindings aren't known.
    /// Uses the Input System directly; the project has the old Input Manager turned off.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] float moveSpeed = 4f;
        [SerializeField] float runMultiplier = 2f;
        [Tooltip("Mouse look: degrees per pixel of mouse movement (settings.json, presentation.lookSensitivity, sets it when a game starts).")]
        [SerializeField] float lookSensitivity = 0.12f;
        [SerializeField] float gravity = -20f;
        [Tooltip("Degrees per second when turning with the keys or the mouse zones.")]
        [SerializeField] float turnSpeed = 90f;

        /// <summary>Mouse look is on for this game. Off, the view doesn't tilt.</summary>
        public bool MouseLook { get; set; }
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
        /// <summary>Set by other code each frame: x strafe right, y forward (-1..1). Cleared after use.</summary>
        public Vector2 ExternalMove { get; set; }
        /// <summary>Set by other code each frame: turn right (+) or left (-), -1..1. Cleared after use.</summary>
        public float ExternalTurn { get; set; }
        /// <summary>Speed multiplier for <see cref="ExternalMove"/>.</summary>
        public float ExternalMoveScale { get; set; } = 1f;
        public float MoveSpeed { get => moveSpeed; set => moveSpeed = value; }
        public float TurnSpeed { get => turnSpeed; set => turnSpeed = value; }

        /// <summary>
        /// The game's simulation moves the party (World.SimulationHost): no keys, no walking, no gravity and no collision
        /// here; the host places the party and reads mouse look through <see cref="TakeLookTurn"/>.
        /// </summary>
        public bool Driven
        {
            get => driven;
            set { driven = value; if (cc != null) cc.enabled = !value; }
        }

        /// <summary>
        /// Driven: this frame's mouse look. Tilts the view as walking does and returns the turn in degrees (clockwise
        /// seen from above), 0 while the mouse doesn't turn (step mode), the pointer is free or input is off.
        /// </summary>
        public float TakeLookTurn()
        {
            var mouse = Mouse.current;
            if (!MouseLook) pitch = 0;
            if (!InputEnabled || !PointerLocked || mouse == null) return 0;
            Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
            float focalY = Eye != null ? Eye.projectionMatrix.m11 : 1f;
            pitch = (float)ViewShift.ClampPitch(pitch - d.y, focalY);
            return MouseTurns ? d.x : 0;
        }

        /// <summary>Driven: puts the feet at <paramref name="feet"/> facing <paramref name="yawDegrees"/>.</summary>
        public void Place(Vector3 feet, float yawDegrees) => transform.SetPositionAndRotation(feet, Quaternion.Euler(0, yawDegrees, 0));

        /// <summary>Turns on the spot by <paramref name="degrees"/> (clockwise seen from above).</summary>
        public void TurnBy(float degrees) => transform.Rotate(0, degrees, 0, Space.World);

        public Camera Eye { get; private set; }
        /// <summary>Set by the menu (MouseControls) while it is open.</summary>
        public bool MenuOpen { get; set; }
        /// <summary>Set by the character sheet (PartyPanel) while it is open.</summary>
        public bool SheetOpen { get; set; }
        /// <summary>
        /// Whether input moves, turns and tilts the party: not while the menu or the character sheet is open, nor while
        /// the eye is off (the view from above, Tab). Each holds its own flag, so closing one leaves the others' hold.
        /// </summary>
        public bool InputEnabled => !MenuOpen && !SheetOpen && (Eye == null || Eye.enabled);
        /// <summary>The controller touched a collider during a move (walls, doors, floor).</summary>
        public event System.Action<ControllerColliderHit> Hit;
        /// <summary>After every move, keyboard-driven or from <see cref="Move"/>.</summary>
        public event System.Action Moved;

        CharacterController cc;
        float pitch, verticalSpeed;
        bool driven;

        /// <summary>
        /// Sizes the capsule and puts the eye camera at <paramref name="eye"/> relative to the feet (up, and back for an
        /// eye behind the party; it turns with the party).
        /// </summary>
        public void Configure(float height, float radius, Vector3 eye)
        {
            cc = GetComponent<CharacterController>();
            cc.height = height;
            cc.radius = radius;
            cc.center = new Vector3(0, height / 2f, 0);   // transform sits at the feet
            cc.stepOffset = Mathf.Min(0.3f, height * 0.25f);
            cc.skinWidth = Mathf.Max(0.01f, radius * 0.1f);
            cc.enabled = !driven;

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

        /// <summary>Moves the feet to <paramref name="feet"/> without the controller resisting the jump.</summary>
        public void Teleport(Vector3 feet, float yawDegrees)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(feet, Quaternion.Euler(0, yawDegrees, 0));
            cc.enabled = !driven;
            verticalSpeed = 0;
        }

        void Update()
        {
            var kb = DreamForge.World.SystemKeys.EngineKeyboard;
            var mouse = Mouse.current;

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
            if (driven) return;   // the host reads mouse look (TakeLookTurn) and places the party
            if (!MouseLook) pitch = 0;
            if (InputEnabled && PointerLocked && mouse != null)
            {
                Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
                if (MouseTurns) transform.Rotate(0, d.x, 0, Space.World);
                float focalY = Eye != null ? Eye.projectionMatrix.m11 : 1f;   // the shift leaves m11 alone
                pitch = (float)ViewShift.ClampPitch(pitch - d.y, focalY);
            }

            Vector2 input = Vector2.zero;
            float turn = 0;
            if (InputEnabled && kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed || kb.numpad8Key.isPressed) input.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed || kb.numpad2Key.isPressed) input.y -= 1;
                // OBSERVED in the original (DOSBox): the left/right arrows strafe and keypad 7/9 turn
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed || kb.numpad3Key.isPressed) input.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed || kb.numpad1Key.isPressed) input.x -= 1;
                if (kb.numpad9Key.isPressed) turn += 1;
                if (kb.numpad7Key.isPressed) turn -= 1;
                if (kb.numpad4Key.wasPressedThisFrame) TurnBy(-180f);
                if (kb.numpad6Key.wasPressedThisFrame) TurnBy(180f);
            }
            float scale = 1f;
            if (InputEnabled && (ExternalMove != Vector2.zero || ExternalTurn != 0))
            {
                if (input == Vector2.zero) { input = ExternalMove; scale = ExternalMoveScale; }
                if (turn == 0) turn = ExternalTurn;
            }
            ExternalMove = Vector2.zero;
            ExternalTurn = 0;
            if (turn != 0) TurnBy(Mathf.Clamp(turn, -1f, 1f) * turnSpeed * Time.deltaTime);
            Vector3 move = transform.right * input.x + transform.forward * input.y;
            if (move.sqrMagnitude > 1) move.Normalize();
            float speed = moveSpeed * scale * (kb != null && kb.leftShiftKey.isPressed ? runMultiplier : 1f);

            verticalSpeed = cc.isGrounded ? -1f : verticalSpeed + gravity * Time.deltaTime;
            Move((move * speed + Vector3.up * verticalSpeed) * Time.deltaTime);
        }

        /// <summary>Moves with collision, exactly as walking does (also used to drive the player from code).</summary>
        public void Move(Vector3 delta)
        {
            cc.Move(delta);
            Moved?.Invoke();
        }

        void OnControllerColliderHit(ControllerColliderHit h) => Hit?.Invoke(h);
    }
}
