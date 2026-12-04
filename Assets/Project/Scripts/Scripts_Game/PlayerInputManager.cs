using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputManager : MonoBehaviour
{
    public static PlayerInputManager Instance { get; private set; }

    [Header("Input Action Asset")]
    [SerializeField] private PlayerInputActions inputActions;

    public Vector2 MoveInput { get; private set; }
    public Vector2 LookInput { get; private set; }
    public bool SprintPressed { get; private set; }
    public bool SprayAttackPressed { get; private set; }
    public bool SprayAttackHeld { get; private set; }
    public bool BroomAttackPressed { get; private set; }
    public bool LockOnHeld { get; private set; }
    public bool ThrowTomatoPressed { get; private set; }

    public float SwitchTargetInput { get; private set; }

    public bool InteractPressed { get; private set; }
    public bool InteractHeld { get; private set; }
    public bool ReloadPressed { get; private set; }
    public bool MashEscapePressed { get; private set; }
    public bool CrouchPressed { get; private set; }
    public bool SentinelCameraPressed { get; private set; }
    public bool ToggleCameraViewPressed { get; private set; }
    public bool CancelPressed { get; private set; }
    public bool PausePressed { get; private set; }
    public bool BroomLowActive { get; private set; }

    public bool IsLocked { get; set; } = false;

    public bool HasBroom { get; private set; } = true;
    public bool HasSpray { get; private set; } = true;

    [Header("Broom Hold Threshold")]
    [SerializeField] private float broomHoldThreshold = 0.7f;

    private float broomPressStartTime;
    private bool broomIsHeld;
    private bool wasInBroomLow = false;

    public void SetLoadout(bool broom, bool spray)
    {
        HasBroom = broom;
        HasSpray = spray;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        inputActions = new PlayerInputActions();
    }

    private void Update()
    {
        if (!HasBroom) return;

        // Balai bas (gachette maintenue) desactive le 2026-12-04, garde pour le late game.
        // Pour le remettre : decommenter ce bloc et le test de duree dans BroomAttack.canceled.
        // if (broomIsHeld && !BroomLowActive && Time.time - broomPressStartTime >= broomHoldThreshold)
        // {
        //     BroomLowActive = true;
        //     Debug.Log("BROOM LOW ACTIF");
        // }

        if (BroomLowActive && !inputActions.Player.BroomAttack.IsPressed())
        {
            BroomLowActive = false;
            wasInBroomLow = true;
        }
    }

    private void OnEnable()
    {
        inputActions.Player.Enable();

        inputActions.Player.Movement.performed += OnMovement;
        inputActions.Player.Movement.canceled += OnMovement;

        inputActions.Player.Look.performed += OnLook;
        inputActions.Player.Look.canceled += OnLook;

        inputActions.Player.Sprint.performed += ctx => SprintPressed = true;
        inputActions.Player.Sprint.canceled += ctx => SprintPressed = false;

        inputActions.Player.SprayAttack.performed += OnSprayAttack;
        inputActions.Player.SprayAttack.canceled += OnSprayAttack;

        inputActions.Player.BroomAttack.started += ctx =>
        {
            if (!HasBroom || IsLocked) return;
            broomIsHeld = true;
            broomPressStartTime = Time.time;
        };

        inputActions.Player.BroomAttack.canceled += ctx =>
        {
            if (!HasBroom) return;
            broomIsHeld = false;
            if (IsLocked) return;
            if (BroomLowActive || wasInBroomLow)
            {
                BroomLowActive = false;
                wasInBroomLow = false;
            }
            else
            {
                // Balai bas desactive : le coup part au relacher, quelle que soit la duree.
                // float duration = Time.time - broomPressStartTime;
                // if (duration < broomHoldThreshold)
                BroomAttackPressed = true;
            }
        };

        inputActions.Player.LockOn.performed += ctx => { if (!IsLocked) LockOnHeld = true; };
        inputActions.Player.LockOn.canceled += ctx => LockOnHeld = false;

        inputActions.Player.ThrowTomato.performed += ctx => { if (!IsLocked) ThrowTomatoPressed = true; };
        inputActions.Player.ThrowTomato.canceled += ctx => ThrowTomatoPressed = false;

        inputActions.Player.SwitchTarget.performed += ctx => SwitchTargetInput = ctx.ReadValue<float>();
        inputActions.Player.SwitchTarget.canceled += ctx => SwitchTargetInput = 0f;

        inputActions.Player.Interact.performed += OnInteract;
        inputActions.Player.Interact.canceled += OnInteract;

        inputActions.Player.Reload.performed += ctx => { if (!IsLocked) ReloadPressed = true; };
        inputActions.Player.Reload.canceled += ctx => ReloadPressed = false;

        inputActions.Player.MashEscape.performed += ctx => { if (!IsLocked) MashEscapePressed = true; };
        inputActions.Player.MashEscape.canceled += ctx => MashEscapePressed = false;

        inputActions.Player.Crouch.performed += ctx => { if (!IsLocked) CrouchPressed = true; };

        inputActions.Player.ToggleCameraView.performed += OnToggleCameraView;

        inputActions.Player.SentinelCamera.performed += ctx =>
        {
            Debug.Log("INPUT SENTINEL CAMERA PERFORMED!");
            SentinelCameraPressed = true;
        };
        inputActions.Player.SentinelCamera.canceled += ctx => SentinelCameraPressed = false;

        inputActions.Player.Pause.performed += OnPause;
        inputActions.Player.Cancel.performed += OnCancel;
    }

    private void OnDisable()
    {
        inputActions.Player.Movement.performed -= OnMovement;
        inputActions.Player.Movement.canceled -= OnMovement;

        inputActions.Player.Look.performed -= OnLook;
        inputActions.Player.Look.canceled -= OnLook;

        inputActions.Player.SprayAttack.performed -= OnSprayAttack;
        inputActions.Player.SprayAttack.canceled -= OnSprayAttack;

        inputActions.Player.Crouch.performed -= ctx => CrouchPressed = true;

        inputActions.Player.SentinelCamera.performed -= ctx => SentinelCameraPressed = true;
        inputActions.Player.SentinelCamera.canceled -= ctx => SentinelCameraPressed = false;

        inputActions.Player.ToggleCameraView.performed -= OnToggleCameraView;

        inputActions.Player.Pause.performed -= OnPause;
        inputActions.Player.Cancel.performed -= OnCancel;

        inputActions.Player.Disable();
    }

    private void OnCancel(InputAction.CallbackContext context)
    {
        if (context.performed)
            CancelPressed = true;
    }

    private void OnToggleCameraView(InputAction.CallbackContext context)
    {
        ToggleCameraViewPressed = true;
    }

    private void OnMovement(InputAction.CallbackContext context)
    {
        MoveInput = context.ReadValue<Vector2>();
    }

    private void OnLook(InputAction.CallbackContext context)
    {
        LookInput = context.ReadValue<Vector2>();
    }

    private void OnSprayAttack(InputAction.CallbackContext context)
    {
        if (!HasSpray) return;

        if (context.performed && !IsLocked)
            SprayAttackPressed = true;

        SprayAttackHeld = context.ReadValueAsButton() && !IsLocked;
    }

    private void OnPause(InputAction.CallbackContext context)
    {
        if (context.performed)
            PausePressed = true;
    }

    private void OnInteract(InputAction.CallbackContext context)
    {
        if (context.performed && !IsLocked)
            InteractPressed = true;

        InteractHeld = context.ReadValueAsButton() && !IsLocked;
    }

    public void ForceBroomLowOff()
    {
        BroomLowActive = false;
        broomIsHeld = false;
    }

    public void FlushInputs()
    {
        SprayAttackPressed = false;
        BroomAttackPressed = false;
        ThrowTomatoPressed = false;
        InteractPressed = false;
        ReloadPressed = false;
        MashEscapePressed = false;
        CrouchPressed = false;
        SentinelCameraPressed = false;
        ToggleCameraViewPressed = false;
        CancelPressed = false;
        PausePressed = false;
        SprintPressed = false;
        MoveInput = Vector2.zero;
    }

    private void LateUpdate()
    {
        SprayAttackPressed = false;
        BroomAttackPressed = false;
        ThrowTomatoPressed = false;
        InteractPressed = false;
        ReloadPressed = false;
        MashEscapePressed = false;
        CrouchPressed = false;
        SentinelCameraPressed = false;
        ToggleCameraViewPressed = false;
        CancelPressed = false;
        PausePressed = false;
        SprintPressed = false;
    }
}