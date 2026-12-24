using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Running between the wickets as the player sees it (2026-12-22). A run called, the view draws back
/// from the ball and a little higher, so both batters and where the ball has gone are in front of him;
/// when the running is done a short blink puts him back in his own eyes. The same whether he is on
/// strike or backing up.
///
/// The rig is only moved, never turned: he is already looking after the ball, and the view backs
/// away along that line. While he is out there his bat is off, and he is one of the two batters
/// (RunnerFigure); Head and BatPose say where that batter's are for whoever shows him from outside
/// (the replay, the bowler's laptop). For a player whom that makes unwell (GameSettings.RunCamera) the view
/// cuts there in a blink instead of gliding, or stays in his own eyes; gliding, its edges darken
/// (GameSettings.Vignette). Outside a career, a partner stands at the other end between runs.
/// </summary>
[DefaultExecutionOrder(-90)]   // after XRRigSetup, before anything that reads the head
public class RunView : MonoBehaviour
{
    public static RunView Instance { get; private set; }
    /// The view is drawn back (or on its way there or back).
    public static bool Away => Showing && Instance.camera != eRunCamera.Stay;
    /// The batters are being shown running, whether or not the view has gone with them.
    private static bool Showing => Instance != null && Instance.phase != Phase.Home;

    /// How far back from the middle of the pitch, and how much higher than his own eyes (m).
    private const float Back = 19f, Up = 5f;
    /// How far from where he is looking the view may back away toward (degrees).
    private const float MostOffGaze = 40f;
    private const float GlideTime = 0.8f, FadeTime = 0.15f, HoldTime = 0.08f;
    /// Out there this long after the running is done, and after a run out.
    private const float Linger = 0.5f, LingerOut = 1.6f;
    /// His own figure shows once the view is this far from where he stood (m).
    private const float ClearOfHim = 1.5f;
    /// The batters' lines, either side of the middle, and where they stand from the crease (m).
    private const float Lane = 1.35f, Inside = 0.15f;

    [SerializeField] private RunnerFigure striker;
    [SerializeField] private RunnerFigure nonStriker;
    [SerializeField] private TextMeshPro prompt;

    private enum Phase { Home, Out, There, Fading }

    private readonly ViewBlack black = new ViewBlack(), edges = new ViewBlack(ViewBlack.VignetteName);
    /// Chosen as the run is called, and kept until he is home.
    private eRunCamera camera;
    private readonly List<Renderer> hidden = new List<Renderer>();
    private Main main;
    private XRRigSetup rig;
    private Phase phase;
    private float since, doneAt;
    private Vector3 home, away;
    private int placed;
    private bool back;
    private float promptSince;

    private void Awake() => Instance = this;

    private IEnumerator Start()
    {
        // Main names itself as it starts, which is after this one.
        while (Main.Instance == null)
            yield return null;
        main = Main.Instance;
        rig = FindFirstObjectByType<XRRigSetup>();
        main.onGameStateChanged += OnState;
        prompt.gameObject.SetActive(false);
        // On only now: the replay's stand-ins are made as the scene starts, and these are recorded apart.
        yield return new WaitForSeconds(0.5f);
        BringOn();
    }

    private void OnDestroy()
    {
        if (main != null)
            main.onGameStateChanged -= OnState;
        black.Dispose();
        edges.Dispose();
        if (Instance == this)
            Instance = null;
    }

    private void BringOn()
    {
        int kit = CareerMatchSession.Active ? PartnerBatter.KitIndex() : TestLook.Applies ? PartnerKit.Whites : 0;
        foreach (RunnerFigure f in new[] { striker, nonStriker })
        {
            f.gameObject.SetActive(true);
            f.Dress(kit);
        }
        if (ShotRecorder.Instance != null)
            ShotRecorder.Instance.AddRunners(striker, nonStriker);
        Rest();
    }

    /// Between runs: a partner standing at the other end (a career has its own, PartnerBatter).
    private void Rest()
    {
        if (HUD.Instance != null)
        {
            striker.Be(HUD.Instance.CurrentBatsman);
            nonStriker.Be(HUD.Instance.CurrentRunner);
        }
        striker.Show(false);
        nonStriker.Show(!CareerMatchSession.Active);
        nonStriker.Stand(new Vector3(PartnerStance.NonStrikerX, 0f, PartnerStance.NonStrikerZ), Vector3.right);
    }

    private void OnState()
    {
        eGameState s = main.gameState;
        if (s != eGameState.InGame_SelectDelivery)
            return;
        // The next ball never starts from out there.
        if (phase != Phase.Home)
            ComeHome();
        if (striker.gameObject.activeSelf)
            Rest();   // a bowler of the other arm: his other side
    }

    // ---- Who is where, for anyone showing him from outside --------------------------------------------

    private RunnerFigure Player => PlayerEnd.NonStriker ? nonStriker : striker;

