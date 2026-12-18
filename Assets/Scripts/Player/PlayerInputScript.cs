using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputScript : MonoBehaviour
{
    [Header("Player Movement")]
    [SerializeField] float baseSpeed;
    [SerializeField] float sprintSpeed;
    [SerializeField] float sprintCooldown;
    [SerializeField] float maxStamina;

    [Header("Player Vision")]
    [SerializeField] float sensitivitySpeed;
    [SerializeField] float minLookValue;
    [SerializeField] float maxLookValue;

    [Header("Inventory UI Listener")]
    [SerializeField] private InventoryUI inventoryUI;

    // [Header("Camera Bob Movement")]
    // [SerializeField] private bool isCameraBobEnabled = true; 
    // [SerializeField, Range(0, 0.1f)] private float bobAmplitude = 0.015f; 
    // [SerializeField, Range(0, 30)] private float bobFrequency = 10.0f;
    
    private float movementSpeed;
    private float targetSpeed;
    public float drainRate = 10f;
    public float restoreRate = 10f;
    public float fatigueTimer = 0f;
    public float stamina;
    public float exponentialPenalty = 10f;
    bool isRunning;
    bool isFatigued;
    bool isMovementLocked;
    bool isMoving;
    Animator anim;

    public bool IsRunning => isRunning;
    public bool IsFatigued => isFatigued;
    public float StaminaNormalized => maxStamina > 0.01f ? Mathf.Clamp01(stamina / maxStamina) : 1f;

    public void ClearMovementState()
    {
        moveInput = Vector2.zero;
        isRunning = false;
        isMoving = false;
        targetSpeed = baseSpeed;
        movementSpeed = baseSpeed;
        if (rb != null)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            rb.angularVelocity = Vector3.zero;
        }
        if (anim != null)
        {
            anim.SetBool("isWalking", false);
        }
    }

    public void RestoreRescueCheckpoint(Vector3 position, float yaw, float checkpointStamina)
    {
        rotX = yaw;
        rotY = 0f;
        moveInput = Vector2.zero;
        stamina = Mathf.Clamp(checkpointStamina, 0f, maxStamina);
        isFatigued = false;
        isRunning = false;
        fatigueTimer = 0f;
        targetSpeed = baseSpeed;
        movementSpeed = baseSpeed;
        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        if (rb != null)
        {
            rb.position = position;
            rb.rotation = rotation;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        transform.SetPositionAndRotation(position, rotation);
        if (playerCam != null) playerCam.transform.localRotation = Quaternion.identity;
    }

    // private float cameraBobSpeed = 3.0f;
    // private Vector3 cameraBobStartPos;
    // private CharacterController playerController;

    private PlayerFlashlight flashlight;
    internal bool FlashlightEquipped => flashlight != null && flashlight.Equipped;
    internal bool FlashlightOn => flashlight != null && flashlight.IsOn;

    CinemachineCamera playerCam;
    // Transform playerCamTransform;
    // Transform cameraHolder;
    Rigidbody rb;
    Vector2 moveInput;
    float rotX;
    float rotY;

    private void Awake()
    {
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null && playerInput.actions != null)
        {
            playerInput.actions.Enable();
            var playerMap = playerInput.actions.FindActionMap("Player");
            if (playerMap != null)
            {
                if (!playerMap.enabled) playerMap.Enable();
                playerInput.currentActionMap = playerMap;
                playerInput.defaultActionMap = "Player";
            }
        }
    }

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        isMovementLocked = false;
        rotX = transform.eulerAngles.y;

        anim = GetComponent<Animator>();
        if (anim == null) anim = GetComponentInChildren<Animator>();

        if (baseSpeed <= 0.1f) baseSpeed = 3.5f;
        if (sprintSpeed <= 0.1f) sprintSpeed = 6.0f;
        if (maxStamina <= 0.1f) maxStamina = 100f;

        stamina = maxStamina;
        targetSpeed = baseSpeed;
        movementSpeed = baseSpeed;

        if (PlayerPrefs.HasKey("MouseSensitivity"))
        {
            float savedSensitivity = PlayerPrefs.GetFloat("MouseSensitivity", sensitivitySpeed);
            if (savedSensitivity > 0.05f)
            {
                sensitivitySpeed = savedSensitivity;
            }
        }

        rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        var col = GetComponent<Collider>();
        if (col != null)
        {
            var mat = new PhysicsMaterial("PlayerNoFriction")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            col.material = mat;
        }

        // Get Player camera and Camera Holder
        playerCam = GetComponentInChildren<CinemachineCamera>();
        // cameraHolder = this.transform.Find("cameraHolder").transform;

        // For Camera bob
        // playerController = GetComponent<CharacterController>();
        // playerCamTransform = playerCam.transform;
        // cameraBobStartPos = playerCamTransform.localPosition;

        if(playerCam != null)
        {
            var inventory = FindFirstObjectByType<GameDevelopmentProject.Quest.InventoryCompatibilityAdapter>();
            if (inventory != null && TryGetComponent(out PickUpController pickup))
            {
                flashlight = new PlayerFlashlight(playerCam.transform, pickup);
                FlashlightPickup.PlaceInLobby(inventory);
            }
            Debug.Log("Player camera mounted");
        } else
        {
            Debug.LogWarning("Player camera not found!");
        }
    }

    void LateUpdate()
    {
        if (isMovementLocked)
        {
            return;
        } else
        {
            HandlePlayerLook();
            flashlight?.UpdateBeam();
        }
    }

    private Vector2 GetCurrentMoveInput()
    {
        if (Keyboard.current != null)
        {
            float h = 0f;
            float v = 0f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) v += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) v -= 1f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) h -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) h += 1f;
            if (h != 0f || v != 0f)
            {
                return new Vector2(h, v);
            }
        }

        if (Gamepad.current != null)
        {
            Vector2 stick = Gamepad.current.leftStick.ReadValue();
            if (stick.sqrMagnitude > 0.01f)
            {
                return stick;
            }
        }

        moveInput = Vector2.zero;
        return Vector2.zero;
    }

    void FixedUpdate()
    {
        if (isMovementLocked || Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
        {
            ClearMovementState();
            return;
        }

        // Camera Bob Script
        // if(isCameraBobEnabled)
        // {
        //     ResetPosition();
        //     CheckMotion();
        //     playerCamTransform.LookAt(FocusTarget());
        // }

        if (rb != null)
        {
            rb.MoveRotation(Quaternion.Euler(0f, rotX, 0f));
            HandlePlayerMovement();
        }
    }

    void Update()
    {
        // Movement Script
        if (isMovementLocked || Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
        {
            if (anim != null) anim.SetBool("isWalking", false);
            return;
        }

        flashlight?.HandleInput();
        HandlePlayerSprint();

        Vector2 input = GetCurrentMoveInput();
        isMoving = input.sqrMagnitude > 0.01f;
        if (anim != null)
        {
            anim.SetBool("isWalking", isMoving);
        }
    }

    public void OnMove(InputValue value)
    {
        moveInput = value.Get<Vector2>();
    }

    // Camera Bob Script -- Unused for now
    // private Vector3 FootStepMotion()
    // {
    //     Vector3 pos = Vector3.zero;
    //     pos.y += Mathf.Sin(Time.time * bobFrequency) * bobAmplitude * Time.deltaTime;
    //     pos.x += Mathf.Cos(Time.time * bobFrequency / 2) * bobAmplitude * 2 * Time.deltaTime;
    //     return pos;
    // }

    // private void PlayMotion(Vector3 motion)
    // {
    //     playerCamTransform.localPosition += motion;
    // }

    // private void CheckMotion()
    // {
    //     float speed = new Vector3(playerController.velocity.x, 0, playerController.velocity.z).magnitude;

    //     if(speed < cameraBobSpeed) return;
    //     if(!playerController.isGrounded) return;

    //     PlayMotion(FootStepMotion());
    // }
    
    // private void ResetPosition()
    // {
    //     if(playerCamTransform.localPosition == cameraBobStartPos) return;
    //     playerCamTransform.localPosition = Vector3.Lerp(playerCamTransform.localPosition, cameraBobStartPos, 1 * Time.deltaTime);
    // }

    // private Vector3 FocusTarget()
    // {
    //     Vector3 pos = new Vector3(transform.position.x, transform.position.y + playerCamTransform.localPosition.y, transform.position.z);
    //     pos += cameraHolder.forward * 15.0f;
    //     return pos;
    // }

    private void HandlePlayerSprint()
    {
         // Sprint Logic
        bool isShiftPressed = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

        if(isFatigued)
        {
            fatigueTimer += Time.deltaTime;
            if(fatigueTimer >= sprintCooldown)
            {
                isFatigued = false;
                fatigueTimer = 0f;
            }
        }

        bool canSprint = isShiftPressed && stamina > 0f && !isFatigued;

        if(canSprint)
        {
            isRunning = true;
            targetSpeed = sprintSpeed;

            exponentialPenalty += Time.deltaTime * 1f;
            stamina -= Time.deltaTime * drainRate * exponentialPenalty;

            if(stamina <= 0f)
            {
                stamina = 0f;
                isFatigued = true;
                isRunning = false;
            }
        }
        else
        {
            isRunning = false;
            targetSpeed = baseSpeed;

            exponentialPenalty = Mathf.Max(1f, exponentialPenalty - (Time.deltaTime * 1f));

            if(!isFatigued)
            {
                stamina = Mathf.Min(maxStamina, stamina + (Time.deltaTime * restoreRate));
            }
        }

        movementSpeed = Mathf.MoveTowards(movementSpeed, targetSpeed, 10f * Time.deltaTime);
    }

    private void HandlePlayerMovement()
    {
        Vector2 input = GetCurrentMoveInput();
        float h = input.x;
        float v = input.y;
        Vector3 moveDir = (transform.forward * v + transform.right * h);
        if (moveDir.sqrMagnitude > 1f)
        {
            moveDir.Normalize();
        }

        Vector3 targetVel = moveDir * movementSpeed;
        rb.linearVelocity = new Vector3(targetVel.x, rb.linearVelocity.y, targetVel.z);

        // // // Fallback movement only if no Rigidbody is present
        // // if (rb == null)
        // // {
        // Vector2 input = GetCurrentMoveInput();
        // float h = input.x;
        // float v = input.y;
        // this.transform.Translate(new Vector3(h, 0, v) * Time.deltaTime * movementSpeed);
        // // }
    }

    internal void FaceScanner(Vector3 forward)
    {
        if (rb == null || forward.sqrMagnitude < 0.001f) return;
        var heading = Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(forward), 180f * Time.fixedDeltaTime);
        rotX = heading.eulerAngles.y;
        rb.MoveRotation(heading);
    }

    private void HandlePlayerLook()
    {
        if (Mouse.current == null || playerCam == null || Cursor.lockState != CursorLockMode.Locked || Cursor.visible) return;

        // Potentially screwing up the movement if Controller connected - Only Mouse.current is expected
        rotX += Mouse.current.delta.x.ReadValue() * 0.05f * sensitivitySpeed;
        if (rb == null)
        {
            this.transform.rotation = Quaternion.Euler(0, rotX, 0);
        }

        rotY += Mouse.current.delta.y.ReadValue() * 0.05f * sensitivitySpeed;
        rotY = Mathf.Clamp(rotY, minLookValue, maxLookValue);
        playerCam.transform.localRotation = Quaternion.Euler(-rotY, 0, 0);
    }

    private void OnEnable()
    {
        flashlight?.SetVisible(true);
        if (inventoryUI == null)
        {
            inventoryUI = FindFirstObjectByType<InventoryUI>();
        }

        if (inventoryUI != null)
        {
            inventoryUI.OnInventoryClosed += HandleInventoryClosed;
            inventoryUI.OnInventoryOpened += HandleInventoryOpened;
        }
    }

    private void OnDisable()
    {
        flashlight?.SetVisible(false);
        ClearMovementState();

        if (inventoryUI != null)
        {
            inventoryUI.OnInventoryClosed -= HandleInventoryClosed;
            inventoryUI.OnInventoryOpened -= HandleInventoryOpened;
        }
    }

    private void HandleInventoryOpened()
    {
        ClearMovementState();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        isMovementLocked = true;
    }

    private void HandleInventoryClosed()
    {
        ClearMovementState();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        isMovementLocked = false;
    }
}
