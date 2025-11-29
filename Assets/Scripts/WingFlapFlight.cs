using UnityEngine;

public class WingFlapFlight : MonoBehaviour
{
      [Header("References")]
    [SerializeField] private Rigidbody bodyRb;
    [Tooltip("Reference frame used to compute hand velocity. Usually the XR Origin or Camera Offset.")]
    [SerializeField] private Transform bodyFrame;
    [SerializeField] private Transform leftHand;
    [SerializeField] private Transform rightHand;

    [Header("Tuning (Acceleration model)")]
    [Tooltip("Upward acceleration produced per 1 m/s downward hand movement.")]
    [SerializeField] private float liftAccelPerDownSpeed = 9f;

    [Tooltip("Percentage of lift converted into lateral movement.")]
    [Range(0f, 1f)]
    [SerializeField] private float lateralRatio = 0.35f;

    [Tooltip("Minimum downward hand speed required to generate lift.")]
    [SerializeField] private float minDownSpeed = 0.35f;

    [Tooltip("Maximum total acceleration allowed to prevent spikes.")]
    [SerializeField] private float maxTotalAccel = 30f;

    [Header("Stability")]
    [Tooltip("Velocity smoothing factor. Higher = smoother but more delay.")]
    [SerializeField] private float velocitySmoothing = 18f;

    [Tooltip("Simple air drag (Acceleration against current velocity).")]
    [SerializeField] private float airDragAccel = 0.6f;

    [Header("Speed Caps (local to bodyFrame)")]
    [SerializeField] private float maxUpSpeed = 8f;
    [SerializeField] private float maxStrafeSpeed = 5f;

    private HandState _l, _r;

    private void Reset()
    {
        // Auto-assign components on reset inside Unity editor
        bodyRb = GetComponent<Rigidbody>();
        bodyFrame = transform;
    }

    private void Awake()
    {
        // Safety checks in case references are missing
        if (!bodyRb) bodyRb = GetComponent<Rigidbody>();
        if (!bodyFrame) bodyFrame = transform;
    }

    private void FixedUpdate()
    {
        // If any critical reference is missing, skip simulation
        if (!bodyRb || !bodyFrame || !leftHand || !rightHand) return;

        float dt = Time.fixedDeltaTime;

        // Measure smoothed hand velocity in local space
        SampleHand(leftHand, ref _l, dt);
        SampleHand(rightHand, ref _r, dt);

        // Compute lift from each hand based on downward velocity
        float liftL = DownstrokeLift(_l.smoothedLocalVel);
        float liftR = DownstrokeLift(_r.smoothedLocalVel);

        // Lateral movement logic:
        // Right hand flap: pushes player up + left
        // Left hand flap: pushes player up + right
        float lateral = (liftL - liftR) * lateralRatio;
        float up = liftL + liftR;

        // Combine into local acceleration vector
        Vector3 localAccel = new Vector3(lateral, up, 0f);

        // Clamp overall acceleration magnitude
        if (localAccel.sqrMagnitude > maxTotalAccel * maxTotalAccel)
            localAccel = localAccel.normalized * maxTotalAccel;

        // Convert to world space and apply physics force
        Vector3 worldAccel = bodyFrame.TransformDirection(localAccel);
        bodyRb.AddForce(worldAccel, ForceMode.Acceleration);

        // Simple drag to prevent infinite speed growth
        if (airDragAccel > 0f)
            bodyRb.AddForce(-bodyRb.linearVelocity * airDragAccel, ForceMode.Acceleration);

        // Final speed clamping per local axis
        ClampVelocityLocal();
    }

    private float DownstrokeLift(in Vector3 localVel)
    {
        // Negative Y means hand is moving downward in local space
        float downSpeed = Mathf.Max(0f, -localVel.y);

        // Ignore weak flaps
        if (downSpeed < minDownSpeed) return 0f;

        // Linear lift model: lift = k * downward speed
        return downSpeed * liftAccelPerDownSpeed;
    }

    private void SampleHand(Transform hand, ref HandState s, float dt)
    {
        // Get hand position in player's local space
        Vector3 localPos = bodyFrame.InverseTransformPoint(hand.position);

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
        float t = 1f - Mathf.Exp(-velocitySmoothing * dt);
        s.smoothedLocalVel = Vector3.Lerp(s.smoothedLocalVel, rawLocalVel, t);
    }

    private void ClampVelocityLocal()
    {
        // Transform world velocity into local space
        Vector3 vLocal = bodyFrame.InverseTransformDirection(bodyRb.linearVelocity);

        // Cap vertical upward speed
        if (vLocal.y > maxUpSpeed)
            vLocal.y = maxUpSpeed;

        // Cap strafe speed
        float strafe = vLocal.x;
        if (Mathf.Abs(strafe) > maxStrafeSpeed)
            vLocal.x = Mathf.Sign(strafe) * maxStrafeSpeed;

        // Transform clamped velocity back to world space
        bodyRb.linearVelocity = bodyFrame.TransformDirection(vLocal);
    }

    private struct HandState
    {
        public bool initialized;      // First-sample flag
        public Vector3 lastLocalPos;  // Previous frame's local position
        public Vector3 smoothedLocalVel; // Smoothed velocity for stable flight
    }
}
