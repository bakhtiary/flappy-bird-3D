using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

public class WingFlapFlight : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody bodyRb;
    [Tooltip("Physical body root (usually XR Origin).")]
    [SerializeField] private Transform bodyFrame;
    [Tooltip("Forward/left/right reference, usually the player camera.")]
    [SerializeField] private Transform viewFrame;
    [SerializeField] private Transform leftHand;
    [SerializeField] private Transform rightHand;

    [Header("Settings")]
    [Tooltip("Flight settings asset containing all tuning parameters.")]
    [SerializeField] private FlightSettings settings;

    [Header("Input")]
    [Tooltip("Left hand grab button input (for two-handed flight).")]
    [SerializeField] private XRInputButtonReader leftGrabInput = new XRInputButtonReader("Left Hand/Grab");
    
    [Tooltip("Right hand grab button input (for two-handed flight).")]
    [SerializeField] private XRInputButtonReader rightGrabInput = new XRInputButtonReader("Right Hand/Grab");

    private HandState _l, _r;

    // State
    private float _flapCooldownTimer;
    private float _tPoseTimer;
    private float _virtualPitch; // degrees
    private float _virtualRoll;  // degrees

    private readonly InputAction _flap = new InputAction("Flap", InputActionType.Button, "<XRController>{RightHand}/primaryButton");
    private readonly InputAction _glide = new InputAction("Glide", InputActionType.Button, "<XRController>{RightHand}/secondaryButton");
    private bool _flapPending;

    private void OnEnable()
    {
        _flap.performed += QueueFlap;
        _flap.Enable();
        _glide.Enable();
    }

    private void QueueFlap(InputAction.CallbackContext context)
    {
        // Preserve short taps between physics steps, but ignore presses in menus.
        if (Time.timeScale > 0f)
            _flapPending = true;
    }

    private void OnDisable()
    {
        _flap.performed -= QueueFlap;
        _flap.Disable();
        _glide.Disable();
        _flapPending = false;
    }

    private void OnDestroy()
    {
        _flap.Dispose();
        _glide.Dispose();
    }

    private void Reset()
    {
        // Auto-assign components on reset inside Unity editor
        bodyRb = GetComponent<Rigidbody>();
        bodyFrame = transform;
        viewFrame = bodyFrame;
    }

    private void Awake()
    {
        // Safety checks in case references are missing
        if (!bodyRb) bodyRb = GetComponent<Rigidbody>();
        if (!bodyFrame) bodyFrame = transform;
        if (!viewFrame) viewFrame = bodyFrame;

        // Allow only yaw rotation; lock pitch & roll
        bodyRb.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
    }

    private void FixedUpdate()
    {
        if (!bodyRb || !bodyFrame || !settings) return;

        float dt = Time.fixedDeltaTime;
        bool hasHands = leftHand && rightHand;
        bool bothGrabHeld = hasHands && leftGrabInput.ReadValue() > 0.5f && rightGrabInput.ReadValue() > 0.5f;
        bool flap = !bothGrabHeld && _flapPending;
        bool glide = !bothGrabHeld && _glide.IsPressed();
        _flapPending = false;

        // Keep hand motion and orientation continuous even during button tests.
        if (hasHands)
            UpdateHandFlight(dt, bothGrabHeld);

        // A takes priority for one physics step, even while B is held.
        if (flap)
        {
            Vector3 velocity = bodyRb.linearVelocity;
            velocity.y = settings.maxUpSpeed;
            bodyRb.linearVelocity = velocity;
        }
        else if (glide && IsAboveGround())
        {
            // B bypasses the pose requirement. Ignore stale poses from a missing controller.
            bool tracked = hasHands && IsTracked(UnityEngine.XR.XRNode.LeftHand)
                && IsTracked(UnityEngine.XR.XRNode.RightHand);
            ApplyGlideVertical(dt, tracked);
        }

        // Drag
        if (settings.airDragAccel > 0f)
            bodyRb.AddForce(-bodyRb.linearVelocity * settings.airDragAccel, ForceMode.Acceleration);

        // Final speed clamping per local axis
        ClampVelocityLocal();
    }

    private static bool IsTracked(UnityEngine.XR.XRNode node)
    {
        var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
        return device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool tracked) && tracked;
    }

    private void UpdateHandFlight(float dt, bool bothGrabHeld)
    {
        // Measure smoothed hand velocity in local space
        SampleHand(leftHand, ref _l, dt);
        SampleHand(rightHand, ref _r, dt);

        // Check hand distance for flapping
        float handDistance = Vector3.Distance(leftHand.position, rightHand.position);
        bool handsFarEnough = handDistance >= settings.flapMinHandDistance;

        // --- State: flap vs glide ---
        bool leftFlap = IsStrongFlap(_l.smoothedLocalVel) && bothGrabHeld && handsFarEnough;
        bool rightFlap = IsStrongFlap(_r.smoothedLocalVel) && bothGrabHeld && handsFarEnough;
        bool anyFlap = leftFlap || rightFlap;

        if (anyFlap)
            _flapCooldownTimer = settings.flapModeCooldown;

        if (_flapCooldownTimer > 0f)
            _flapCooldownTimer -= dt;

        bool inFlapMode = _flapCooldownTimer > 0f && bothGrabHeld;

        // T-pose detection for glide (use world positions to avoid head rotation issues)
        bool inTPose = IsTPose(_l.lastLocalPos, _r.lastLocalPos, leftHand.position, rightHand.position);
        if (inTPose)
            _tPoseTimer += dt;
        else
            _tPoseTimer = 0f;

        // Check if player is high enough above ground to glide
        bool isAboveGround = IsAboveGround();

        // Glide requires both grab buttons held
        bool canGlide = _tPoseTimer >= settings.tPoseRequiredTime && !inFlapMode && isAboveGround && bothGrabHeld;

        // Update virtual pitch/roll from hands
        UpdateVirtualOrientation(dt, _l.lastLocalPos, _r.lastLocalPos, inTPose);

        // 1) Flap forces (active mostly in flap mode)
        if (inFlapMode)
            ApplyFlapForces();

        // 2) Glide vertical model (active in glide, only when above ground)
        if (canGlide)
            ApplyGlideVertical(dt);
    }

    private float DownstrokeLift(in Vector3 localVel)
    {
        // Negative Y means hand is moving downward in local space
        float downSpeed = Mathf.Max(0f, -localVel.y);

        // Ignore weak flaps
        if (downSpeed < settings.minDownSpeed) return 0f;

        // Linear lift model: lift = k * downward speed
        return downSpeed * settings.liftAccelPerDownSpeed;
    }

    private void SampleHand(Transform hand, ref HandState s, float dt)
    {
        // Get hand position in player's flat-yaw local space (ignore head pitch/roll)
        Quaternion flatYaw = GetFlatViewRotation();
        Vector3 worldOffset = hand.position - bodyFrame.position;
        Vector3 localPos = Quaternion.Inverse(flatYaw) * worldOffset;

        // Calculate direction from body to hand (for wing angle)
        float dist = localPos.magnitude;
        if (dist > 0.01f)
            s.localDirection = localPos / dist;
        else
            s.localDirection = Vector3.forward;

        // Initialization step on first frame
        if (!s.initialized)
        {
            s.initialized = true;
            s.lastLocalPos = localPos;
            s.smoothedLocalVel = Vector3.zero;
            return;
        }

        // Raw velocity from movement delta
        Vector3 rawLocalVel = (localPos - s.lastLocalPos) / Mathf.Max(dt, 0.00001f);
        s.lastLocalPos = localPos;

        // Exponential smoothing to remove jitter
        float t = 1f - Mathf.Exp(-settings.velocitySmoothing * dt);
        s.smoothedLocalVel = Vector3.Lerp(s.smoothedLocalVel, rawLocalVel, t);
    }

    private void ClampVelocityLocal()
    {
        // Transform world velocity into flat-yaw local space
        Quaternion flatYaw = GetFlatViewRotation();
        Vector3 vLocal = Quaternion.Inverse(flatYaw) * bodyRb.linearVelocity;

        // Cap vertical upward speed
        if (vLocal.y > settings.maxUpSpeed)
            vLocal.y = settings.maxUpSpeed;

        // Cap strafe speed
        float strafe = vLocal.x;
        if (Mathf.Abs(strafe) > settings.maxStrafeSpeed)
            vLocal.x = Mathf.Sign(strafe) * settings.maxStrafeSpeed;

        // Transform clamped velocity back to world space
        bodyRb.linearVelocity = flatYaw * vLocal;
    }

    private struct HandState
    {
        public bool initialized;      // First-sample flag
        public Vector3 lastLocalPos;  // Previous frame's local position
        public Vector3 smoothedLocalVel; // Smoothed velocity for stable flight
        public Vector3 localDirection; // Direction from body to hand (normalized)
    }

    // Only use camera yaw; ignore pitch & roll so "forward" is horizontal
    private Quaternion GetFlatViewRotation()
    {
        if (!viewFrame)
            return Quaternion.identity;

        Vector3 euler = viewFrame.rotation.eulerAngles;
        return Quaternion.Euler(0f, euler.y, 0f);
    }

    private bool IsStrongFlap(in Vector3 localVel)
    {
        float downSpeed = Mathf.Max(0f, -localVel.y);
        return downSpeed >= settings.flapDownSpeedThreshold;
    }

    private float NormalizeAngle(float angle)
    {
        angle %= 360f;
        if (angle > 180f) angle -= 360f;
        if (angle < -180f) angle += 360f;
        return angle;
    }

    private bool IsTPose(in Vector3 leftLocal, in Vector3 rightLocal, Vector3 leftWorld, Vector3 rightWorld)
    {
        // Use bodyFrame space (not viewFrame) for T-pose detection to avoid head rotation issues
        // This way, T-pose detection is independent of where you're looking
        Vector3 bodyOffsetL = leftWorld - bodyFrame.position;
        Vector3 bodyOffsetR = rightWorld - bodyFrame.position;
        Vector3 bodyLocalL = bodyFrame.InverseTransformDirection(bodyOffsetL);
        Vector3 bodyLocalR = bodyFrame.InverseTransformDirection(bodyOffsetR);
        
        // Check side spread (hands extended to sides) - use body space, not view space
        bool leftSide = Mathf.Abs(bodyLocalL.x) >= settings.tPoseSideOffset;
        bool rightSide = Mathf.Abs(bodyLocalR.x) >= settings.tPoseSideOffset;
        
        // Check height difference (hands should be at similar height)
        float heightDiff = Mathf.Abs(bodyLocalL.y - bodyLocalR.y);
        bool flat = heightDiff <= settings.tPoseMaxHeightDiff;
        
        // Check distance between hands (world space, independent of head rotation)
        float handDistance = Vector3.Distance(leftWorld, rightWorld);
        bool farEnough = handDistance >= settings.tPoseMinHandDistance;
        
        return leftSide && rightSide && flat && farEnough;
    }

    private void UpdateVirtualOrientation(float dt, in Vector3 leftLocal, in Vector3 rightLocal, bool inTPose)
    {
        float targetPitch = 0f;
        float targetRoll = 0f;

        if (inTPose)
        {
            // Calculate pitch from wing angle (hand direction relative to horizontal)
            // Average direction of both hands
            Vector3 avgDir = (_l.localDirection + _r.localDirection) * 0.5f;
            
            // Project to YZ plane (forward/up) to get pitch angle
            Vector2 forwardUp = new Vector2(avgDir.z, avgDir.y);
            float angleRad = Mathf.Atan2(forwardUp.y, forwardUp.x) - (Mathf.PI * 0.5f); // -90 deg = horizontal forward
            
            // Convert to pitch: positive = up, negative = down
            float rawPitch = angleRad * Mathf.Rad2Deg;
            
            // Normalize and scale by sensitivity
            float pitchNorm = Mathf.Clamp(rawPitch * settings.pitchSensitivity / settings.maxPitchAngle, -1f, 1f);
            targetPitch = pitchNorm * settings.maxPitchAngle;

            // Roll from height difference (right minus left)
            float diffY = rightLocal.y - leftLocal.y;
            float rollNorm = Mathf.Clamp(diffY / Mathf.Max(settings.handHeightDiffForMaxRoll, 0.001f), -1f, 1f);
            targetRoll = -rollNorm * settings.maxRollAngle; // right higher => roll left
        }

        // Smooth pitch and roll
        float pitchS = 1f - Mathf.Exp(-settings.pitchSmoothing * dt);
        float rollS = 1f - Mathf.Exp(-settings.rollSmoothing * dt);
        _virtualPitch = Mathf.Lerp(_virtualPitch, targetPitch, pitchS);
        _virtualRoll = Mathf.Lerp(_virtualRoll, targetRoll, rollS);
    }

    private void ApplyFlapForces()
    {
        float liftL = DownstrokeLift(_l.smoothedLocalVel);
        float liftR = DownstrokeLift(_r.smoothedLocalVel);

        float lateral = (liftL - liftR) * settings.lateralRatio;
        float up = liftL + liftR;

        // Forward/back thrust from hand strokes (front/back flaps)
        float thrustL = StrokeThrust(_l.smoothedLocalVel);
        float thrustR = StrokeThrust(_r.smoothedLocalVel);
        float forward = thrustL + thrustR;

        Vector3 localAccel = new Vector3(lateral, up, forward);

        if (localAccel.sqrMagnitude > settings.maxTotalAccel * settings.maxTotalAccel)
            localAccel = localAccel.normalized * settings.maxTotalAccel;

        Quaternion flatYaw = GetFlatViewRotation();
        Vector3 worldAccel = flatYaw * localAccel;
        bodyRb.AddForce(worldAccel, ForceMode.Acceleration);
    }

    private float StrokeThrust(in Vector3 localVel)
    {
        // Positive z = hand moving forward, negative z = moving backward (relative to view)
        float backSpeed = Mathf.Max(0f, -localVel.z);  // hand sweeping backward
        float fwdSpeed = Mathf.Max(0f, localVel.z);    // hand sweeping forward

        if (backSpeed < settings.minStrokeSpeed && fwdSpeed < settings.minStrokeSpeed)
            return 0f;

        float thrust = backSpeed * settings.backStrokeThrustPerSpeed
                       - fwdSpeed * settings.forwardStrokeBrakePerSpeed;
        return thrust;
    }

    private bool IsAboveGround()
    {
        // Raycast downward from body position to check ground distance
        Vector3 origin = bodyFrame.position;
        Vector3 direction = Vector3.down;
        float maxDistance = settings.minGlideHeight + 2f; // Check a bit further than min height

        if (Physics.Raycast(origin, direction, out RaycastHit hit, maxDistance, settings.groundLayerMask))
        {
            float heightAboveGround = hit.distance;
            return heightAboveGround >= settings.minGlideHeight;
        }

        // If no ground detected, assume we're in the air (allow gliding)
        return true;
    }

    private void ApplyGlideVertical(float dt, bool useHandPose = true)
    {
        Quaternion flatYaw = GetFlatViewRotation();
        Vector3 vLocal = Quaternion.Inverse(flatYaw) * bodyRb.linearVelocity;

        // Maintain forward speed (like a bird gliding forward)
        float forwardSpeed = Mathf.Max(0f, vLocal.z);
        float forwardError = settings.glideTargetForwardSpeed - forwardSpeed;
        float forwardAccel = Mathf.Clamp(forwardError, -settings.glideForwardAccel, settings.glideForwardAccel) * dt;
        vLocal.z += forwardAccel;
        
        // Ensure minimum forward speed to prevent stall
        if (vLocal.z < settings.glideMinForwardSpeed)
            vLocal.z = settings.glideMinForwardSpeed;

        // Calculate lift based on forward speed and pitch angle
        float speed01 = Mathf.InverseLerp(settings.glideMinForwardSpeed, settings.glideMaxForwardSpeed, forwardSpeed);
        speed01 = Mathf.Clamp01(speed01);

        float pitchRad = useHandPose ? _virtualPitch * Mathf.Deg2Rad : 0f;
        float pitchFactor = Mathf.Sin(pitchRad); // positive = up (climb), negative = down (dive)

        // Lift increases with forward speed and pitch up angle
        // At max speed and max pitch up, you get maximum lift (climb)
        // At pitch down, you get negative lift (dive faster)
        float liftFromSpeed = speed01 * settings.glideLiftMultiplier;
        float liftFromPitch = pitchFactor * settings.glideMaxExtraLift;
        float totalLift = liftFromSpeed + liftFromPitch;

        // Landing control: if hands are low, add extra sink speed for controlled landing
        float avgHandHeight = 0.5f * (_l.lastLocalPos.y + _r.lastLocalPos.y);
        float landingBoost = 0f;
        if (useHandPose && avgHandHeight < settings.landingHandHeightThreshold)
        {
            // More negative = lower hands = more landing boost
            float landingFactor = Mathf.Clamp01((settings.landingHandHeightThreshold - avgHandHeight) / 0.3f);
            landingBoost = -landingFactor * settings.landingExtraSinkSpeed;
        }

        // Target vertical velocity: base sink + lift + landing boost
        // Positive lift = climb (positive vy), negative lift = dive (negative vy)
        float targetVy = -settings.glideBaseSinkSpeed + totalLift + landingBoost;
        targetVy = Mathf.Clamp(targetVy, -settings.maxUpSpeed, settings.maxUpSpeed);

        // Smoothly adjust vertical velocity toward target
        float vyError = targetVy - vLocal.y;
        float maxStep = settings.glideVerticalAdjustSpeed * dt;
        float vyDelta = Mathf.Clamp(vyError, -maxStep, maxStep);
        vLocal.y += vyDelta;

        // Banked turn: roll causes lateral drift and yaw turn
        // Negative roll (right hand higher) = roll left = drift/turn left
        // Positive roll (left hand higher) = roll right = drift/turn right
        float rollRad = useHandPose ? _virtualRoll * Mathf.Deg2Rad : 0f;
        
        // Lateral drift: roll angle creates sideways velocity
        float lateralDrift = -Mathf.Sin(rollRad) * settings.glideLateralDriftStrength * Mathf.Abs(_virtualRoll);
        vLocal.x += lateralDrift * dt;
        
        // Yaw turn: roll angle rotates body around Y axis
        float yawTurnRate = -Mathf.Sin(rollRad) * settings.glideBankedTurnStrength * Mathf.Abs(_virtualRoll);
        bodyFrame.Rotate(0f, yawTurnRate * dt, 0f, Space.Self);

        // Head tilt control: when head tilts left/right, add lateral movement
        if (viewFrame)
        {
            Vector3 headEuler = viewFrame.rotation.eulerAngles;
            // Get roll angle from head (Z rotation)
            float headRoll = NormalizeAngle(headEuler.z);
            headRoll = Mathf.Clamp(headRoll, -settings.glideMaxHeadRollAngle, settings.glideMaxHeadRollAngle);
            
            // Convert head roll to lateral movement
            // Tilt left (negative roll) = move left, tilt right (positive roll) = move right
            float headTiltLateral = -headRoll * settings.glideHeadTiltSensitivity * Mathf.Deg2Rad;
            vLocal.x += headTiltLateral * dt;
        }

        bodyRb.linearVelocity = flatYaw * vLocal;
    }
}