    /// The player's head as others should see it: his own, or his batter's while the view is away.
    public static void Head(Transform eye, out Vector3 position, out Quaternion rotation)
    {
        RunnerFigure p = Showing ? Instance.Player : null;
        position = p != null ? p.Eyes : eye.position;
        rotation = p != null ? p.transform.rotation : eye.rotation;
    }

    /// The player's bat, the same way.
    public static Transform BatPose(Transform own) => Showing ? Instance.Player.Bat : own;

    // ---- Each frame --------------------------------------------------------------------------------------

    private void LateUpdate()
    {
        RunPlay play = RunPlay.Instance;
        if (play == null || rig == null || !striker.gameObject.activeSelf)
            return;
        RunningRules rules = play.Rules;
        if (phase == Phase.Home && play.Live && rules.Running)
            GoOut();
        if (phase != Phase.Home)
        {
            if (phase != Phase.Fading || !back)
                PlaceBatters(rules, play.Live);
            MoveView(play, rules);
        }
        ShowPrompt(play, rules);
    }

    private void GoOut()
    {
        phase = Phase.Out;
        camera = GameSettings.RunCamera;
        since = Time.time;
        doneAt = -1f;
        placed = rig.Placed;
        home = rig.transform.position;
        Vector3 head = Camera.main.transform.position;
        Vector3 ball = main.theBall.transform.position;
        Vector3 toBall = new Vector3(ball.x, 0f, ball.z);
        // Hardly off the square yet: the way it is going.
        Vector3 going = main.theBallRigidBody.isKinematic ? Vector3.zero : main.theBallRigidBody.linearVelocity;
        going.y = 0f;
        if (toBall.magnitude < 14f && going.sqrMagnitude > 1f)
            toBall += going.normalized * 30f;
        if (toBall.sqrMagnitude < 1f)
            toBall = PlayerEnd.NonStriker ? Vector3.right : Vector3.left;
        // Along his own line of sight as near as that allows: both batters stay in front of him when
        // he has not turned after the ball yet.
        Vector3 gaze = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
        if (gaze.sqrMagnitude > 1e-3f)
            toBall = Vector3.RotateTowards(gaze.normalized, toBall.normalized, MostOffGaze * Mathf.Deg2Rad, 0f);
        Vector3 to = -toBall.normalized * Back;
        away = new Vector3(to.x - head.x, Up, to.z - head.z);
        Bat.ContactSuspended = true;
        hidden.Clear();
        if (camera == eRunCamera.Stay)
            away = Vector3.zero;
        else foreach (Renderer r in main.theBat.GetComponentsInChildren<Renderer>())
            if (r.enabled)
            {
                r.enabled = false;
                hidden.Add(r);
            }
        PartnerBatter partner = PartnerBatter.Instance;
        if (partner != null)
            partner.SetShown(false);
    }

    private void MoveView(RunPlay play, RunningRules rules)
    {
        // Put back at his end meanwhile (recentred): that is home.
        if (rig.Placed != placed)
        {
            ComeHome();
            return;
        }
        float t = Time.time - since;
        if (phase == Phase.Out || phase == Phase.There)
        {
            if (phase == Phase.Out)
                Leave(t);
            bool going = play.Live && (rules.Running || Appeal.Deciding);
            if (going)
                doneAt = -1f;
            else if (doneAt < 0f)
                doneAt = Time.time;
            if (doneAt >= 0f && Time.time - doneAt > (RunPlay.Out != eRunOut.NotOut ? LingerOut : Linger))
            {
                if (camera == eRunCamera.Stay)
                {
                    ComeHome();
                    return;
                }
                edges.Set(0f, edges.Ensure());
                phase = Phase.Fading;
                since = Time.time;
                back = false;
            }
            return;
        }
        // To black, home, and back.
        bool visible = black.Ensure();
        if (!back && t >= FadeTime)
        {
            back = true;
            SetView(0f);
            Settled();
        }
        black.Set(Blink(t), visible);
        if (t >= BlinkTime)
            ComeHome();
    }

    private const float BlinkTime = FadeTime * 2f + HoldTime;
    /// How dark a blink is `t` seconds into it.
    private static float Blink(float t) => t < FadeTime ? t / FadeTime : Mathf.Clamp01(1f - (t - FadeTime - HoldTime) / FadeTime);

    /// On the way out: at once for one who stays, in a blink, or gliding with the edges dark.
    private void Leave(float t)
    {
        if (camera == eRunCamera.Glide)
        {
            float along = Mathf.Clamp01(t / GlideTime);
            SetView(Mathf.SmoothStep(0f, 1f, along));
            if (GameSettings.Vignette)
                edges.Set(Mathf.Clamp01(Mathf.Sin(along * Mathf.PI) * 1.6f), edges.Ensure());
            if (along < 1f)
                return;
            edges.Set(0f, edges.Ensure());
        }
        else if (camera == eRunCamera.Blink)
        {
            bool visible = black.Ensure();
            if (t >= FadeTime)
                SetView(1f);
            black.Set(Blink(t), visible);
            if (t < BlinkTime)
                return;
        }
        phase = Phase.There;
    }

