using System.Collections.Generic;
using UnityEngine;

/// <summary>What the third umpire looks at: part of the play (Time.time), from one fixed camera, slowly.</summary>
public struct ReviewShot
{
    public float from, to, speed;
    public Vector3 eye, at;
    public float fov;

    /// Before the bails came off, and after: it stops on that instant, which is what decides it.
    private const float Before = 0.75f, After = 0.05f, Slow = 0.28f;
    /// The camera: this far to the side of the pitch and up, level with the popping crease (m).
    private const float Aside = 8f, High = 1.2f, Fov = 22f;

    /// Side-on at the popping crease of the end where the stumps have just been broken, from the side
    /// `side` (+1 or -1, world Z).
    public static ReviewShot AtCrease(bool strikersEnd, float brokenAt, float side)
    {
        float crease = strikersEnd ? BallDelivery.BatsmanStumpsX - BallDelivery.PoppingCreaseDistance
                                   : BallDelivery.BowlerStumpsX + BallDelivery.PoppingCreaseDistance;
        return new ReviewShot
        {
            from = brokenAt - Before, to = brokenAt + After, speed = Slow,
            eye = new Vector3(crease, High, Aside * side), at = new Vector3(crease, 0.55f, 0f), fov = Fov,
        };
    }
}

/// <summary>
/// The big screen during an appeal (Appeal): the third umpire's slow replay of a run out or stumping, and
/// ball tracking for an LBW. The one time the screen is up while the ball is live, since nothing happens
/// until the decision; it comes up by itself, in front of the player, and goes when the decision is made.
/// It plays the same recording as the ordinary replay, still being made as this is watched.
/// </summary>
public partial class CameraReplay
{
    [Tooltip("Ball tracking's lines (Review Track, placed by ReviewScreenBuilder).")]
    [SerializeField]
    private ReviewTrack track;

    /// What is on the screen now, for whoever shows it elsewhere (the laptop).
    public struct ReviewView
    {
        public ReviewShot shot;
        public bool tracking;
        public LbwCase lbw;
        public BallTracking read;
        public List<Vector3> path, ahead;
    }
    public static event System.Action<ReviewView> ReviewStarted;
    public static event System.Action ReviewEnded;

    /// Held on the last frame before the decision (s).
    private const float HoldLast = 1.6f;
    /// Ball tracking: how slowly it runs, from just before the release; then where the ball was going is
    /// drawn, and the three answers come up one by one (s after it hit the pad).
    public const float TrackLead = 0.15f, DrawAhead = 1.1f, PitchingAt = 0.4f, ImpactAt = 1.2f, WicketsAt = 2.2f;
    private const float TrackSpeed = 0.6f, TrackHold = 3.6f;
    /// Down the pitch from the broadcast camera's own place, closer than it films a delivery.
    private const float TrackFov = 4.2f;
    private const int PathPoints = 32;

    private bool reviewing;
    private ReviewView review;
    private float reviewCut = -1f;      // Time.time the reviewed play was over: the ordinary replay stops there
    private float heldFor;

    public bool Reviewing => reviewing;

    /// Show it. How long it takes in seconds; 0 when it was not recorded.
    public float ShowReview(ReviewShot s)
    {
        float takes = Begin(s);
        if (takes <= 0f)
            return 0f;
        overlay?.ShowReview("THIRD UMPIRE");
        track?.Clear();
        review = new ReviewView { shot = s };
        ReviewStarted?.Invoke(review);
        return takes + HoldLast;
    }

    /// Show where it pitched, where it hit him and where it was going.
    public float ShowTracking(in LbwCase c, in BallTracking read)
    {
        ShotRecording r = recorder != null ? recorder.Latest : null;
        if (r == null || !r.Released || broadcast == null)
            return 0f;
        Vector3 from = broadcast.Position;
        var s = new ReviewShot
        {
            from = r.StartedAt + r.ReleaseTime - TrackLead, to = c.struckAt, speed = TrackSpeed,
            eye = from, at = new Vector3(BallDelivery.BatsmanStumpsX - 3f, 0.55f, 0f), fov = TrackFov,
        };
        float takes = Begin(s);
        if (takes <= 0f)
            return 0f;
        var path = new List<Vector3>(PathPoints);
        for (int i = 0; i < PathPoints; i++)
            path.Add(r.BallAt(Mathf.Lerp(r.ReleaseTime, c.struckAt - r.StartedAt, i / (PathPoints - 1f))));
        review = new ReviewView { shot = s, tracking = true, lbw = c, read = read, path = path, ahead = new List<Vector3>(BodyContact.Ahead) };
        overlay?.ShowReview("REVIEW");
        track?.Set(path, review.ahead);
        ReviewStarted?.Invoke(review);
        return takes + TrackHold;
    }

    private float Begin(ReviewShot s)
    {
        if (!warmed || recorder == null)
            return 0f;
        ShotRecording r = recorder.Latest;
        if (r == null || !r.Released || r.Count < 2)
            return 0f;
        float a = Mathf.Max(0f, s.from - r.StartedAt), b = Mathf.Min(r.Duration, s.to - r.StartedAt);
        if (b - a < 0.15f)
            return 0f;
        StopDisplaying();
        actors = recorder.Actors;
        actors.RefreshLooks();
        HideOthersOnce();
        trail?.CopyLook(Main.Instance);
        shot = r;
        playFrom = playTime = a;
        playTo = b;
        heldFor = 0f;
        sixMetres = 0f;
        sinceRender = int.MaxValue - 1;
        reviewing = displaying = true;
        reviewCut = s.to + 1.2f;
        overlay?.Show(0f);
        PlaceScreen();
        Debug.Log($"[Replay] review, {b - a:F1} s at {s.speed:F2}");
        return (b - a) / s.speed;
    }

    /// The decision is made.
    public void EndReview()
    {
        if (!reviewing)
            return;
        reviewing = false;
        overlay?.HideReview();
        track?.Clear();
        StopDisplaying();
        ReviewEnded?.Invoke();
    }

    /// The review's own playing: once through, then held. True when this frame should be filmed.
    private bool AdvanceReview(float dt)
    {
        if (playTime < playTo)
        {
            playTime = Mathf.Min(playTime + dt * review.shot.speed, playTo);
            return Paced() || playTime >= playTo;
        }
        heldFor += dt;
        if (!review.tracking)
            return false;
        track?.Reveal(heldFor / DrawAhead);
        overlay?.ShowTracking(review.read, heldFor > PitchingAt, heldFor > ImpactAt, heldFor > WicketsAt);
        return Paced();
    }

    private void AimReview()
    {
        Transform mount = myCamera.transform;
        mount.SetPositionAndRotation(review.shot.eye, Quaternion.LookRotation(review.shot.at - review.shot.eye, Vector3.up));
        myCamera.fieldOfView = review.shot.fov;
        overlay?.FitTo(review.shot.fov);
        // The ball's path so far, behind the ball as it goes.
        if (review.tracking && track != null)
            track.Follow(Mathf.InverseLerp(shot.ReleaseTime, playTo, playTime));
    }

    /// In front of where he is looking, wherever the view is (RunView draws it back).
    private static bool GazePose(out Vector3 eye, out Vector3 forward)
    {
        Transform head = Camera.main.transform;
        eye = head.position;
        forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.left;
        return true;
    }
}
