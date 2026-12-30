using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : NetworkBehaviour
{
    [SerializeField] private Transform viewTransform;
    [SerializeField] private LayerMask wallRunMask = ~0;

    [SerializeField, Min(0)] private float walkSpeed = 8;
    [SerializeField, Min(0)] private float sprintSpeed = 12;
    [SerializeField, Min(0)] private float groundAcceleration = 55;
    [SerializeField, Min(0)] private float groundFriction = 8;
    [SerializeField, Min(0)] private float airAcceleration = 18;
    [SerializeField, Min(0)] private float airWishSpeed = 8;
    [SerializeField, Min(0)] private float gravity = 30;
    [SerializeField, Min(0)] private float jumpHeight = 1.8f;
    [SerializeField, Min(0)] private float jumpBufferTime = 0.14f;
    [SerializeField, Min(0)] private float coyoteTime = 0.12f;

    [SerializeField, Min(0)] private float slideStartSpeed = 6.5f;
    [SerializeField, Min(0)] private float slideMaxSpeed = 9;
    [SerializeField, Min(0)] private float slideDuration = 1.1f;
    [SerializeField, Min(0)] private float slideFriction = 4;
    [SerializeField, Min(0)] private float slideAcceleration = 5;
    [SerializeField, Min(0.1f)] private float crouchHeight = 1.5f;
    [SerializeField, Min(0.1f)] private float slideHeight = 1.15f;
    [SerializeField, Min(0)] private float crouchTransitionSpeed = 5;

    [SerializeField] private bool allowWallRun = true;
    [SerializeField, Min(0)] private float wallCheckDistance = 0.65f;
    [SerializeField, Min(0)] private float wallRunSpeed = 11;
    [SerializeField, Min(0)] private float wallRunAcceleration = 30;
    [SerializeField, Min(0)] private float wallRunGravity = 0.22f;
    [SerializeField, Min(0)] private float wallRunMaxFallSpeed = 2.5f;
    [SerializeField, Min(0)] private float wallJumpPush = 7;

    [SerializeField, Min(0)] private float mouseSensitivity = 0.08f;
    [SerializeField, Min(0)] private float gamepadLookSpeed = 180;
    [SerializeField, Range(1, 89)] private float maxLookAngle = 85;
    [SerializeField] private bool lockCursorOnEnable = true;

    [SerializeField, Min(0)] private float sprintFovBoost = 10;
    [SerializeField, Min(0)] private float fovResponse = 5;
    [SerializeField, Min(0)] private float headBobHeight = 0.045f;
    [SerializeField, Min(0)] private float headBobSide = 0.025f;
    [SerializeField, Min(0)] private float headBobFrequency = 8;
    [SerializeField, Min(0)] private float maximumLeanAngle = 4;
    [SerializeField, Min(0)] private float slideLeanAngle = 3;
    [SerializeField, Min(0)] private float turnLeanAngle = 2.5f;
    [SerializeField, Min(1)] private float turnLeanLookSpeed = 220;
    [SerializeField, Min(0)] private float landingDipAmount = 0.12f;
    [SerializeField, Min(0)] private float landingRecoverySpeed = 1.8f;

    [Header("Networking")]
    [SerializeField] private bool networkingEnabled = false;
    [SerializeField] private string gameSceneName = "Game";
    [SerializeField] private GameObject playerModel;
    public static PlayerMovement LocalInstance;

    private CharacterController controller;
    private Camera viewCamera;
    private float baseCameraFov;
    private float bobPhase;
    private float landingDip;
    private Vector3 horizontalVelocity;
    private float verticalVelocity;
    private float standingHeight;
    private Vector3 standingCenter;
    private float jumpBufferTimer;
    private float coyoteTimer;
    private float slideTimer;
    private float pitch;
    private Vector3 standingViewLocalPosition;
    private bool isSliding;
    private bool isWallRunning;
    private Vector3 wallNormal;
    private readonly Collider[] clearanceHits = new Collider[16];

    public bool IsGrounded => controller != null && controller.isGrounded;
    public bool IsSliding => isSliding;
    public bool IsWallRunning => isWallRunning;
    public float HorizontalSpeed => horizontalVelocity.magnitude;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        standingHeight = Mathf.Max(controller.height, controller.radius * 2);
        standingCenter = controller.center;

        if (viewTransform == null && Camera.main != null)
        {
            viewTransform = Camera.main.transform;
        }

        if (viewTransform != null)
        {
            pitch = viewTransform.localEulerAngles.x;
            if (pitch > 180)
            {
                pitch -= 360;
            }

            viewCamera = viewTransform.GetComponent<Camera>();
            if (viewCamera != null)
            {
                baseCameraFov = viewCamera.fieldOfView;
            }

            if (viewTransform.IsChildOf(transform))
            {
                standingViewLocalPosition = viewTransform.localPosition;
            }
        }
    }

    private void Start()
    {
        if (networkingEnabled)
        {
            playerModel.SetActive(false);
            viewCamera.gameObject.SetActive(false);

            if (isOwned)
            {
                LocalInstance = this;
            }
        }
    }

    private void OnEnable()
    {
        if (!networkingEnabled && lockCursorOnEnable)
        {
            SetCursorLocked(true);
        }
    }

    private void OnDisable()
    {
        SetCursorLocked(false);
    }

    // Networking stuff
    private void Update()
    {
        if (networkingEnabled)
        {
            if (SceneManager.GetActiveScene().name == gameSceneName)
            {
                if (playerModel.activeSelf == false)
                {
                    SetPlayerPositionToSpawn();
                    playerModel.SetActive(true);

                    if (isOwned)
                    {
                        viewCamera.gameObject.SetActive(true);

                        if (lockCursorOnEnable)
                            SetCursorLocked(true);
                    }
                }

                if (isOwned)
                {
                    Movement();
                }
            }
            else if (SceneManager.GetActiveScene().name == "Lobby")
            {
                SetCursorLocked(false);
                viewCamera.gameObject.SetActive(false);
            }

            return;
        }

        Movement();
    }

    private void SetPlayerPositionToSpawn()
    {
        transform.position = new Vector3(Random.Range(-3, 3), 2f, Random.Range(-3, 3));
    }

    private void Movement()
    {
        if (controller == null || !controller.enabled)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0)
        {
            return;
        }

        ReadInput(out Vector2 moveInput, out bool jumpPressed, out bool jumpHeld,
            out bool crouchHeld, out bool crouchPressed, out bool sprintHeld, out Vector2 lookInput);
        UpdateLook(lookInput, deltaTime);

        bool grounded = controller.isGrounded;
        if (grounded)
        {
            coyoteTimer = coyoteTime;
        }
        else
        {
            coyoteTimer = Mathf.Max(0, coyoteTimer - deltaTime);
        }

        jumpBufferTimer = jumpPressed ? jumpBufferTime : Mathf.Max(0, jumpBufferTimer - deltaTime);

        if (crouchPressed && grounded && horizontalVelocity.magnitude >= slideStartSpeed)
        {
            isSliding = true;
            slideTimer = slideDuration;
        }

        UpdateWallRun(moveInput, sprintHeld, grounded);

        if (jumpBufferTimer > 0 && (grounded || coyoteTimer > 0 || isWallRunning))
        {
            PerformJump();
        }

        UpdateCapsule(crouchHeld || isSliding, deltaTime);
        UpdateHorizontalVelocity(moveInput, sprintHeld, grounded, deltaTime);
        UpdateVerticalVelocity(grounded, jumpHeld, deltaTime);
        float downwardSpeedBeforeMove = verticalVelocity;

        CollisionFlags collisionFlags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * deltaTime);
        if ((collisionFlags & CollisionFlags.Above) != 0 && verticalVelocity > 0)
        {
            verticalVelocity = 0;
        }

        bool groundedAfterMove = controller.isGrounded;
        if (groundedAfterMove)
        {
            if (!grounded && downwardSpeedBeforeMove < -2)
            {
                landingDip = Mathf.Clamp01((-downwardSpeedBeforeMove - 2) / 18) * landingDipAmount;
            }

            coyoteTimer = coyoteTime;
            if (verticalVelocity < 0)
            {
                verticalVelocity = -2;
            }
        }

        UpdateCameraMotion(moveInput, lookInput.x, groundedAfterMove, deltaTime);
    }

    private void ReadInput(out Vector2 move, out bool jumpPressed, out bool jumpHeld,
        out bool crouchHeld, out bool crouchPressed, out bool sprintHeld, out Vector2 look)
    {
        move = Vector2.zero;
        jumpPressed = false;
        jumpHeld = false;
        crouchHeld = false;
        crouchPressed = false;
        sprintHeld = false;
        look = Vector2.zero;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            move.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
            move.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
            jumpPressed = keyboard.spaceKey.wasPressedThisFrame;
            jumpHeld = keyboard.spaceKey.isPressed;
            crouchHeld = keyboard.cKey.isPressed || keyboard.leftCtrlKey.isPressed;
            crouchPressed = keyboard.cKey.wasPressedThisFrame || keyboard.leftCtrlKey.wasPressedThisFrame;
            sprintHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

            if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
            {
                look = Mouse.current.delta.ReadValue() * mouseSensitivity;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                PauseMenuManager.Instance.OpenPauseMenu();
            }
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
        {
            Vector2 stick = gamepad.leftStick.ReadValue();
            if (stick.sqrMagnitude > move.sqrMagnitude)
            {
                move = stick;
            }

            jumpPressed |= gamepad.buttonSouth.wasPressedThisFrame;
            jumpHeld |= gamepad.buttonSouth.isPressed;
            crouchHeld |= gamepad.buttonEast.isPressed;
            crouchPressed |= gamepad.buttonEast.wasPressedThisFrame;
            sprintHeld |= gamepad.leftStickButton.isPressed;
            look += gamepad.rightStick.ReadValue() * gamepadLookSpeed * Time.deltaTime;
        }

        move = Vector2.ClampMagnitude(move, 1);

        if (Mouse.current != null && lockCursorOnEnable
            && (!networkingEnabled || (isOwned && SceneManager.GetActiveScene().name == gameSceneName))
            && Cursor.lockState != CursorLockMode.Locked
            && !PauseMenuManager.Instance.pauseMenuOpen
            && Mouse.current.leftButton.wasPressedThisFrame)
        {
            SetCursorLocked(true);
        }
    }

    private void UpdateLook(Vector2 lookInput, float deltaTime)
    {
        if (viewTransform == null)
        {
            return;
        }

        transform.Rotate(Vector3.up, lookInput.x, Space.World);
        pitch = Mathf.Clamp(pitch - lookInput.y, -maxLookAngle, maxLookAngle);
        if (viewTransform.IsChildOf(transform))
        {
            viewTransform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
        else
        {
            viewTransform.rotation = Quaternion.Euler(pitch, transform.eulerAngles.y, 0);
        }
    }

    private void UpdateCameraMotion(Vector2 moveInput, float horizontalLookInput, bool grounded, float deltaTime)
    {
        if (viewTransform == null)
        {
            return;
        }

        float speed = horizontalVelocity.magnitude;
        float speedRatio = Mathf.Clamp01(speed / Mathf.Max(sprintSpeed, 0.1f));
        if (viewCamera != null)
        {
            float targetFov = baseCameraFov + sprintFovBoost * speedRatio;
            float blend = 1 - Mathf.Exp(-fovResponse * deltaTime);
            viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, targetFov, blend);
        }

        if (!viewTransform.IsChildOf(transform))
        {
            return;
        }

        float movementStrength = Mathf.Clamp01(speed / Mathf.Max(walkSpeed, 0.1f));
        float bobScale = grounded ? movementStrength * (isSliding ? 0.35f : 1) : 0;
        if (bobScale > 0.01f)
        {
            bobPhase += deltaTime * headBobFrequency * (0.65f + speedRatio);
        }

        float bobX = Mathf.Cos(bobPhase) * headBobSide * bobScale;
        float bobY = Mathf.Abs(Mathf.Sin(bobPhase)) * headBobHeight * bobScale - landingDip;
        float slideLean = isSliding
            ? -Vector3.Dot(horizontalVelocity.normalized, transform.right) * slideLeanAngle
            : 0;
        float turnRate = deltaTime > 0 ? horizontalLookInput / deltaTime : 0;
        float turnLean = -Mathf.Clamp(turnRate / turnLeanLookSpeed, -1, 1) * turnLeanAngle;
        float targetLean = -moveInput.x * maximumLeanAngle * movementStrength + slideLean + turnLean;
        float leanBlend = 1 - Mathf.Exp(-8 * deltaTime);
        float currentLean = Mathf.DeltaAngle(0, viewTransform.localEulerAngles.z);
        float lean = Mathf.LerpAngle(currentLean, targetLean, leanBlend);

        Vector3 cameraPosition = standingViewLocalPosition;
        cameraPosition.y -= standingHeight - controller.height;
        cameraPosition.x += bobX;
        cameraPosition.y += bobY;
        viewTransform.localPosition = cameraPosition;
        viewTransform.localRotation = Quaternion.Euler(pitch, 0, lean);
        landingDip = Mathf.MoveTowards(landingDip, 0, landingRecoverySpeed * deltaTime);
    }

    private void UpdateHorizontalVelocity(Vector2 moveInput, bool sprintHeld, bool grounded, float deltaTime)
    {
        Vector3 forward = viewTransform != null
            ? Vector3.ProjectOnPlane(viewTransform.forward, Vector3.up).normalized
            : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = transform.forward;
        }

        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 wishDirection = forward * moveInput.y + right * moveInput.x;
        float inputMagnitude = Mathf.Clamp01(wishDirection.magnitude);
        if (inputMagnitude > 0)
        {
            wishDirection.Normalize();
        }

        if (isWallRunning)
        {
            Vector3 runDirection = Vector3.ProjectOnPlane(transform.forward, wallNormal).normalized;
            if (Vector3.Dot(runDirection, transform.forward) < 0)
            {
                runDirection = -runDirection;
            }

            Accelerate(runDirection, wallRunSpeed, wallRunAcceleration, deltaTime);
            return;
        }

        if (isSliding)
        {
            slideTimer -= deltaTime;
            if (wishDirection.sqrMagnitude > 0)
            {
                Accelerate(wishDirection, slideMaxSpeed * inputMagnitude,
                    slideAcceleration, deltaTime);
            }

            ApplyFriction(slideFriction, deltaTime);
            if (horizontalVelocity.magnitude > slideMaxSpeed)
            {
                horizontalVelocity = horizontalVelocity.normalized * slideMaxSpeed;
            }

            if (slideTimer <= 0 || horizontalVelocity.magnitude < slideStartSpeed * 0.55f || !grounded)
            {
                isSliding = false;
            }

            return;
        }

        if (grounded)
        {
            ApplyFriction(groundFriction, deltaTime);
            if (inputMagnitude > 0)
            {
                float speed = crouchHeldForMovement ? walkSpeed * 0.55f : (sprintHeld ? sprintSpeed : walkSpeed);
                Accelerate(wishDirection, speed * inputMagnitude, groundAcceleration, deltaTime);
            }

            return;
        }

        if (inputMagnitude > 0)
        {
            Accelerate(wishDirection, airWishSpeed * inputMagnitude, airAcceleration, deltaTime);
        }
    }

    private bool crouchHeldForMovement;

    private void UpdateCapsule(bool crouch, float deltaTime)
    {
        crouchHeldForMovement = crouch && !isSliding;
        float requestedHeight = isSliding ? slideHeight : crouch ? crouchHeight : standingHeight;
        float targetHeight = Mathf.Clamp(requestedHeight, controller.radius * 2, standingHeight);
        if (targetHeight > controller.height && !CanStandUp())
        {
            targetHeight = Mathf.Max(controller.radius * 2, Mathf.Min(crouchHeight, standingHeight));
            crouchHeldForMovement = true;
        }

        float height = Mathf.MoveTowards(controller.height, targetHeight, crouchTransitionSpeed * deltaTime);
        float centerOffset = (standingHeight - height) * 0.5f;
        controller.height = height;
        controller.center = standingCenter - Vector3.up * centerOffset;

        if (viewTransform != null && viewTransform.IsChildOf(transform))
        {
            Vector3 viewPosition = standingViewLocalPosition;
            viewPosition.y -= standingHeight - height;
            viewTransform.localPosition = viewPosition;
        }
    }

    private bool CanStandUp()
    {
        float radius = controller.radius;
        Vector3 center = transform.TransformPoint(standingCenter);
        Vector3 lowerPoint = center + Vector3.up * (radius - standingHeight * 0.5f);
        Vector3 upperPoint = center + Vector3.up * (standingHeight * 0.5f - radius);
        int hitCount = Physics.OverlapCapsuleNonAlloc(lowerPoint, upperPoint, radius, clearanceHits,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            Transform hitTransform = clearanceHits[i].transform;
            if (hitTransform != transform && !hitTransform.IsChildOf(transform))
            {
                return false;
            }
        }

        return hitCount < clearanceHits.Length;
    }

    private void UpdateVerticalVelocity(bool grounded, bool jumpHeld, float deltaTime)
    {
        if (isWallRunning)
        {
            verticalVelocity = Mathf.Max(verticalVelocity - gravity * wallRunGravity * deltaTime,
                -wallRunMaxFallSpeed);
            return;
        }

        if (grounded && verticalVelocity < 0)
        {
            verticalVelocity = -2;
        }
        else
        {
            verticalVelocity -= gravity * deltaTime;
        }

        if (!jumpHeld && verticalVelocity > 0)
        {
            verticalVelocity -= gravity * 1.5f * deltaTime;
        }
    }

    private void PerformJump()
    {
        if (isWallRunning)
        {
            horizontalVelocity += wallNormal * wallJumpPush;
        }

        verticalVelocity = Mathf.Sqrt(2 * gravity * jumpHeight);
        jumpBufferTimer = 0;
        coyoteTimer = 0;
        isSliding = false;
        isWallRunning = false;
    }

    private void UpdateWallRun(Vector2 moveInput, bool sprintHeld, bool grounded)
    {
        if (!allowWallRun || grounded || !sprintHeld || moveInput.y <= 0.1f || verticalVelocity > 1.5f)
        {
            isWallRunning = false;
            return;
        }

        Vector3 center = transform.TransformPoint(controller.center);
        float offset = controller.radius + 0.05f;
        Vector3 right = transform.right;
        if (FindWall(center + right * offset, right, out wallNormal)
            || FindWall(center - right * offset, -right, out wallNormal))
        {
            isWallRunning = true;
        }
        else
        {
            isWallRunning = false;
        }
    }

    private bool FindWall(Vector3 origin, Vector3 direction, out Vector3 normal)
    {
        if (Physics.Raycast(origin, direction, out RaycastHit hit, wallCheckDistance, wallRunMask,
                QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.25f)
        {
            normal = hit.normal;
            return true;
        }

        normal = Vector3.zero;
        return false;
    }

    private void Accelerate(Vector3 wishDirection, float wishSpeed, float acceleration, float deltaTime)
    {
        if (wishSpeed <= 0 || wishDirection.sqrMagnitude < 0.001f)
        {
            return;
        }

        float speedInDirection = Vector3.Dot(horizontalVelocity, wishDirection);
        float speedToAdd = wishSpeed - speedInDirection;
        if (speedToAdd <= 0)
        {
            return;
        }

        float accelerationSpeed = Mathf.Min(acceleration * wishSpeed * deltaTime, speedToAdd);
        horizontalVelocity += wishDirection * accelerationSpeed;
    }

    private void ApplyFriction(float friction, float deltaTime)
    {
        float speed = horizontalVelocity.magnitude;
        if (speed < 0.01f)
        {
            horizontalVelocity = Vector3.zero;
            return;
        }

        float drop = Mathf.Max(speed, 2) * friction * deltaTime;
        horizontalVelocity *= Mathf.Max(0, speed - drop) / speed;
    }

    public void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void OnValidate()
    {
        walkSpeed = Mathf.Max(0, walkSpeed);
        sprintSpeed = Mathf.Max(walkSpeed, sprintSpeed);
        slideStartSpeed = Mathf.Max(0, slideStartSpeed);
        slideMaxSpeed = Mathf.Max(slideStartSpeed, slideMaxSpeed);
        crouchHeight = Mathf.Max(0.1f, crouchHeight);
        slideHeight = Mathf.Max(0.1f, slideHeight);
        jumpHeight = Mathf.Max(0, jumpHeight);
        gravity = Mathf.Max(0, gravity);
        maximumLeanAngle = Mathf.Min(maximumLeanAngle, 15);
        slideLeanAngle = Mathf.Min(slideLeanAngle, 15);
        turnLeanAngle = Mathf.Min(turnLeanAngle, 15);
        turnLeanLookSpeed = Mathf.Max(1, turnLeanLookSpeed);
        landingDipAmount = Mathf.Min(landingDipAmount, 0.5f);
    }
}
