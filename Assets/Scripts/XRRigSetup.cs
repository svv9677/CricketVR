using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Restores the two things OVRCameraRig used to do before the OVR -> Unity XR migration
/// deleted it:
///
///   (a) put the rig into a floor-relative tracking space, so the HMD reports the player's
///       real eye height above the physical floor, and
///   (b) drive the hand anchors (that half is restored by XRControllerTracker, one on each
///       of LeftHandAnchor / RightHandAnchor).
///
/// Without (a) the camera read a raw, unreferenced HMD pose, and the rig root had been
/// lifted to y = 2.65 to compensate - which left the player floating roughly a metre above
/// the 1.86 m fielders. With a floor origin the rig root belongs at y = 0 and every player
/// gets their own correct height for free.
/// </summary>
[DefaultExecutionOrder(-100)]
public class XRRigSetup : MonoBehaviour
{
    [Tooltip("Eye height used when there is no headset (plain Editor play mode) or when the " +
             "runtime cannot give us a floor-relative origin, so the Game view roughly matches " +
             "what the player sees on device.")]
    [SerializeField] private float fallbackEyeHeight = 1.7f;

    [Tooltip("The head/eye transform. Defaults to Camera.main's transform.")]
    [SerializeField] private Transform cameraTransform;

    [Tooltip("Frames to keep retrying for an XR input subsystem before giving up and using " +
             "the fallback height. Subsystems are not always running on the first Start().")]
    [SerializeField] private int subsystemRetryFrames = 120;

    private static readonly List<XRInputSubsystem> Subsystems = new List<XRInputSubsystem>();

    /// True once a floor-relative tracking origin is in effect.
    public bool HasFloorOrigin { get; private set; }

    private bool _applyFallbackEachFrame;

