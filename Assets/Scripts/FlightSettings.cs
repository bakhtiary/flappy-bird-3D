using UnityEngine;

[CreateAssetMenu(fileName = "FlightSettings", menuName = "Flappy Bird 3D/Flight Settings", order = 1)]
public class FlightSettings : ScriptableObject
{
    [Header("Tuning (Acceleration model)")]
    [Tooltip("Upward acceleration produced per 1 m/s downward hand movement.")]
    public float liftAccelPerDownSpeed = 9f;

    [Tooltip("Percentage of lift converted into lateral movement.")]
    [Range(0f, 1f)]
    public float lateralRatio = 0.35f;

    [Tooltip("Minimum downward hand speed required to generate lift.")]
    public float minDownSpeed = 0.35f;

    [Tooltip("Maximum total acceleration allowed to prevent spikes.")]
    public float maxTotalAccel = 30f;

    [Header("Stability")]
    [Tooltip("Velocity smoothing factor. Higher = smoother but more delay.")]
    public float velocitySmoothing = 18f;

    [Tooltip("Simple air drag (Acceleration against current velocity).")]
    public float airDragAccel = 0.6f;

    [Header("Speed Caps (local to bodyFrame)")]
    public float maxUpSpeed = 8f;
    public float maxStrafeSpeed = 5f;

    // ============
    //  Bird / Plane style model
    // ============

    [Header("Flap / Mode Switching")]
    [Tooltip("Downward hand speed considered as a strong flap for mode switching.")]
    public float flapDownSpeedThreshold = 1.0f;

    [Tooltip("Time after a flap where we stay in 'flap mode' and ignore glide (seconds).")]
    public float flapModeCooldown = 0.4f;

    [Tooltip("Minimum distance between hands to allow flapping (meters).")]
    public float flapMinHandDistance = 0.8f;

    [Header("T-Pose (Glide detection)")]
    [Tooltip("Min side offset of each hand (local X) to count as wings spread.")]
    public float tPoseSideOffset = 0.25f;

    [Tooltip("Min distance between left and right hands (world space) for T-pose.")]
    public float tPoseMinHandDistance = 0.8f;

    [Tooltip("Max height difference between hands in T-pose.")]
    public float tPoseMaxHeightDiff = 0.15f;

    [Tooltip("How long T-pose must be held before glide activates (seconds).")]
    public float tPoseRequiredTime = 0.15f;

    [Header("Ground Detection")]
    [Tooltip("Minimum height above ground to allow gliding (meters).")]
    public float minGlideHeight = 1.5f;

    [Tooltip("Layer mask for ground detection (leave empty to use raycast).")]
    public LayerMask groundLayerMask = -1;

    [Header("Glide Model (like a bird/plane)")]
    [Tooltip("Forward speed where glide lift is at full strength.")]
    public float glideMaxForwardSpeed = 7.0f;

    [Tooltip("Base sink speed (m/s downward) while gliding with 0 extra lift.")]
    public float glideBaseSinkSpeed = 0.9f;

    [Tooltip("Extra upward accel at max speed & max pitch.")]
    public float glideMaxExtraLift = 6f;

    [Tooltip("How fast vertical velocity moves toward glide target (m/s^2).")]
    public float glideVerticalAdjustSpeed = 9f;

    [Header("Wing Angle Control (Pitch from hand angle)")]
    [Tooltip("Max pitch angle in degrees (nose up/down).")]
    public float maxPitchAngle = 25f;

    [Tooltip("How much hand angle affects pitch. Higher = more sensitive.")]
    public float pitchSensitivity = 1.2f;

    [Tooltip("Reference hand height for neutral pitch (meters from body center).")]
    public float neutralHandHeight = 0.0f;

    [Tooltip("Smoothing for pitch from hand angle (higher = snappier).")]
    public float pitchSmoothing = 8f;

    [Header("Glide Forward & Climb/Dive")]
    [Tooltip("Target forward speed while gliding (m/s).")]
    public float glideTargetForwardSpeed = 5.5f;

    [Tooltip("How fast forward speed adjusts toward target (m/s^2).")]
    public float glideForwardAccel = 12f;

    [Tooltip("Minimum forward speed to maintain (prevents stall).")]
    public float glideMinForwardSpeed = 2.0f;

    [Tooltip("Lift multiplier based on forward speed and pitch angle.")]
    public float glideLiftMultiplier = 1.5f;

    [Header("Glide Head Tilt Control")]
    [Tooltip("How much head roll (tilt left/right) affects lateral movement in glide.")]
    public float glideHeadTiltSensitivity = 0.15f;

    [Tooltip("Max head roll angle to consider for lateral movement (degrees).")]
    public float glideMaxHeadRollAngle = 45f;

    [Header("Landing Control")]
    [Tooltip("Extra downward speed when hands are low (for controlled landing).")]
    public float landingExtraSinkSpeed = 2.0f;

    [Tooltip("Hand height threshold for landing mode (negative = below body center).")]
    public float landingHandHeightThreshold = -0.2f;

    [Header("Stroke Thrust (flap forward/back)")]
    [Tooltip("Forward acceleration per 1 m/s backward hand stroke.")]
    public float backStrokeThrustPerSpeed = 6f;

    [Tooltip("Backward acceleration per 1 m/s forward hand stroke (brake).")]
    public float forwardStrokeBrakePerSpeed = 3f;

    [Tooltip("Minimum absolute forward/back speed to consider stroke.")]
    public float minStrokeSpeed = 0.3f;

    [Header("Virtual Roll From Hands")]
    [Tooltip("Max virtual roll angle in degrees (bank left/right).")]
    public float maxRollAngle = 35f;

    [Tooltip("Hand height difference for max roll.")]
    public float handHeightDiffForMaxRoll = 0.4f;

    [Tooltip("Smoothing for virtual roll (higher = snappier).")]
    public float rollSmoothing = 6f;

    [Header("Banked Turn (Glide lateral movement)")]
    [Tooltip("How much roll angle causes lateral drift (m/s per degree of roll).")]
    public float glideLateralDriftStrength = 0.08f;

    [Tooltip("How much roll angle causes yaw turn (degrees/s per degree of roll).")]
    public float glideBankedTurnStrength = 1.2f;
}