    private void SetView(float k)
    {
        rig.ViewLift = away.y * k;
        rig.transform.position = new Vector3(home.x + away.x * k, rig.transform.position.y, home.z + away.z * k);
        ShowPlayer((new Vector2(away.x, away.z) * k).magnitude > ClearOfHim);
    }

    /// His own figure, once the view is clear of it.
    private void ShowPlayer(bool clear) => Player.Show(clear);

    private void ComeHome()
    {
        if (rig.Placed == placed)
            SetView(0f);
        rig.ViewLift = 0f;
        black.Set(0f, black.Ensure());
        edges.Set(0f, edges.Ensure());
        phase = Phase.Home;
        Bat.ContactSuspended = PlayerEnd.NonStriker;
        foreach (Renderer r in hidden)
            if (r != null)
                r.enabled = true;
        hidden.Clear();
        Settled();
    }

    /// The runners gone and whoever stands there between balls back.
    private void Settled()
    {
        PartnerBatter partner = PartnerBatter.Instance;
        if (partner != null)
            partner.SetShown(true);
        Rest();
    }

    /// The two of them where the rules have them, each on his own side of the pitch.
    private void PlaceBatters(RunningRules rules, bool live)
    {
        float side = EndPose.NonStrikerSide;
        float speed = live && rules.Running ? Mathf.Abs(rules.Speed) : 0f;
        float k = rules.StrikerAlong;
        bool strikerAway = rules.Completed % 2 == 0 != (rules.Speed < 0f);   // toward the bowler's end
        Place(striker, k, -Lane * side, strikerAway, speed, rules.StrikerSliding);
        Place(nonStriker, 1f - k, Lane * side, !strikerAway, speed, rules.NonStrikerSliding);
        (PlayerEnd.NonStriker ? striker : nonStriker).Show(true);
        if (camera == eRunCamera.Stay)
        {
            Vector3 gap = Player.transform.position - Camera.main.transform.position;
            ShowPlayer(new Vector2(gap.x, gap.z).magnitude > ClearOfHim);
        }
    }

    private static void Place(RunnerFigure who, float along, float z, bool toBowler, float speed, bool sliding)
    {
        const float from = BallDelivery.BatsmanStumpsX - BallDelivery.PoppingCreaseDistance + Inside;
        const float to = BallDelivery.BowlerStumpsX + BallDelivery.PoppingCreaseDistance - Inside;
        who.Move(new Vector3(Mathf.Lerp(from, to, along), 0f, z), toBowler ? Vector3.left : Vector3.right, speed, Time.deltaTime, sliding);
    }

    // ---- The prompt ---------------------------------------------------------------------------------------

    private const float PromptAhead = 4f, PromptBelow = 1.2f, PromptBelowAway = 2.6f;

    private void ShowPrompt(RunPlay play, RunningRules rules)
    {
        bool running = play.Live && rules.Running, slide = play.SlideOn;
        bool show = !GameSettings.AutoRun && phase != Phase.Fading && (slide || (play.CanCall && (running || play.RunLooksOn)));
        if (show != prompt.gameObject.activeSelf)
        {
            prompt.gameObject.SetActive(show);
            promptSince = Time.time;
            if (show)
                Settle(1f);
        }
        if (!show)
            return;
        prompt.text = !running ? "<b>Right trigger</b>  run" : rules.GoingBack ? "<b>Right trigger</b>  run on"
                    : "<b>Left</b>  stop     <b>Right</b>  another";
        if (slide)
            prompt.text = "<color=#FFD34D><b>Push the bat in!</b></color>";
        else if (play.Overthrow)
            prompt.text = "<color=#FFD34D>Overthrow!</color>\n" + prompt.text;
        prompt.alpha = Mathf.Clamp01((Time.time - promptSince) / 0.15f);
        Settle(1f - Mathf.Exp(-6f * Time.deltaTime));
    }

    /// In front of him and below where he is looking, drifting after his head rather than fixed to it.
    private void Settle(float k)
    {
        Transform eye = Camera.main.transform;
        Vector3 ahead = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
        ahead = ahead.sqrMagnitude > 1e-3f ? ahead.normalized : Vector3.left;
        Vector3 at = eye.position + ahead * PromptAhead + Vector3.down * (phase == Phase.Home ? PromptBelow : PromptBelowAway);
        Transform t = prompt.transform;
        t.position = phase == Phase.Out ? at : Vector3.Lerp(t.position, at, k);
        t.rotation = Quaternion.LookRotation(t.position - eye.position);
    }
}