    private void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        // Start in the fallback so the very first frame is never rendered from the floor.
        _applyFallbackEachFrame = true;
    }

    private void Update()
    {
        if (!HasFloorOrigin && subsystemRetryFrames > 0)
        {
            subsystemRetryFrames--;
            if (TryApplyFloorTrackingOrigin())
            {
                HasFloorOrigin = true;
                _applyFallbackEachFrame = false;
                Debug.Log("[XRRigSetup] Floor tracking origin active; eye height is the player's own.");
            }
        }
    }

    private void LateUpdate()
    {
        // Runs after TrackedPoseDriver. With no device the driver leaves the transform alone,
        // so holding the camera at a sensible eye height here keeps Editor play usable.
        if (_applyFallbackEachFrame && cameraTransform != null)
        {
            Vector3 p = cameraTransform.localPosition;
            p.y = fallbackEyeHeight;
            cameraTransform.localPosition = p;
        }
        PlaceAtCreaseWhenReady();
        // The session's height adjustment (Settings > View & Comfort), on top of the floor.
        Vector3 root = transform.position;
        root.y = _floorY + GameSettings.CameraHeight + ViewLift;
        transform.position = root;
    }

    // ---- Standing at the crease ---------------------------------------------------------------

    [Tooltip("Where the player's head is put: at the batting crease, on the middle-stump line.")]
    [SerializeField] private Vector2 creaseHeadXZ = new Vector2(BallDelivery.BatsmanStumpsX - 0.95f, 0f);

    [Tooltip("Somewhere else to stand, facing its way, in a scene with no batter's crease (the bowler in a headset). Its height is the rig's own.")]
    [SerializeField] private Transform standAt;

    /// Metres the view is lifted above his own eyes while the batters run (RunView).
    public float ViewLift { get; set; }
    /// Goes up each time he is put at an end, so RunView knows it was not the one to move him.
    public int Placed { get; private set; }

    private float _floorY;
    private bool _placed;
    private int _placeDelayFrames = 3;
    private bool _subscribed;

    private void Start()
    {
        _floorY = transform.position.y;
    }

    private void OnDisable()
    {
        if (!_subscribed)
            return;
        SubsystemManager.GetSubsystems(Subsystems);
        foreach (XRInputSubsystem s in Subsystems)
            s.trackingOriginUpdated -= OnTrackingOriginUpdated;
        _subscribed = false;
    }

    /// The player stands still at the crease: wherever they are in their room, the rig is moved
    /// and turned so their head is on the crease, with the room's saved down-the-pitch (RoomFacing)
    /// facing the bowler. Done once the headset is tracking, and again whenever it is recentred
    /// (the Oculus button held), which first takes a new down-the-pitch from the head.
    private void PlaceAtCreaseWhenReady()
    {
        if (!_subscribed)
        {
            SubsystemManager.GetSubsystems(Subsystems);
            foreach (XRInputSubsystem s in Subsystems)
            {
                s.trackingOriginUpdated += OnTrackingOriginUpdated;
                _subscribed = true;
            }
        }
        _recentre.Note(HasFloorOrigin || subsystemRetryFrames <= 0, Time.frameCount);
        // After a recentre, Splash included: down the pitch is where the head points now. Tried
        // each frame until he is not looking straight up or down, then placed (again) with it.
        if (_recentre.RecapturePending && cameraTransform != null
            && RoomFacing.Capture(transform, cameraTransform, out _))
        {
            RoomSpot.Capture(transform, cameraTransform);
            _recentre.Captured();
            _placed = false;
        }
        if (standAt != null)
        {
            if (!_placed && cameraTransform != null && _placeDelayFrames-- <= 0)
                PlaceAtStand();
            return;
        }
        // Splash has no crease, just the menu: the room's down-the-pitch is turned to face it once.
        if (!_placed && cameraTransform != null && Main.Instance == null)
        {
            if (_placeDelayFrames-- <= 0)
                FaceMenu();
            return;
        }
        // Only in a match (CricketVR, Nets).
        if (_placed || cameraTransform == null || Main.Instance == null)
            return;
        // A few frames in, so the first tracked head pose is in.
        if (_placeDelayFrames-- > 0)
            return;
        PlaceAtCrease();
    }

    /// A recentre redraws tracking space under the headset, so the saved direction no longer
    /// points where it did in the room: take a new one, and place again. Not while the origin is
    /// still settling after a load (RecentreGate).
    private void OnTrackingOriginUpdated(XRInputSubsystem subsystem)
    {
        _placed = false;
        _recentre.OnOriginUpdated(Time.frameCount);
    }

    private readonly RecentreGate _recentre = new RecentreGate();

    /// The settings' "Recentre at the crease": back onto the saved anchor - the room's spot on this
    /// end's spot, its down-the-pitch facing the far end - exactly as every scene and end places
    /// him. It used to take a new anchor from wherever he stood and looked, so each press moved the
    /// ground under him (2026-11-06: "it should be centering to the actual boundaries and the
    /// previous saved thing"). A new anchor is the Oculus button's (held), as before.
    public void RecentreHere() => PlaceAtCrease();

    /// Splash: the wall the player bats facing (RoomFacing) faces the menu, so after a match he
    /// finds it in front of him rather than beside or behind him, and his room spot is on the
    /// dressing room's middle. Nothing saved yet (first launch): left as the headset has it.
    private void FaceMenu()
    {
        _placed = true;
        if (!RoomFacing.TryLoad(out float saved) || !MenuLayout.TryGet(MenuLayout.Menu, out Vector3 spot, out _))
            return;
        Vector3 head = cameraTransform.position;
        // He stands on his room spot (RoomSpot) in the middle of the dressing room, the world
        // origin, as at the crease: the menu is the same distance in front of him every time.
        Vector3 toMenu = Vector3.ProjectOnPlane(spot, Vector3.up);
        if (toMenu.sqrMagnitude < 1e-4f)
            return;
        Vector2 headSpot = RoomSpot.OfHead(transform, cameraTransform);
        Vector2 roomSpot = RoomSpot.Choose(RoomSpot.TryLoad(out Vector2 savedSpot), savedSpot, headSpot, out bool spotFromHead);
        if (spotFromHead)
            RoomSpot.Save(roomSpot);
        RoomFacing.Place(transform, cameraTransform, saved, toMenu.normalized, new Vector2(head.x, head.z));
        RoomSpot.Slide(transform, roomSpot, Vector2.zero);
    }

    /// On `standAt`, the room's down-the-pitch turned to the way it faces; as Splash, his room spot on it.
    private void PlaceAtStand()
    {
        _placed = true;
        Vector2 spot = new Vector2(standAt.position.x, standAt.position.z);
        if (!RoomFacing.TryLoad(out float saved) && !RoomFacing.TryHeadTrackingYaw(transform, cameraTransform, out saved))
        {
            RoomFacing.Slide(transform, cameraTransform, spot);
            return;
        }
        Vector2 headSpot = RoomSpot.OfHead(transform, cameraTransform);
        RoomFacing.Place(transform, cameraTransform, saved, standAt.forward, spot);
        RoomSpot.Slide(transform, RoomSpot.Choose(RoomSpot.TryLoad(out Vector2 savedSpot), savedSpot, headSpot, out _), spot);
    }

    /// The player at this end (career, watching his partner: NonStrikerView), placed now.
    public void PlaceAtEnd(bool nonStriker)
    {
        PlayerEnd.Set(nonStriker);
        PlaceAtCrease();
    }

    /// Where the head goes at each end, and the way it faces: the bowler (down -X) at the crease;
    /// the batter (up +X) from the non-striker's spot.
    private Vector2 EndHeadXZ => PlayerEnd.NonStriker ? EndPose.NonStrikerHeadXZ : creaseHeadXZ;
    private static Vector3 EndFacing => PlayerEnd.NonStriker ? Vector3.right : Vector3.left;

    /// Turn the rig about the head so the room's down-the-pitch (RoomFacing) faces the bowler
    /// (down -X), then slide it so the head is over the crease - or, at the non-striker's end
    /// (PlayerEnd), faces the batter from the non-striker's spot. The same wall of the room is the
    /// far end at both ends and in every scene, wherever the head happens to be looking now. The
    /// first placement ever takes down-the-pitch from the head (the old behaviour, once). A
    /// recentre keeps the end. What lands on the spot is the room's saved crease spot (RoomSpot),
    /// not the head: stepping aside in the room is stepping aside at the crease, at either end.
    public void PlaceAtCrease()
    {
        if (cameraTransform == null)
            return;
        bool hasSaved = RoomFacing.TryLoad(out float saved);
        bool headHasYaw = RoomFacing.TryHeadTrackingYaw(transform, cameraTransform, out float headYaw);
        if (RoomFacing.Choose(hasSaved, saved, headHasYaw, headYaw, out float roomYaw, out bool fromHead))
        {
            if (fromHead)
                RoomFacing.Save(roomYaw);
            RoomFacing.Place(transform, cameraTransform, roomYaw, EndFacing, EndHeadXZ);
            // The room's crease spot, not the head, onto the end's spot (RoomSpot).
            Vector2 headSpot = RoomSpot.OfHead(transform, cameraTransform);
            bool hasSpot = RoomSpot.TryLoad(out Vector2 savedSpot);
            Vector2 spot = RoomSpot.Choose(hasSpot, savedSpot, headSpot, out bool spotFromHead);
            if (spotFromHead || fromHead)
                RoomSpot.Save(spot);
            RoomSpot.Slide(transform, spot, EndHeadXZ);
        }
        else
            RoomFacing.Slide(transform, cameraTransform, EndHeadXZ); // looking straight down, nothing saved: just move
        _placed = true;
        Placed++;
    }

    /// <summary>
    /// Ask every running XR input subsystem for a floor-relative origin. Returns false when
    /// no subsystem is running yet, or when none of them accepted the request.
    /// </summary>
    private bool TryApplyFloorTrackingOrigin()
    {
        SubsystemManager.GetSubsystems(Subsystems);
        if (Subsystems.Count == 0)
            return false;

        bool applied = false;
        for (int i = 0; i < Subsystems.Count; i++)
        {
            XRInputSubsystem subsystem = Subsystems[i];
            if (subsystem == null || !subsystem.running)
                continue;

            TrackingOriginModeFlags supported = subsystem.GetSupportedTrackingOriginModes();

            if ((supported & TrackingOriginModeFlags.Floor) != 0)
            {
                if (subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor))
                    applied = true;
                else
                    Debug.LogWarning("[XRRigSetup] Floor origin is supported but TrySetTrackingOriginMode failed.");
            }
            else if (supported != TrackingOriginModeFlags.Unknown)
            {
                // Device-relative runtime: the HMD reports ~0 at eye level, so the fallback
                // height is the correct behaviour rather than a degraded one.
                Debug.LogWarning("[XRRigSetup] Runtime has no floor origin; holding a fixed eye height of "
                                 + fallbackEyeHeight + " m.");
            }
        }
        return applied;
    }

    /// <summary>Re-centre the player's forward direction and position on the rig origin.</summary>
    public void Recenter()
    {
        SubsystemManager.GetSubsystems(Subsystems);
        for (int i = 0; i < Subsystems.Count; i++)
            if (Subsystems[i] != null && Subsystems[i].running)
                Subsystems[i].TryRecenter();
    }
}
