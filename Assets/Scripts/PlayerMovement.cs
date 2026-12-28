using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform viewTransform;
    [SerializeField] private LayerMask wallRunMask = ~0;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float walkSpeed = 8f;
    [SerializeField, Min(0f)] private float sprintSpeed = 12f;
    [SerializeField, Min(0f)] private float groundAcceleration = 55f;
    [SerializeField, Min(0f)] private float groundFriction = 8f;
    [SerializeField, Min(0f)] private float airAcceleration = 18f;
    [SerializeField, Min(0f)] private float airWishSpeed = 8f;
    [SerializeField, Min(0f)] private float gravity = 30f;
    [SerializeField, Min(0f)] private float jumpHeight = 1.8f;
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.14f;
    [SerializeField, Min(0f)] private float coyoteTime = 0.12f;

    [Header("Slide")]
    [SerializeField, Min(0f)] private float slideStartSpeed = 6.5f;
    [SerializeField, Min(0f)] private float slideMaxSpeed = 9f;
    [SerializeField, Min(0f)] private float slideDuration = 1.1f;
    [SerializeField, Min(0f)] private float slideFriction = 4f;
    [SerializeField, Min(0f)] private float slideAcceleration = 5f;
    [SerializeField, Min(0.1f)] private float crouchHeight = 1.5f;
    [SerializeField, Min(0.1f)] private float slideHeight = 1.15f;
    [SerializeField, Min(0f)] private float crouchTransitionSpeed = 5f;

    [Header("Wall Run")]
    [SerializeField] private bool allowWallRun = true;
    [SerializeField, Min(0f)] private float wallCheckDistance = 0.65f;
    [SerializeField, Min(0f)] private float wallRunSpeed = 11f;
    [SerializeField, Min(0f)] private float wallRunAcceleration = 30f;
    [SerializeField, Min(0f)] private float wallRunGravity = 0.22f;
    [SerializeField, Min(0f)] private float wallRunMaxFallSpeed = 2.5f;
    [SerializeField, Min(0f)] private float wallJumpPush = 7f;

    [Header("Look")]
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.08f;
    [SerializeField, Min(0f)] private float gamepadLookSpeed = 180f;
    [SerializeField, Range(1f, 89f)] private float maxLookAngle = 85f;
    [SerializeField] private bool lockCursorOnEnable = true;

    [Header("Camera Motion")]
    [SerializeField, Min(0f)] private float sprintFovBoost = 10f;
    [SerializeField, Min(0f)] private float fovResponse = 5f;
    [SerializeField, Min(0f)] private float headBobHeight = 0.045f;
    [SerializeField, Min(0f)] private float headBobSide = 0.025f;
    [SerializeField, Min(0f)] private float headBobFrequency = 8f;
    [SerializeField, Min(0f)] private float maximumLeanAngle = 4f;
    [SerializeField, Min(0f)] private float slideLeanAngle = 3f;
    [SerializeField, Min(0f)] private float turnLeanAngle = 2.5f;
    [SerializeField, Min(1f)] private float turnLeanLookSpeed = 220f;
    [SerializeField, Min(0f)] private float landingDipAmount = 0.12f;
    [SerializeField, Min(0f)] private float landingRecoverySpeed = 1.8f;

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
        standingHeight = Mathf.Max(controller.height, controller.radius * 2f);
        standingCenter = controller.center;

        if (viewTransform == null && Camera.main != null)
        {
            viewTransform = Camera.main.transform;
        }

        if (viewTransform != null)
        {
            pitch = viewTransform.localEulerAngles.x;
            if (pitch > 180f)
            {
                pitch -= 360f;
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

    private void OnEnable()
    {
        if (lockCursorOnEnable)
        {
            SetCursorLocked(true);
        }
    }

    private void OnDisable()
    {
        SetCursorLocked(false);
    }

    private void Update()
    {
        if (controller == null || !controller.enabled)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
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
            coyoteTimer = Mathf.Max(0f, coyoteTimer - deltaTime);
        }

        jumpBufferTimer = jumpPressed ? jumpBufferTime : Mathf.Max(0f, jumpBufferTimer - deltaTime);

        if (crouchPressed && grounded && horizontalVelocity.magnitude >= slideStartSpeed)
        {
            isSliding = true;
            slideTimer = slideDuration;
        }

        UpdateWallRun(moveInput, sprintHeld, grounded);

        if (jumpBufferTimer > 0f && (grounded || coyoteTimer > 0f || isWallRunning))
        {
            PerformJump();
        }

        UpdateCapsule(crouchHeld || isSliding, deltaTime);
        UpdateHorizontalVelocity(moveInput, sprintHeld, grounded, deltaTime);
        UpdateVerticalVelocity(grounded, jumpHeld, deltaTime);
        float downwardSpeedBeforeMove = verticalVelocity;

        CollisionFlags collisionFlags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * deltaTime);
        if ((collisionFlags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        bool groundedAfterMove = controller.isGrounded;
        if (groundedAfterMove)
        {
            if (!grounded && downwardSpeedBeforeMove < -2f)
            {
                landingDip = Mathf.Clamp01((-downwardSpeedBeforeMove - 2f) / 18f) * landingDipAmount;
            }

            coyoteTimer = coyoteTime;
            if (verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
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
            move.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
            move.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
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
                SetCursorLocked(false);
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

        move = Vector2.ClampMagnitude(move, 1f);

        if (Mouse.current != null && lockCursorOnEnable && Cursor.lockState != CursorLockMode.Locked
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
            viewTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
        else
        {
            viewTransform.rotation = Quaternion.Euler(pitch, transform.eulerAngles.y, 0f);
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
            float blend = 1f - Mathf.Exp(-fovResponse * deltaTime);
            viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, targetFov, blend);
        }

        if (!viewTransform.IsChildOf(transform))
        {
            return;
        }

        float movementStrength = Mathf.Clamp01(speed / Mathf.Max(walkSpeed, 0.1f));
        float bobScale = grounded ? movementStrength * (isSliding ? 0.35f : 1f) : 0f;
        if (bobScale > 0.01f)
        {
            bobPhase += deltaTime * headBobFrequency * (0.65f + speedRatio);
        }

        float bobX = Mathf.Cos(bobPhase) * headBobSide * bobScale;
        float bobY = Mathf.Abs(Mathf.Sin(bobPhase)) * headBobHeight * bobScale - landingDip;
        float slideLean = isSliding
            ? -Vector3.Dot(horizontalVelocity.normalized, transform.right) * slideLeanAngle
            : 0f;
        float turnRate = deltaTime > 0f ? horizontalLookInput / deltaTime : 0f;
        float turnLean = -Mathf.Clamp(turnRate / turnLeanLookSpeed, -1f, 1f) * turnLeanAngle;
        float targetLean = -moveInput.x * maximumLeanAngle * movementStrength + slideLean + turnLean;
        float leanBlend = 1f - Mathf.Exp(-8f * deltaTime);
        float currentLean = Mathf.DeltaAngle(0f, viewTransform.localEulerAngles.z);
        float lean = Mathf.LerpAngle(currentLean, targetLean, leanBlend);

        Vector3 cameraPosition = standingViewLocalPosition;
        cameraPosition.y -= standingHeight - controller.height;
        cameraPosition.x += bobX;
        cameraPosition.y += bobY;
        viewTransform.localPosition = cameraPosition;
        viewTransform.localRotation = Quaternion.Euler(pitch, 0f, lean);
        landingDip = Mathf.MoveTowards(landingDip, 0f, landingRecoverySpeed * deltaTime);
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
        if (inputMagnitude > 0f)
        {
            wishDirection.Normalize();
        }

        if (isWallRunning)
        {
            Vector3 runDirection = Vector3.ProjectOnPlane(transform.forward, wallNormal).normalized;
            if (Vector3.Dot(runDirection, transform.forward) < 0f)
            {
                runDirection = -runDirection;
            }

            Accelerate(runDirection, wallRunSpeed, wallRunAcceleration, deltaTime);
            return;
        }

        if (isSliding)
        {
            slideTimer -= deltaTime;
            if (wishDirection.sqrMagnitude > 0f)
            {
                Accelerate(wishDirection, slideMaxSpeed * inputMagnitude,
                    slideAcceleration, deltaTime);
            }

            ApplyFriction(slideFriction, deltaTime);
            if (horizontalVelocity.magnitude > slideMaxSpeed)
            {
                horizontalVelocity = horizontalVelocity.normalized * slideMaxSpeed;
            }

            if (slideTimer <= 0f || horizontalVelocity.magnitude < slideStartSpeed * 0.55f || !grounded)
            {
                isSliding = false;
            }

            return;
        }

        if (grounded)
        {
            ApplyFriction(groundFriction, deltaTime);
            if (inputMagnitude > 0f)
            {
                float speed = crouchHeldForMovement ? walkSpeed * 0.55f : (sprintHeld ? sprintSpeed : walkSpeed);
                Accelerate(wishDirection, speed * inputMagnitude, groundAcceleration, deltaTime);
            }

            return;
        }

        if (inputMagnitude > 0f)
        {
            Accelerate(wishDirection, airWishSpeed * inputMagnitude, airAcceleration, deltaTime);
        }
    }

    private bool crouchHeldForMovement;

    private void UpdateCapsule(bool crouch, float deltaTime)
    {
        crouchHeldForMovement = crouch && !isSliding;
        float requestedHeight = isSliding ? slideHeight : crouch ? crouchHeight : standingHeight;
        float targetHeight = Mathf.Clamp(requestedHeight, controller.radius * 2f, standingHeight);
        if (targetHeight > controller.height && !CanStandUp())
        {
            targetHeight = Mathf.Max(controller.radius * 2f, Mathf.Min(crouchHeight, standingHeight));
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

        if (grounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }
        else
        {
            verticalVelocity -= gravity * deltaTime;
        }

        if (!jumpHeld && verticalVelocity > 0f)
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

        verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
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
        if (wishSpeed <= 0f || wishDirection.sqrMagnitude < 0.001f)
        {
            return;
        }

        float speedInDirection = Vector3.Dot(horizontalVelocity, wishDirection);
        float speedToAdd = wishSpeed - speedInDirection;
        if (speedToAdd <= 0f)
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

        float drop = Mathf.Max(speed, 2f) * friction * deltaTime;
        horizontalVelocity *= Mathf.Max(0f, speed - drop) / speed;
    }

    private void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void OnValidate()
    {
        walkSpeed = Mathf.Max(0f, walkSpeed);
        sprintSpeed = Mathf.Max(walkSpeed, sprintSpeed);
        slideStartSpeed = Mathf.Max(0f, slideStartSpeed);
        slideMaxSpeed = Mathf.Max(slideStartSpeed, slideMaxSpeed);
        crouchHeight = Mathf.Max(0.1f, crouchHeight);
        slideHeight = Mathf.Max(0.1f, slideHeight);
        jumpHeight = Mathf.Max(0f, jumpHeight);
        gravity = Mathf.Max(0f, gravity);
        maximumLeanAngle = Mathf.Min(maximumLeanAngle, 15f);
        slideLeanAngle = Mathf.Min(slideLeanAngle, 15f);
        turnLeanAngle = Mathf.Min(turnLeanAngle, 15f);
        turnLeanLookSpeed = Mathf.Max(1f, turnLeanLookSpeed);
        landingDipAmount = Mathf.Min(landingDipAmount, 0.5f);
    }
}
