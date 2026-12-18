using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MageTower.Input
{
    // Actions are defined in code so nothing depends on an .inputactions asset wired in the Inspector.
    //
    //   Move             WASD, arrows / left stick
    //   Look             mouse / right stick
    //   Jump             Space / South (A, Cross)
    //   Blink            Left Shift, right click / East (B, Circle), R1
    //   Shield (hold)    E / LT, L2
    //   Cast             left click / RT, R2
    //   Pick spell       1-4 / d-pad left and right
    //   Craft spell      Q / L1 (then 1-5 / d-pad / Y pick the components)
    //   Release cursor   Esc (click to recapture; it stays confined to the window)
    //   Options          Tab, F1 / Start
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerInputReader : MonoBehaviour, IPlayerInput, IShieldInput
    {
        [Tooltip("Lock and hide the cursor on start.")]
        [SerializeField] private bool lockCursorOnStart = true;

        private InputAction moveAction;
        private InputAction lookMouseAction;
        private InputAction lookStickAction;
        private InputAction jumpAction;
        private InputAction blinkAction;
        private InputAction shieldAction;
        private InputAction castAction;
        private InputAction spellSlotAction;
        private InputAction spellCycleAction;
        private InputAction craftAction;
        private InputAction componentPickAction;
        private InputAction unlockCursorAction;
        private InputAction relockCursorAction;
        private InputAction optionsMenuAction;

        private readonly HashSet<object> gameplayBlockers = new HashSet<object>();
        private readonly HashSet<object> cursorReleasers = new HashSet<object>();

        private float lastJumpPressedTime = float.NegativeInfinity;
        private float lastBlinkPressedTime = float.NegativeInfinity;
        private float lastCastPressedTime = float.NegativeInfinity;
        // The click that recaptures the cursor doesn't cast until it's released.
        private bool suppressMouseCast;
        private int pendingSpellSlot = -1;
        private int pendingSpellCycle;
        private float lastCraftPressedTime = float.NegativeInfinity;
        private int pendingComponentPick = -1;

        public Vector2 Move { get; private set; }

        // In pixels; don't multiply by deltaTime.
        public Vector2 LookMouseDelta { get; private set; }

        // -1..1; this one does get speed and deltaTime.
        public Vector2 LookStick { get; private set; }

        public bool JumpHeld => !IsGameplayBlocked && jumpAction != null && jumpAction.IsPressed();

        public bool ShieldHeld => !IsGameplayBlocked && shieldAction != null && shieldAction.IsPressed();

        // For burst spells. With the mouse it only counts while the cursor is locked, so the
        // click that recaptures the cursor doesn't fire.
        public bool CastHeld
        {
            get
            {
                if (IsGameplayBlocked || castAction == null || !castAction.IsPressed()) return false;
                InputControl control = castAction.activeControl;
                return control == null || !(control.device is Mouse) || IsMouseCaptured();
            }
        }

        public bool IsGameplayBlocked => gameplayBlockers.Count > 0;

        public event Action OptionsMenuPressed;

        private void Awake()
        {
            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<Gamepad>/leftStick");

            lookMouseAction = new InputAction("LookMouse", InputActionType.Value, "<Pointer>/delta");
            lookStickAction = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick");

            jumpAction = new InputAction("Jump", InputActionType.Button);
            jumpAction.AddBinding("<Keyboard>/space");
            jumpAction.AddBinding("<Gamepad>/buttonSouth");

            blinkAction = new InputAction("Blink", InputActionType.Button);
            blinkAction.AddBinding("<Keyboard>/leftShift");
            blinkAction.AddBinding("<Mouse>/rightButton");
            blinkAction.AddBinding("<Gamepad>/buttonEast");
            blinkAction.AddBinding("<Gamepad>/rightShoulder");

            shieldAction = new InputAction("Shield", InputActionType.Button);
            shieldAction.AddBinding("<Keyboard>/e");
            shieldAction.AddBinding("<Gamepad>/leftTrigger");

            castAction = new InputAction("Cast", InputActionType.Button);
            castAction.AddBinding("<Mouse>/leftButton");
            castAction.AddBinding("<Gamepad>/rightTrigger");

            spellSlotAction = new InputAction("SpellSlot", InputActionType.Button);
            spellSlotAction.AddBinding("<Keyboard>/1");
            spellSlotAction.AddBinding("<Keyboard>/2");
            spellSlotAction.AddBinding("<Keyboard>/3");
            spellSlotAction.AddBinding("<Keyboard>/4");
            spellSlotAction.AddBinding("<Keyboard>/5");

            spellCycleAction = new InputAction("SpellCycle", InputActionType.Value);
            spellCycleAction.AddCompositeBinding("1DAxis")
                .With("Negative", "<Gamepad>/dpad/left")
                .With("Positive", "<Gamepad>/dpad/right");

            craftAction = new InputAction("Craft", InputActionType.Button);
            craftAction.AddBinding("<Keyboard>/q");
            craftAction.AddBinding("<Gamepad>/leftShoulder");

            componentPickAction = new InputAction("ComponentPick", InputActionType.Button);
            componentPickAction.AddBinding("<Gamepad>/dpad/left");
            componentPickAction.AddBinding("<Gamepad>/dpad/up");
            componentPickAction.AddBinding("<Gamepad>/dpad/right");
            componentPickAction.AddBinding("<Gamepad>/dpad/down");
            componentPickAction.AddBinding("<Gamepad>/buttonNorth");

            unlockCursorAction = new InputAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");
            relockCursorAction = new InputAction("RelockCursor", InputActionType.Button, "<Mouse>/leftButton");

            optionsMenuAction = new InputAction("OptionsMenu", InputActionType.Button);
            optionsMenuAction.AddBinding("<Keyboard>/tab");
            optionsMenuAction.AddBinding("<Keyboard>/f1");
            optionsMenuAction.AddBinding("<Gamepad>/start");

            jumpAction.performed += _ => lastJumpPressedTime = Time.time;
            blinkAction.performed += _ => lastBlinkPressedTime = Time.time;
            castAction.performed += OnCastPerformed;
            castAction.canceled += _ => suppressMouseCast = false;
            spellSlotAction.performed += ctx =>
            {
                // A number key's control name is its digit ("1", "2"...).
                if (int.TryParse(ctx.control.name, out int number)) pendingSpellSlot = number - 1;
            };
            spellCycleAction.performed += ctx =>
            {
                float value = ctx.ReadValue<float>();
                if (value > 0.5f) pendingSpellCycle++;
                else if (value < -0.5f) pendingSpellCycle--;
            };
            craftAction.performed += _ => lastCraftPressedTime = Time.time;
            componentPickAction.performed += ctx => pendingComponentPick = ComponentPickIndex(ctx.control.name);
            unlockCursorAction.performed += _ => SetCursorLocked(false);
            relockCursorAction.performed += _ =>
            {
                if (cursorReleasers.Count > 0) return;
                if (Cursor.lockState != CursorLockMode.Locked) suppressMouseCast = true;
                SetCursorLocked(true);
            };
            optionsMenuAction.performed += _ => OptionsMenuPressed?.Invoke();
        }

        private void OnEnable()
        {
            moveAction.Enable();
            lookMouseAction.Enable();
            lookStickAction.Enable();
            jumpAction.Enable();
            blinkAction.Enable();
            shieldAction.Enable();
            castAction.Enable();
            spellSlotAction.Enable();
            spellCycleAction.Enable();
            craftAction.Enable();
            componentPickAction.Enable();
            unlockCursorAction.Enable();
            relockCursorAction.Enable();
            optionsMenuAction.Enable();
        }

        private void OnDisable()
        {
            moveAction.Disable();
            lookMouseAction.Disable();
            lookStickAction.Disable();
            jumpAction.Disable();
            blinkAction.Disable();
            shieldAction.Disable();
            castAction.Disable();
            spellSlotAction.Disable();
            spellCycleAction.Disable();
            craftAction.Disable();
            componentPickAction.Disable();
            unlockCursorAction.Disable();
            relockCursorAction.Disable();
            optionsMenuAction.Disable();
        }

        private void OnDestroy()
        {
            moveAction.Dispose();
            lookMouseAction.Dispose();
            lookStickAction.Dispose();
            jumpAction.Dispose();
            blinkAction.Dispose();
            shieldAction.Dispose();
            castAction.Dispose();
            spellSlotAction.Dispose();
            spellCycleAction.Dispose();
            craftAction.Dispose();
            componentPickAction.Dispose();
            unlockCursorAction.Dispose();
            relockCursorAction.Dispose();
            optionsMenuAction.Dispose();
        }

        private void Start()
        {
            if (lockCursorOnStart)
            {
                SetCursorLocked(true);
            }
        }

        private void Update()
        {
            if (IsGameplayBlocked)
            {
                Move = Vector2.zero;
                LookMouseDelta = Vector2.zero;
                LookStick = Vector2.zero;
                return;
            }

            Move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);

            // With the cursor free, the mouse doesn't turn the camera.
            LookMouseDelta = Cursor.lockState == CursorLockMode.Locked
                ? lookMouseAction.ReadValue<Vector2>()
                : Vector2.zero;
            LookStick = lookStickAction.ReadValue<Vector2>();
        }

        // true if pressed less than bufferTime ago. Consumes the press.
        public bool TryConsumeJump(float bufferTime)
        {
            if (IsGameplayBlocked) return false;
            if (Time.time - lastJumpPressedTime <= bufferTime)
            {
                lastJumpPressedTime = float.NegativeInfinity;
                return true;
            }
            return false;
        }

        public bool TryConsumeBlink(float bufferTime)
        {
            if (IsGameplayBlocked) return false;
            if (Time.time - lastBlinkPressedTime <= bufferTime)
            {
                lastBlinkPressedTime = float.NegativeInfinity;
                return true;
            }
            return false;
        }

        public bool TryConsumeCast(float bufferTime)
        {
            if (IsGameplayBlocked) return false;
            if (Time.time - lastCastPressedTime <= bufferTime)
            {
                lastCastPressedTime = float.NegativeInfinity;
                return true;
            }
            return false;
        }

        // Slot picked with 1-5, zero-based.
        public bool TryConsumeSpellSlot(out int slot)
        {
            slot = pendingSpellSlot;
            pendingSpellSlot = -1;
            return slot >= 0 && !IsGameplayBlocked;
        }

        // +1 next, -1 previous (d-pad).
        public int ConsumeSpellCycle()
        {
            int steps = pendingSpellCycle;
            pendingSpellCycle = 0;
            return IsGameplayBlocked ? 0 : steps;
        }

        public bool TryConsumeCraft(float bufferTime)
        {
            if (IsGameplayBlocked) return false;
            if (Time.time - lastCraftPressedTime <= bufferTime)
            {
                lastCraftPressedTime = float.NegativeInfinity;
                return true;
            }
            return false;
        }

        // d-pad left 0, up 1, right 2, down 3; Y / Triangle 4.
        public bool TryConsumeComponentPick(out int index)
        {
            index = pendingComponentPick;
            pendingComponentPick = -1;
            return index >= 0 && !IsGameplayBlocked;
        }

        private static int ComponentPickIndex(string controlName)
        {
            switch (controlName)
            {
                case "left": return 0;
                case "up": return 1;
                case "right": return 2;
                case "down": return 3;
                case "buttonNorth": return 4;
                default: return -1;
            }
        }

        private void OnCastPerformed(InputAction.CallbackContext context)
        {
            // The click that recaptures the cursor shouldn't cast a spell.
            if (context.control.device is Mouse && !IsMouseCaptured()) return;
            lastCastPressedTime = Time.time;
        }

        private bool IsMouseCaptured()
        {
            return Cursor.lockState == CursorLockMode.Locked && !suppressMouseCast;
        }

        // Each owner counts separately: control comes back once nobody is blocking it.
        public void SetGameplayBlocked(object owner, bool blocked)
        {
            if (blocked)
            {
                gameplayBlockers.Add(owner);
                // Don't fire a buffered jump on unblock.
                lastJumpPressedTime = float.NegativeInfinity;
                lastBlinkPressedTime = float.NegativeInfinity;
                lastCastPressedTime = float.NegativeInfinity;
                pendingSpellSlot = -1;
                pendingSpellCycle = 0;
                lastCraftPressedTime = float.NegativeInfinity;
                pendingComponentPick = -1;
            }
            else
            {
                gameplayBlockers.Remove(owner);
            }
        }

        // For menus. While anyone holds a request, clicking doesn't recapture the cursor.
        public void SetCursorReleased(object owner, bool released)
        {
            if (released)
            {
                cursorReleasers.Add(owner);
                SetCursorLocked(false);
            }
            else
            {
                cursorReleasers.Remove(owner);
                if (cursorReleasers.Count == 0) SetCursorLocked(true);
            }
        }

        private static void SetCursorLocked(bool locked)
        {
            // When released (Escape, menus) the cursor stays confined to the game window (Windows/Linux players).
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.Confined;
            Cursor.visible = !locked;
        }
    }
}
