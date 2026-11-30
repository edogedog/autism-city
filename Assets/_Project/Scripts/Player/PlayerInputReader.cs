using UnityEngine;
using UnityEngine.InputSystem;

namespace SundownCounty.Player
{
    /// <summary>
    /// Single place that reads raw devices (Input System) and exposes gameplay intents.
    /// Keyboard/mouse + gamepad. Other systems never touch devices directly, so input can be
    /// disabled centrally (e.g. during cinematics) via <see cref="InputEnabled"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        public static bool InputEnabled = true;

        [Range(0.01f, 1f)] public float mouseSensitivity = 0.12f;
        public float gamepadLookSpeed = 160f;

        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }      // degrees this frame
        public float Zoom { get; private set; }
        public bool Sprint { get; private set; }
        public bool Walk { get; private set; }
        public bool Aim { get; private set; }
        public bool Handbrake { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool CrouchPressed { get; private set; }
        public bool InteractPressed { get; private set; }
        public bool VehiclePressed { get; private set; }
        public bool RecenterPressed { get; private set; }
        public bool WidePressed { get; private set; }
        public bool LightsPressed { get; private set; }
        public bool TimeSkipHeld { get; private set; }
        public bool AttackPressed { get; private set; }
        public bool AttackHeld { get; private set; }
        public bool ReloadPressed { get; private set; }
        public bool NextWeaponPressed { get; private set; }
        /// <summary>-1 = none this frame, 0 = fists, 1..4 = weapon slots.</summary>
        public int SlotPressed { get; private set; } = -1;

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            if (!InputEnabled)
            {
                Move = Look = Vector2.zero; Zoom = 0;
                Sprint = Walk = Aim = Handbrake = JumpPressed = CrouchPressed = InteractPressed =
                    VehiclePressed = RecenterPressed = WidePressed = LightsPressed = TimeSkipHeld = AttackPressed = AttackHeld = ReloadPressed = NextWeaponPressed = false;
                SlotPressed = -1;
                return;
            }

            Vector2 move = Vector2.zero, look = Vector2.zero;
            float zoom = 0;
            bool sprint = false, walk = false, aim = false, hb = false, jump = false, crouch = false,
                 interact = false, veh = false, rec = false, wide = false, lights = false, skip = false, attack = false,
                 attackHeld = false, reload = false, nextW = false;
            int slot = -1;

            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1;
                if (kb.sKey.isPressed) move.y -= 1;
                if (kb.dKey.isPressed) move.x += 1;
                if (kb.aKey.isPressed) move.x -= 1;
                sprint |= kb.leftShiftKey.isPressed;
                walk |= kb.leftAltKey.isPressed;
                hb |= kb.spaceKey.isPressed;
                jump |= kb.spaceKey.wasPressedThisFrame;
                crouch |= kb.leftCtrlKey.wasPressedThisFrame;
                interact |= kb.eKey.wasPressedThisFrame;
                veh |= kb.fKey.wasPressedThisFrame;
                rec |= kb.cKey.wasPressedThisFrame;
                wide |= kb.vKey.wasPressedThisFrame;
                lights |= kb.lKey.wasPressedThisFrame;
                skip |= kb.tKey.isPressed;
                reload |= kb.rKey.wasPressedThisFrame;
                nextW |= kb.qKey.wasPressedThisFrame;
                if (kb.digit1Key.wasPressedThisFrame) slot = 1;
                if (kb.digit2Key.wasPressedThisFrame) slot = 2;
                if (kb.digit3Key.wasPressedThisFrame) slot = 3;
                if (kb.digit4Key.wasPressedThisFrame) slot = 4;
                if (kb.digit0Key.wasPressedThisFrame || kb.backquoteKey.wasPressedThisFrame) slot = 0;
            }
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                look += mouse.delta.ReadValue() * mouseSensitivity;
                aim |= mouse.rightButton.isPressed;
                zoom += mouse.scroll.ReadValue().y;
                attack |= mouse.leftButton.wasPressedThisFrame;
                attackHeld |= mouse.leftButton.isPressed;
            }
            if (pad != null)
            {
                move += pad.leftStick.ReadValue();
                look += pad.rightStick.ReadValue() * gamepadLookSpeed * Time.deltaTime;
                sprint |= pad.leftStickButton.isPressed || pad.buttonEast.isPressed;
                aim |= pad.leftTrigger.isPressed;
                hb |= pad.buttonSouth.isPressed;
                jump |= pad.buttonSouth.wasPressedThisFrame;
                crouch |= pad.rightStickButton.wasPressedThisFrame;
                interact |= pad.dpad.right.wasPressedThisFrame;
                veh |= pad.buttonNorth.wasPressedThisFrame;
                rec |= pad.dpad.down.wasPressedThisFrame;
                wide |= pad.selectButton.wasPressedThisFrame;
                attack |= pad.rightTrigger.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame;
                attackHeld |= pad.rightTrigger.isPressed || pad.buttonWest.isPressed;
                reload |= pad.dpad.left.wasPressedThisFrame;
                nextW |= pad.rightShoulder.wasPressedThisFrame;
            }

            Move = Vector2.ClampMagnitude(move, 1f);
            Look = look;
            Zoom = zoom;
            Sprint = sprint; Walk = walk; Aim = aim; Handbrake = hb;
            JumpPressed = jump; CrouchPressed = crouch; InteractPressed = interact; VehiclePressed = veh;
            RecenterPressed = rec; WidePressed = wide; LightsPressed = lights; TimeSkipHeld = skip; AttackPressed = attack;
            AttackHeld = attackHeld; ReloadPressed = reload; NextWeaponPressed = nextW; SlotPressed = slot;

            // Cursor: click to capture, Escape to release (pause menu comes in the UI phase).
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
        }

        void Start() { Cursor.lockState = CursorLockMode.Locked; }
    }
}
