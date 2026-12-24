using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// VR-side match bridge active in CricketVR.unity during a Local Pass-and-Play match.
    /// - Receives field placements, bowler picks, and locked deliveries from the WebGL laptop.
    /// - Coordinates dual-ready handshake (Bowler locked delivery + VR Batter pressed Ready/A).
    /// - Streams compact binary telemetry (30–60 Hz during play, 6 Hz idle) to drive the WebGL
    ///   BroadcastCamera without rendering a second camera on Meta Quest.
    /// - Manages Innings 1 -> Player Swap -> Innings 2 -> Optional Super Over -> Rematch flow.
    /// </summary>
    [DefaultExecutionOrder(1050)] // After FielderLook (900) and ShotRecorder (1000) so all bones are in final pose.
    public sealed class LocalMatchVRBridge : MonoBehaviour
    {
        private const string MatchScene = "CricketVR";
        private const string HomeScene = "Splash";
        private const string CardResource = "Prefabs/UI/ResultCard";
        private const float LiveTelemetryInterval = 1f / 40f;   // 40 Hz while ball is live for smooth WebGL playback
        // 30 Hz between balls. At 10 Hz the batter's bat and head reached the browser as ten straight-line
        // segments a second, which looked choppy on the live view while the bowler was choosing a ball.
        private const float IdleTelemetryInterval = 1f / 30f;

        public static LocalMatchVRBridge Instance { get; private set; }
        public static bool AllowStartBallNow { get; private set; }

        private struct CachedActorRig
        {
            public Transform root;
            public Transform visible;
            public Transform[] bones;
            public byte role;
        }

        private LocalMatchClient client;
        private readonly LocalTelemetryFrame frame = new LocalTelemetryFrame();
        private readonly List<Transform> stumpPieces = new List<Transform>();
        private readonly List<AnimatedFielder> fielders = new List<AnimatedFielder>();
        private readonly List<CachedActorRig> cachedActors = new List<CachedActorRig>(LocalTelemetryFrame.MaxActors);
        private readonly Dictionary<Transform, Transform[]> actorBonesCache = new Dictionary<Transform, Transform[]>();
        private int aiDeliverySeq;
        private float nextTelemetryAt;
        private float ballStartedAt;
        private bool ballHasContact;
        private float ballContactTime;
        private Vector3 ballContactPoint;
        private bool ballReleased;
        private int lastRuns, lastWickets, lastLegal, lastOvers;
        private int foursThisInnings, sixesThisInnings;
        private bool scoredThisBall;
        private BallOutcome lastOutcome;
        private bool awaitingNextBallScore;

        // Swap / Innings Break / Super Over / Result world-space card
        private GameObject card;
        private TMP_Text cardHeading, cardBody, cardButtonLabel;
        private Vector3 cardBaseScale;
        private float cardShownAt;
        private bool vrInningsReady;
        private bool webInningsReady;
        private bool leaving;
        /// Waiting for the other headset to take over the batting, since when (HandOver).
        private float handingSince = -1f;
        private const float HandOverWithin = 8f;
        /// What the bowler asked for, for his report, once the ball is scored and PendingDelivery is gone.
        private LocalDeliveryCommand bowled;
        private eBowlerKind bowledKind;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void HookSceneLoad()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            AllowStartBallNow = false;
            if (LocalMatchSession.IsWebClient)
                return;
            // Leaving CricketVR for Splash (Pause -> Main Menu, Settings -> Exit, etc.) or Nets must
            // tear down the Local Match session so Quick Play and Career never stay stuck waiting for a bowler.
            if (scene.name != MatchScene)
            {
                if (LocalMatchSession.Active)
                    LocalMatchSession.LeaveAndClear();
                return;
            }
            if (!LocalMatchSession.Active)
                return;
            if (FindFirstObjectByType<LocalMatchVRBridge>() != null)
                return;
            var go = new GameObject("LocalMatchVRBridge");
            go.AddComponent<LocalMatchVRBridge>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (!LocalMatchSession.Active || LocalMatchSession.IsWebClient)
            {
                enabled = false;
                return;
            }

            // Human bowler owns the field and deliveries unless AI Bowling mode is enabled.
            ApplyAiBowlingMode(LocalMatchSession.AiBowling, pushState: false);

            client = LocalMatchClient.Ensure();
            client.Connected += OnConnected;
            client.Disconnected += OnDisconnected;
            client.MessageReceived += OnMessage;

            if (Main.Instance != null)
                Main.Instance.onGameStateChanged += OnGameState;
            HUD.BallScored += OnBallScored;
            HUD.Retired += OnRetired;
            BallFeed.Faced += OnFaced;
            Bat.ShotStruck += OnShotStruck;
            Appeal.Shown += OnAppeal;
            CameraReplay.ReviewStarted += OnReviewStarted;
            CameraReplay.ReviewEnded += OnReviewEnded;

            CacheSceneActors();

            // Sync match state & starting bowler/field.
            LocalMatchState st = LocalMatchSession.Machine.State;
            if ((eLocalPhase)st.phase == eLocalPhase.Lobby)
                LocalMatchSession.Machine.BeginInnings();

            if (HUD.Instance != null)
            {
                HUD.Instance.TotalOvers = st.totalOvers;
                HUD.Instance.SelectBowlerByIndex(st.currentBowlerIndex);
                RememberScore(HUD.Instance);
            }

            if (LocalMatchSession.PendingField != null)
                ApplyField(LocalMatchSession.PendingField, instant: true);

            LocalMatchSession.BatterReadyForBall = false;
            LocalMatchSession.BowlerLockedBall = LocalMatchSession.PendingDelivery != null;

            // Taking over from the other headset, the bowler may have come in while this scene was loading.
            client.Send(new LocalWireMessage { type = "hello", build = LocalVersion.Current });
            PushMatchState();
        }

        private void OnDestroy()
        {
            AllowStartBallNow = false;
            BowlingAttack.LocalDeliveryOverride = null;
            if (LocalMatchSession.Active)
                FieldCaptain.Suspended = false;

            if (client != null)
            {
                client.Connected -= OnConnected;
                client.Disconnected -= OnDisconnected;
                client.MessageReceived -= OnMessage;
            }
            if (Main.Instance != null)
                Main.Instance.onGameStateChanged -= OnGameState;
            HUD.BallScored -= OnBallScored;
            HUD.Retired -= OnRetired;
            BallFeed.Faced -= OnFaced;
            Bat.ShotStruck -= OnShotStruck;
            Appeal.Shown -= OnAppeal;
            CameraReplay.ReviewStarted -= OnReviewStarted;
            CameraReplay.ReviewEnded -= OnReviewEnded;

            if (Instance == this)
                Instance = null;
        }

        private void CacheSceneActors()
        {
            fielders.Clear();
            foreach (AnimatedFielder f in AnimatedFielder.All)
                if (f != null && !f.IsBowler && f.isActiveAndEnabled && f.gameObject.activeInHierarchy)
                    fielders.Add(f);
            fielders.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            stumpPieces.Clear();
            // Batting end first, as the browser's scene lists them (LocalMatchSceneBuilder).
            Stumps[] ends = FindObjectsByType<Stumps>(FindObjectsSortMode.None);
            System.Array.Sort(ends, (a, b) => b.transform.position.x.CompareTo(a.transform.position.x));
            foreach (Stumps stumps in ends)
            {
                foreach (Rigidbody rb in stumps.GetComponentsInChildren<Rigidbody>(true))
                    if (stumpPieces.Count < LocalTelemetryFrame.MaxStumps)
                        stumpPieces.Add(rb.transform);
            }

            RebuildCachedActors();
        }

        private void RebuildCachedActors()
        {
            cachedActors.Clear();
            if (AnimatedBowler.Instance != null && cachedActors.Count < LocalTelemetryFrame.MaxActors)
                AddCachedActor(AnimatedBowler.Instance.transform, 0);
            if (Main.Instance != null && Main.Instance.theKeeper != null && cachedActors.Count < LocalTelemetryFrame.MaxActors)
                AddCachedActor(Main.Instance.theKeeper.transform, 1);
            for (int i = 0; i < fielders.Count && cachedActors.Count < LocalTelemetryFrame.MaxActors; i++)
                if (fielders[i] != null)
                    AddCachedActor(fielders[i].transform, 2);
        }

        private void AddCachedActor(Transform root, byte role)
        {
            Transform vis = ResolveVisibleRig(root);
            cachedActors.Add(new CachedActorRig
            {
                root = root,
                visible = vis,
                bones = ResolveBones(vis, null),
                role = role,
            });
        }

        private void ApplyAiBowlingMode(bool enabled, bool pushState)
        {
            LocalMatchSession.AiBowling = enabled;
            FieldCaptain.Suspended = !enabled;
            BowlingAttack.LocalDeliveryOverride = enabled ? null : BuildLockedDelivery;
            if (enabled)
            {
                LocalMatchSession.PendingDelivery = null;
                LocalMatchSession.BowlerLockedBall = false;
                NoBalls.ForceNext = false;
            }
            if (LocalMatchSession.Machine != null)
            {
                LocalMatchSession.Machine.State.aiBowling = enabled;
                if (HUD.Instance != null)
                    LocalMatchSession.Machine.State.currentBowlerIndex = HUD.Instance.NextBowlerIndex;
            }
            if (pushState)
                PushMatchState();
            if (enabled)
                TryLaunchDelivery();
        }

        // ---- Dual-Ready Handshake ------------------------------------------------------------------

        public static void OnBatterPressedReady()
        {
            if (Instance != null)
                Instance.HandleBatterReady();
        }

        private void HandleBatterReady()
        {
            if (LocalMatchSession.InningsSwapPending)
                return;
            if (LocalMatchSession.BatterReadyForBall)
                return;
            LocalMatchSession.BatterReadyForBall = true;
            client?.Send(new LocalWireMessage
            {
                type = "batter_ready",
                ready = true,
                battingHand = (int)(Main.Instance != null ? Main.Instance.BattingStyle : GameSettings.BattingStyle),
            });
            TryLaunchDelivery();
        }

        private void TryLaunchDelivery()
        {
            Main main = Main.Instance;
            if (main == null || main.gameState != eGameState.InGame_Ready)
                return;

            if (LocalMatchSession.AiBowling)
            {
                if (!LocalMatchSession.BatterReadyForBall)
                    return;

                LocalMatchSession.BatterReadyForBall = false;
                LocalMatchSession.BowlerLockedBall = false;
                LocalMatchSession.PendingDelivery = null;
                scoredThisBall = false;
                awaitingNextBallScore = true;
                ballStartedAt = Time.time;
                ballHasContact = false;
                ballReleased = false;
                NoBalls.ForceNext = false;
                bowled = null;

                int bowlerIdx = HUD.Instance != null ? HUD.Instance.NextBowlerIndex : 0;
                bool rtw = AnimatedBowler.Instance != null && AnimatedBowler.Instance.RoundTheWicket;
                aiDeliverySeq++;

                client?.Send(new LocalWireMessage
                {
                    type = "ball_started",
                    seq = aiDeliverySeq,
                    bowlerIndex = bowlerIdx,
                    roundTheWicket = rtw,
                    aiBowling = true,
                });

                AllowStartBallNow = true;
                try
                {
                    main.StartNextBall();
                }
                finally
                {
                    AllowStartBallNow = false;
                }
                return;
            }

            if (!LocalMatchSession.BatterReadyForBall || !LocalMatchSession.BowlerLockedBall || LocalMatchSession.PendingDelivery == null)
                return;

            LocalMatchSession.BatterReadyForBall = false;
            LocalMatchSession.BowlerLockedBall = false;
            scoredThisBall = false;
            awaitingNextBallScore = true;
            ballStartedAt = Time.time;
            ballHasContact = false;
            ballReleased = false;

            LocalDeliveryCommand cmd = LocalMatchSession.PendingDelivery;
            if (HUD.Instance != null)
                HUD.Instance.SelectBowlerByIndex(cmd.bowlerIndex);
            bowled = cmd;
            bowledKind = HUD.Instance != null && HUD.Instance.CurrentBowler != null ? HUD.Instance.CurrentBowler.Kind : eBowlerKind.Fast;
            if (AnimatedBowler.Instance != null)
                AnimatedBowler.Instance.RoundTheWicket = cmd.roundTheWicket;
            NoBalls.ForceNext = cmd.isNoBall;

            client?.Send(new LocalWireMessage
            {
                type = "ball_started",
                seq = cmd.seq,
                bowlerIndex = cmd.bowlerIndex,
                roundTheWicket = cmd.roundTheWicket,
            });

            AllowStartBallNow = true;
            try
            {
                main.StartNextBall();
            }
            finally
            {
                AllowStartBallNow = false;
            }
        }

        private BowlingParams BuildLockedDelivery(HUD hud, BowlingProfileManager profiles)
        {
            LocalDeliveryCommand cmd = LocalMatchSession.PendingDelivery;
            if (cmd == null)
            {
                eBowlerKind fallbackKind = hud != null && hud.CurrentBowler != null ? hud.CurrentBowler.Kind : eBowlerKind.Fast;
                return BowlingAttack.MakeDelivery(fallbackKind, SpecialBallTracker.BaseDelivery(fallbackKind), profiles);
            }

            eBowlerKind kind = hud != null && hud.CurrentBowler != null ? hud.CurrentBowler.Kind : eBowlerKind.Fast;
            eDelivery delivery = (eDelivery)cmd.delivery;
            float pitchX = cmd.pitchX + cmd.scatterPitch;
            float lineZ = cmd.lineZ + cmd.scatterLine;
            BowlingParams p = BowlingAttack.MakeLocalDelivery(kind, delivery, pitchX, lineZ, cmd.speedNorm, profiles);
            // A tired man is slower (BowlerSpell). An older page would not know why, so not for one.
            if (LocalMatchSession.BowlerCanAppeal && LocalMatchSession.Machine != null)
                p.speedX *= BowlerSpell.Pace(LocalMatchSession.Machine.State.energy, cmd.bowlerIndex);
            return p;
        }

        // ---- Network Messages from WebGL Bowler ----------------------------------------------------

        private void OnConnected()
        {
            if (string.IsNullOrEmpty(LocalMatchSession.RoomCode))
                return;
            // Re-attach to room seamlessly after Quest headset sleep / wake.
            client.Send(new LocalWireMessage
            {
                type = "join_room",
                code = LocalMatchSession.RoomCode,
                role = "vr",
            });
            client.Send(new LocalWireMessage { type = "hello", build = LocalVersion.Current });
            PushMatchState();
        }

        private void OnDisconnected()
        {
            Debug.Log("[LocalMatchVRBridge] Relay disconnected; waiting for auto-reconnect.");
        }

        private void OnMessage(LocalWireMessage msg)
        {
            switch (msg.type)
            {
                case "field_update":
                    if (msg.field != null)
                    {
                        LocalMatchSession.PendingField = msg.field;
                        ApplyField(msg.field, instant: false);
                    }
                    break;

                case "bowler_selected":
                    if (LocalMatchSession.Machine != null)
                        LocalMatchSession.Machine.State.currentBowlerIndex = msg.bowlerIndex;
                    if (HUD.Instance != null)
                        HUD.Instance.SelectBowlerByIndex(msg.bowlerIndex);
                    if (AnimatedBowler.Instance != null)
                        AnimatedBowler.Instance.RoundTheWicket = msg.roundTheWicket;
                    break;

                case "ai_bowling":
                    ApplyAiBowlingMode(msg.aiBowling, pushState: true);
                    break;

                case "delivery_locked":
                    if (!LocalMatchSession.AiBowling && msg.delivery != null)
                    {
                        LocalMatchSession.PendingDelivery = msg.delivery;
                        LocalMatchSession.BowlerLockedBall = true;
                        LocalMatchSession.RoundTheWicketNext = msg.delivery.roundTheWicket;
                        if (LocalMatchSession.Machine != null)
                            LocalMatchSession.Machine.State.currentBowlerIndex = msg.delivery.bowlerIndex;
                        TryLaunchDelivery();
                    }
                    break;

                case "peer_status":
                    // The page reloaded: it does not know this headset yet.
                    if (msg.role == "web" && msg.connected)
                        client.Send(new LocalWireMessage { type = "hello", build = LocalVersion.Current });
                    break;

                case "review_request":
                    if (!LocalMatchSession.AiBowling)
                        Appeal.Ask(eReviewSide.Fielding);
                    break;

                case "howzat":
                    if (!LocalMatchSession.AiBowling)
                    {
                        string no = BodyContact.BowlerAppeals();
                        if (no.Length > 0)
                            client.Send(new LocalWireMessage { type = "appeal", review = new LocalReview { title = "NO APPEAL", caption = no } });
                    }
                    break;

                case "swap_roles_ok":
                    // The other headset has the batting; this one goes to its place, with its claim on it.
                    if (handingSince >= 0f)
                    {
                        handingSince = -1f;
                        LocalMatchSession.BecomeBowler(msg.reason);
                        client.Disconnect();
                        SceneFader.Load(HeadsetBowler.SceneName);
                    }
                    break;

                case "throw_end":
                    if (!LocalMatchSession.AiBowling)
                        RunPlay.CallThrow(msg.strikersEnd);
                    break;

                case "innings_ready":
                    webInningsReady = msg.ready;
                    if (LocalMatchSession.Machine != null)
                        LocalMatchSession.Machine.State.webReadyForInnings = webInningsReady;
                    RefreshSwapCard();
                    TryAdvanceAfterSwap();
                    break;

                case "super_over_choice":
                    if (LocalMatchSession.Machine != null && (eLocalPhase)LocalMatchSession.Machine.State.phase == eLocalPhase.SuperOverBreak)
                    {
                        if (msg.ready)
                        {
                            LocalMatchSession.Machine.StartSuperOver();
                            ReloadForNextInnings();
                        }
                        else
                        {
                            LocalMatchSession.Machine.DeclineSuperOver();
                            PushMatchState();
                            ShowSwapOrEndCard();
                        }
                    }
                    break;

                case "rematch":
                    if (LocalMatchSession.Machine != null)
                    {
                        LocalMatchSession.Machine.ResetMatch(msg.swapSides);
                        LocalMatchSession.Machine.BeginInnings();
                        ReloadForNextInnings();
                    }
                    break;
            }
        }

        private void ApplyField(LocalFieldUpdate field, bool instant)
        {
            if (field == null || field.xs == null || field.zs == null)
                return;
            if (fielders.Count == 0)
                CacheSceneActors();
            if (fielders.Count == 0)
                return;

            var free = new List<AnimatedFielder>(fielders);
            int n = Mathf.Min(field.xs.Length, field.zs.Length);
            for (int i = 0; i < n && free.Count > 0; i++)
            {
                Vector3 target = new Vector3(field.xs[i], 0f, field.zs[i]);
                AnimatedFielder nearest = free[0];
                float bestDist = FlatDistSq(nearest.StartPosition, target);
                for (int j = 1; j < free.Count; j++)
                {
                    float d = FlatDistSq(free[j].StartPosition, target);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        nearest = free[j];
                    }
                }
                free.Remove(nearest);
                target.y = BallFlight.GroundY(target);
                nearest.StartPosition = target;
                if (!nearest.HoldingBall)
                {
                    if (instant)
                        nearest.transform.position = target;
                    nearest.ReturnToStart();
                }
            }
        }

        private static float FlatDistSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        // ---- Game State, Scoring & Innings Progression ---------------------------------------------

        private void OnShotStruck(ShotInfo info)
        {
            if (ballHasContact) return;
            ballHasContact = true;
            ballContactTime = Time.time - ballStartedAt;
            ballContactPoint = Main.Instance != null && Main.Instance.theBall != null
                ? Main.Instance.theBall.transform.position
                : Vector3.zero;
        }

        private void OnBallScored(BallOutcome outcome)
        {
            lastOutcome = outcome;
            scoredThisBall = true;
            if (outcome.Signal == UmpireSignal.Four) foursThisInnings++;
            else if (outcome.Signal == UmpireSignal.Six) sixesThisInnings++;
        }

        // ---- Appeals, for the bowler's screen ------------------------------------------------------

        private void OnAppeal(Appeal.Notice n)
        {
            bool bowlers = n.side == eReviewSide.Fielding;
            // Words for him, not for the batter with the headset on.
            string caption = !n.offered ? n.caption : bowlers ? n.caption.Replace(".  Bowler may review", "") : "LBW. The batter may ask for a review";
            client?.Send(new LocalWireMessage
            {
                type = "appeal",
                review = new LocalReview
                {
                    title = n.title, caption = caption, mayAsk = n.offered && bowlers, seconds = n.seconds,
                    bowlerLeft = Reviews.Fielding, batterLeft = Reviews.Batting,
                },
            });
        }

        private void OnReviewStarted(CameraReplay.ReviewView v)
        {
            var r = new LocalReview
            {
                from = v.shot.from - ballStartedAt, to = v.shot.to - ballStartedAt, speed = v.shot.speed, fov = v.shot.fov,
                eye = v.shot.eye, at = v.shot.at, tracking = v.tracking, bowlerLeft = Reviews.Fielding, batterLeft = Reviews.Batting,
            };
            if (v.tracking)
            {
                r.path = v.path.ToArray();
                r.ahead = v.ahead.ToArray();
                r.pitching = (int)v.read.pitching;
                r.impact = (int)v.read.impact;
                r.wickets = (int)v.read.wickets;
                r.pitchingText = v.read.pitchingText;
                r.impactText = v.read.impactText;
                r.wicketsText = v.read.wicketsText;
            }
            client?.Send(new LocalWireMessage { type = "review_show", review = r });
        }

        private void OnReviewEnded() => client?.Send(new LocalWireMessage { type = "review_end" });

        private void OnGameState()
        {
            Main main = Main.Instance;
            if (main == null) return;

            if (main.gameState == eGameState.InGame_DeliverBall)
            {
                ballReleased = true;
            }
            else if (main.gameState == eGameState.InGame_ResetToReady && awaitingNextBallScore)
            {
                awaitingNextBallScore = false;
                FinishBall();
            }
            else if (main.gameState == eGameState.InGame_Ready)
            {
                TryLaunchDelivery();
            }
        }

        private void FinishBall()
        {
            HUD hud = HUD.Instance;
            if (hud == null || LocalMatchSession.Machine == null)
                return;

            LocalMatchState st = LocalMatchSession.Machine.State;
            LocalDeliveryCommand cmd = LocalMatchSession.PendingDelivery;
            LocalMatchSession.PendingDelivery = null;

            int runsDiff = Mathf.Max(0, hud.Runs - lastRuns);
            Ball ball = Main.Instance != null ? Main.Instance.theBallScript : null;
            bool wicket = hud.Wickets > lastWickets;
            int legalNow = hud.Overs * 6 + hud.Balls;
            bool legalBall = legalNow != lastLegal;
            bool overComplete = legalBall && hud.Balls == 0 && hud.Overs > lastOvers;

            if (cmd != null && hud.CurrentBowler != null &&
                SpecialBallTracker.IsSpecial(hud.CurrentBowler.Kind, (eDelivery)cmd.delivery) &&
                legalBall)
            {
                st.specialBallsUsedThisOver = Mathf.Min(SpecialBallTracker.MaxPerOver, st.specialBallsUsedThisOver + 1);
            }

            if (cmd != null)
            {
                bool runOut = Dismissals.Pending == eHowOut.RunOut;
                BowlerSpell.Bowled(st.energy, cmd.bowlerIndex, bowledKind, cmd.speedNorm);
                BowlerSpell.Went(st.form, cmd.bowlerIndex, wicket && !runOut, cmd.isNoBall || (ball != null && ball.wide), runsDiff);
            }

            if (overComplete)
            {
                int bIdx = cmd != null ? cmd.bowlerIndex : st.currentBowlerIndex;
                st.lastOverBowlerIndex = bIdx;
                if (st.bowlerOversUsed != null && bIdx >= 0 && bIdx < st.bowlerOversUsed.Length)
                    st.bowlerOversUsed[bIdx]++;
                st.specialBallsUsedThisOver = 0;
                if (LocalMatchSession.AiBowling)
                    st.currentBowlerIndex = hud.NextBowlerIndex;
            }
            st.aiBowling = LocalMatchSession.AiBowling;

            st.freeHitNext = NoBalls.NextIsFreeHit;
            st.battingHand = (int)(Main.Instance != null ? Main.Instance.BattingStyle : GameSettings.BattingStyle);

            bool ended = LocalMatchSession.Machine.UpdateScoreAndCheckEnd(
                hud.Runs, hud.Wickets, hud.Overs, hud.Balls, foursThisInnings, sixesThisInnings);

            RememberScore(hud);

            float speedKph = Main.Instance != null ? Main.Instance.lastDelivery.SpeedKph : 0f;
            float actualPitchX = ball != null && !float.IsNaN(ball.lastPitchPoint.x)
                ? ball.lastPitchPoint.x
                : (cmd != null ? cmd.pitchX + cmd.scatterPitch : 5f);
            float actualLineZ = ball != null && !float.IsNaN(ball.lastLineAtStumps)
                ? BallLedgerMath.LineInBatterFrame(ball.lastLineAtStumps, LeftHandedNow)   // the bowler's map is the batter's way round
                : (cmd != null ? cmd.lineZ + cmd.scatterLine : 0f);

            var result = new LocalBallResult
            {
                seq = cmd != null ? cmd.seq : 0,
                outcomeText = scoredThisBall && !string.IsNullOrEmpty(lastOutcome.Label) ? lastOutcome.Label : (wicket ? "OUT" : runsDiff == 0 ? "DOT" : runsDiff.ToString()),
                runs = runsDiff,
                isWicket = wicket,
                howOut = wicket ? hud.LastDismissal : "",
                isWide = ball != null && ball.wide,
                isNoBall = cmd != null && cmd.isNoBall,
                isFreeHitNext = NoBalls.NextIsFreeHit,
                speedKph = speedKph,
                pitchX = actualPitchX,
                lineZ = actualLineZ,
                overComplete = overComplete,
                state = st,
            };

            client?.Send(new LocalWireMessage
            {
                type = "ball_result",
                ballResult = result,
                state = st,
            });
            PushMatchState();

            if (ended)
            {
                vrInningsReady = false;
                webInningsReady = false;
                ShowSwapOrEndCard();
            }
        }

        private static bool LeftHandedNow =>
            (Main.Instance != null ? Main.Instance.BattingStyle : GameSettings.BattingStyle) == eBattingStyle.LeftHanded;

        /// The ball, measured (BallLedger): what the bowler is told about it. Its own message, as the
        /// measuring may finish before the scoring or after it.
        private void OnFaced(BallRecord r)
        {
            if (r.end == eBallEnd.Dead || Main.Instance == null)
                return;
            Ball ball = Main.Instance.theBallScript;
            Vector3 pitch = ball != null ? ball.lastPitchPoint : new Vector3(float.NaN, 0f, 0f);
            client?.Send(new LocalWireMessage
            {
                type = "ball_report",
                report = BallReports.Make(r, bowled, pitch.x, BallLedgerMath.LineInBatterFrame(pitch.z, LeftHandedNow)),
            });
        }

        private void RememberScore(HUD hud)
        {
            lastRuns = hud.Runs;
            lastWickets = hud.Wickets;
            lastOvers = hud.Overs;
            lastLegal = hud.Overs * 6 + hud.Balls;
        }

        /// Somebody else bats from here (RetireScreen): this player's person for the rest of the match.
        private void OnRetired()
        {
            LocalMatchState st = LocalMatchSession.Machine?.State;
            if (st == null || HUD.Instance == null)
                return;
            LocalBatters.Confirm(st.battingPlayer);
            st.wickets = HUD.Instance.Wickets;
            st.battingHand = (int)GameSettings.BattingStyle;
            PushMatchState();
        }

        private void PushMatchState()
        {
            if (LocalMatchSession.Machine == null || client == null || !client.IsConnected)
                return;
            client.Send(new LocalWireMessage
            {
                type = "match_state",
                state = LocalMatchSession.Machine.State,
            });
        }

        // ---- Live Telemetry Stream (Quest -> WebGL BroadcastCamera) --------------------------------

        private void Update()
        {
            HandleSwapCardInput();
            // The other headset is gone or never answered: carry on in this one, as with a laptop.
            if (handingSince >= 0f && Time.unscaledTime - handingSince > HandOverWithin && client != null && client.IsConnected)
            {
                handingSince = -1f;
                LoadNextInnings();
            }
        }

        private void LateUpdate()
        {
            if (client == null || !client.IsConnected || Main.Instance == null)
                return;

            eGameState gs = Main.Instance.gameState;
            bool live = gs != eGameState.InGame_Ready && gs != eGameState.None && gs != eGameState.InMenu;
            float interval = live ? LiveTelemetryInterval : IdleTelemetryInterval;
            float now = Time.unscaledTime;
            if (now < nextTelemetryAt)
                return;
            // Advance by fixed interval so packet cadence doesn't drift when frames vary slightly.
            nextTelemetryAt = (now - nextTelemetryAt > interval * 2f) ? now + interval : nextTelemetryAt + interval;

            PackAndSendTelemetry(Main.Instance);
        }

        private void PackAndSendTelemetry(Main main)
        {
            frame.flags = 0;
            frame.Released = ballReleased;
            frame.HasContact = ballHasContact;
            frame.BallVisible = main.theBall != null && main.theBall.activeInHierarchy;
            frame.LeftArm = AnimatedBowler.Instance != null && AnimatedBowler.Instance.LeftArm;
            frame.gameState = (byte)main.gameState;
            frame.time = Time.time - ballStartedAt;

            if (main.theBall != null)
            {
                frame.ballPos = main.theBall.transform.position;
                frame.ballVel = main.theBallRigidBody != null ? main.theBallRigidBody.linearVelocity : Vector3.zero;
            }
            if (main.theBat != null)
            {
                Transform bat = RunView.BatPose(main.theBat.transform);   // the runner's, while they run
                frame.batPos = bat.position;
                frame.batRot = bat.rotation;
            }
            Camera eye = Camera.main;
            if (eye != null)
            {
                RunView.Head(eye.transform, out frame.headPos, out frame.headRot);
            }
            frame.contactPoint = ballContactPoint;
            frame.contactTime = ballContactTime;

            if (cachedActors.Count == 0)
                RebuildCachedActors();

            int idx = 0;
            for (int i = 0; i < cachedActors.Count && idx < LocalTelemetryFrame.MaxActors; i++)
            {
                CachedActorRig rig = cachedActors[i];
                if (rig.root == null) continue;
                Transform vis = rig.visible;
                Transform[] bones = rig.bones;
                if (vis == null || !vis.gameObject.activeInHierarchy)
                {
                    vis = ResolveVisibleRig(rig.root);
                    bones = ResolveBones(vis, null);
                    rig.visible = vis;
                    rig.bones = bones;
                    cachedActors[i] = rig;
                }
                if (vis == null) continue;
                CaptureCachedActorIntoFrame(idx++, vis, bones, rig.role);
            }
            frame.actorCount = idx;

            bool disturbed = main.gameState == eGameState.InGame_Bowled || main.gameState == eGameState.InGame_BowledLoop ||
                             RunPlay.Out != eRunOut.NotOut;
            frame.StumpsDisturbed = disturbed;
            if (disturbed)
            {
                int sc = Mathf.Min(stumpPieces.Count, LocalTelemetryFrame.MaxStumps);
                frame.stumpCount = sc;
                for (int i = 0; i < sc; i++)
                {
                    Transform t = stumpPieces[i];
                    frame.stumps[i] = new LocalTelemetryStump { position = t.position, rotation = t.rotation };
                }
            }
            else
            {
                frame.stumpCount = 0;
            }

            client.SendBinary(frame.Encode());
        }

        /// <summary>
        /// Returns the FielderLook visible copy if one is active (Bowler and Keeper render as their
        /// Ch28 sibling copies posed by FielderLook every LateUpdate), otherwise the actor itself.
        /// </summary>
        private static Transform ResolveVisibleRig(Transform actorRoot)
        {
            if (actorRoot == null) return null;
            FielderLook fl = actorRoot.GetComponentInChildren<FielderLook>();
            if (fl != null && fl.Look != null && fl.Look.gameObject.activeInHierarchy)
                return fl.Look;
            return actorRoot;
        }

        private void CaptureCachedActorIntoFrame(int actorSlot, Transform t, Transform[] bones, byte role)
        {
            var a = new LocalTelemetryActor
            {
                position = t.position,
                rotation = t.rotation,
                role = role,
                hasBones = (byte)(bones != null ? 1 : 0),
                hipsLocalPos = bones != null && bones[0] != null ? bones[0].localPosition : Vector3.zero,
            };
            frame.actors[actorSlot] = a;

            if (bones != null)
            {
                int baseIdx = actorSlot * LocalTelemetryBones.Count;
                for (int b = 0; b < LocalTelemetryBones.Count; b++)
                    frame.boneLocalRots[baseIdx + b] = bones[b] != null ? bones[b].localRotation : Quaternion.identity;
            }
        }

        private Transform[] ResolveBones(Transform root, Animator anim)
        {
            if (root == null) return null;
            if (actorBonesCache.TryGetValue(root, out Transform[] cached))
                return cached;
            if (anim == null) anim = root.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman)
            {
                actorBonesCache[root] = null;
                return null;
            }
            // The bowler's laptop sees the whole field: one out of the batter's sight must still move, or
            // his bones stay in the T-pose and that is what gets sent (fielders: AnimatedFielder.KeepAnimating).
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var bones = new Transform[LocalTelemetryBones.Count];
            for (int b = 0; b < LocalTelemetryBones.Count; b++)
                bones[b] = anim.GetBoneTransform(LocalTelemetryBones.Tracked[b]);
            actorBonesCache[root] = bones;
            return bones;
        }

        // ---- Innings Swap / Super Over / Match Over VR Card ----------------------------------------

        private void ShowSwapOrEndCard()
        {
            if (!BuildCard())
                return;
            cardShownAt = Time.unscaledTime;
            // The headset changes hands: the next batter's own grip, height, bat and pace.
            if ((eLocalPhase)LocalMatchSession.Machine.State.phase == eLocalPhase.InningsBreak && !TwoHeadsets)
                PickBatter(swapped: true);
            RefreshSwapCard();
            PlaceCard();
            card.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)card.transform);
        }

        private static void PickBatter(bool swapped)
        {
            LocalMatchState st = LocalMatchSession.Machine.State;
            LocalBatters.Pick(st.battingPlayer, swapped);
            st.battingHand = (int)GameSettings.BattingStyle;
        }

        private void RefreshSwapCard()
        {
            if (card == null || LocalMatchSession.Machine == null)
                return;
            LocalMatchState st = LocalMatchSession.Machine.State;
            eLocalPhase phase = (eLocalPhase)st.phase;

            if (phase == eLocalPhase.InningsBreak)
            {
                CardText.Set(cardHeading, st.inningsNumber == 4 ? "Super Over — Swap!" : "Innings Break — Swap Roles");
                string handText = GameSettings.BattingStyle == eBattingStyle.LeftHanded ? "Left-Handed" : "Right-Handed";
                string vrStatus = vrInningsReady ? "<color=#22C55E>VR Ready</color>" : "Press (A) when ready";
                bool two = TwoHeadsets;
                string bowler = two ? "bowler" : "laptop";
                string webStatus = webInningsReady ? $"<color=#22C55E>{(two ? "Bowler" : "Laptop")} Ready</color>" : $"Waiting for {bowler}";
                CardText.Set(cardBody,
                    $"{CardText.Title($"Target: {st.target}")}\n" +
                    $"{st.resultText}\n\n" +
                    (two ? $"<b>{st.battingPlayer}</b> bats next, in the other headset.\nKeep yours on: you bowl.\n"
                     : $"Hand the headset to <b>{st.battingPlayer}</b>!\n") +
                    (two ? "" : FamilyProfiles.Count > 1
                        ? $"Playing as <b>{FamilyProfiles.Current.name}</b>  <size=75%>(Press Y for the next person)</size>\n" +
                          $"<size=85%>{FamilyProfiles.Current.Summary}</size>\n"
                        : $"Batting hand: <b>{handText}</b>  <size=75%>(Press Y to switch)</size>\n") +
                    CardText.Caption($"{vrStatus}   ·   {webStatus}"));
                if (cardButtonLabel != null)
                    cardButtonLabel.text = handingSince >= 0f ? "Changing over..." : vrInningsReady ? $"Waiting for {bowler}..." : "Ready for 2nd Innings (A)";
            }
            else if (phase == eLocalPhase.SuperOverBreak)
            {
                CardText.Set(cardHeading, "Match Tied!");
                CardText.Set(cardBody,
                    $"{st.resultText}\n\n" +
                    $"<b>{st.battingPlayer}</b> bats first in the Super Over.\n" +
                    CardText.Caption("Choose Super Over on laptop or press (A) here."));
                if (cardButtonLabel != null)
                    cardButtonLabel.text = "Start Super Over (A)";
            }
            else if (phase == eLocalPhase.MatchOver)
            {
                CardText.Set(cardHeading, st.isTie ? "Match Tied" : $"<color={CardText.Win}>{st.winnerName} Wins!</color>");
                CardText.Set(cardBody,
                    $"{CardText.Title(st.resultText)}\n\n" +
                    $"{st.innings1.battingPlayer}: {st.innings1.ScoreText} ({st.innings1.OversText})\n" +
                    $"{st.innings2.battingPlayer}: {st.innings2.ScoreText} ({st.innings2.OversText})\n" +
                    CardText.Caption("Use laptop for Rematch, or press (A) for Main Menu."));
                if (cardButtonLabel != null)
                    cardButtonLabel.text = "Main Menu (A)";
            }
        }

        private void HandleSwapCardInput()
        {
            if (card == null || !card.activeSelf || leaving || Time.unscaledTime - cardShownAt < 0.8f)
                return;
            Main main = Main.Instance;
            if (main == null || LocalMatchSession.Machine == null)
                return;

            eLocalPhase phase = (eLocalPhase)LocalMatchSession.Machine.State.phase;
            if (phase == eLocalPhase.InningsBreak && !TwoHeadsets && main.GetButton(XRButton.Y))
            {
                if (FamilyProfiles.Count > 1)
                {
                    FamilyProfiles.SelectNext();
                    LocalBatters.Confirm(LocalMatchSession.Machine.State.battingPlayer);
                }
                else
                    GameSettings.BattingStyle = GameSettings.BattingStyle == eBattingStyle.LeftHanded
                        ? eBattingStyle.RightHanded
                        : eBattingStyle.LeftHanded;
                LocalMatchSession.Machine.State.battingHand = (int)GameSettings.BattingStyle;
                PushMatchState();
                RefreshSwapCard();
            }

            if (main.GetButton(XRButton.A))
                OnCardButton();
        }

        private void OnCardButton()
        {
            if (leaving || LocalMatchSession.Machine == null)
                return;
            eLocalPhase phase = (eLocalPhase)LocalMatchSession.Machine.State.phase;
            if (phase == eLocalPhase.InningsBreak)
            {
                vrInningsReady = true;
                LocalMatchSession.Machine.State.vrReadyForInnings = true;
                client?.Send(new LocalWireMessage
                {
                    type = "innings_ready",
                    role = "vr",
                    ready = true,
                    battingHand = (int)GameSettings.BattingStyle,
                });
                RefreshSwapCard();
                TryAdvanceAfterSwap();
            }
            else if (phase == eLocalPhase.SuperOverBreak)
            {
                LocalMatchSession.Machine.StartSuperOver();
                client?.Send(new LocalWireMessage { type = "super_over_choice", ready = true });
                ReloadForNextInnings();
            }
            else if (phase == eLocalPhase.MatchOver)
            {
                leaving = true;
                LocalMatchSession.LeaveAndClear();
                SceneFader.Load(HomeScene);
            }
        }

        private void TryAdvanceAfterSwap()
        {
            if (leaving || LocalMatchSession.Machine == null)
                return;
            if ((eLocalPhase)LocalMatchSession.Machine.State.phase != eLocalPhase.InningsBreak)
                return;
            if (vrInningsReady && webInningsReady)
            {
                LocalMatchSession.Machine.BeginInnings();
                ReloadForNextInnings();
            }
        }

        private void ReloadForNextInnings()
        {
            leaving = true;
            LocalMatchSession.PendingDelivery = null;
            LocalMatchSession.BatterReadyForBall = false;
            LocalMatchSession.BowlerLockedBall = false;
            if (TwoHeadsets && LocalMatchSession.Machine.State.battingPlayer != LocalMatchSession.PlayerHere)
                HandOver();
            else
                LoadNextInnings();
        }

        /// The bowler has a headset of his own, so nobody takes one off: the headsets change jobs instead.
        private static bool TwoHeadsets => LocalMatchSession.Config != null && LocalMatchSession.Config.headset;

        /// The other headset is to bat now. It gets this one's claim on the batter's place in the room (the
        /// relay lets whoever holds it in), answers with its own on the bowler's, and takes over; the match
        /// goes with the state the relay keeps.
        private void HandOver()
        {
            handingSince = Time.unscaledTime;
            PushMatchState();
            client?.Send(new LocalWireMessage { type = "swap_roles", reason = client.RoomToken });
            RefreshSwapCard();
        }

        private void LoadNextInnings()
        {
            PickBatter(swapped: false);   // a rematch may have changed who bats without a break
            LocalMatchSession.ApplyConfigToGame();
            PushMatchState();
            if (card != null) card.SetActive(false);
            SceneFader.Load(MatchScene);
        }

        private bool BuildCard()
        {
            if (card != null)
                return true;
            CardView view = CardView.Create(CardResource, transform);
            if (view == null)
                return false;
            card = view.gameObject;
            cardBaseScale = card.transform.localScale;
            cardHeading = view.Heading;
            cardBody = view.Body;
            cardButtonLabel = view.ButtonLabel;
            view.Clicked += OnCardButton;
            OpenXRMenuInputModule.RegisterPanel(card);
            return true;
        }

        private void PlaceCard()
        {
            if (!MenuLayout.TryGetEye(out Vector3 eye, out Vector3 forward))
            {
                Transform head = Camera.main.transform;
                eye = head.position;
                forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.left;
            }
            card.transform.SetPositionAndRotation(
                eye + forward * 1.45f + Vector3.down * 0.08f,
                Quaternion.LookRotation(forward, Vector3.up));
            card.transform.localScale = cardBaseScale * 1.25f;
        }
    }
}
