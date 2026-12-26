using UnityEngine;
using UnityEngine.SceneManagement;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// A quick match on the headset that others can watch on a laptop (H9). With Spectators on (the ground
    /// step of New Game, or the pause card) the headset takes a room on the relay as its only player, and
    /// sends what a match against a person sends: the live pictures, the score and the reviews. The laptop
    /// page's Watch takes the code, which the pause card shows. Off unless asked for; never in a career, the
    /// nets or a Local Match (whose own room can be watched as it is).
    ///
    /// The room is kept from one match to the next, and given up on the way back to the main menu.
    /// </summary>
    [DefaultExecutionOrder(1050)] // With LocalMatchVRBridge, after everybody is in his final pose.
    public sealed class WatchCast : MonoBehaviour
    {
        private const string Key = "match_spectators";
        /// A relay from before there was watching never answers, or says it knows nothing about it.
        private const float AnswerWithin = 8f;
        private const float LookEvery = 0.5f;

        public static bool Wanted
        {
            get => PlayerPrefs.GetInt(Key, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// In a quick match on the headset.
        public static bool Offered => !CareerMatchSession.Active && !LocalMatchSession.Active && !ReplayTheatre.Active &&
                                      SceneManager.GetActiveScene().name == CareerMatchSession.MatchScene;

        /// For the pause card: the code to type on the laptop, of this match or a Local Match; or why there is none.
        public static string Words
        {
            get
            {
                if (LocalMatchSession.Active && !LocalMatchSession.IsWebClient)
                    return $"Others can watch: code <b>{LocalMatchSession.RoomCode}</b> on the laptop page.";
                if (!Offered || instance == null)
                    return "";
                return room.Length > 0 ? $"Watch on the laptop page: code <b>{room}</b>" : problem.Length > 0 ? problem : "Getting a code...";
            }
        }

        private static WatchCast instance;
        private static string room = "", problem = "";

        /// This match is being sent out for others to watch.
        public static bool Showing => instance != null && room.Length > 0;

        private readonly LivePictures pictures = new LivePictures();
        private readonly LocalMatchState state = new LocalMatchState();
        private LocalMatchClient client;
        private bool ballOn;
        private BallOutcome outcome;
        private int seq, runsBefore, wicketsBefore, oversBefore;
        private float askedAt = -1f, lookAt;
        private string sent = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            room = problem = "";
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
                return;
            if (Offered && Wanted)
                Begin();
            else
                GiveUp();
        }

        private static void Begin()
        {
            if (instance == null)
                instance = new GameObject("WatchCast").AddComponent<WatchCast>();
        }

        /// Leave the room, if there is one: those watching are told.
        private static void GiveUp()
        {
            bool had = instance != null || room.Length > 0;
            if (instance != null)
                Destroy(instance.gameObject);
            instance = null;
            room = problem = "";
            LocalMatchClient c = LocalMatchClient.Instance;
            if (!had || c == null || LocalMatchSession.Active)
                return;
            c.Send(new LocalWireMessage { type = "leave_room" });
            c.Disconnect();
        }

        /// The pause card's button.
        public static void Toggle()
        {
            Wanted = !Wanted;
            if (Wanted && Offered) Begin();
            else GiveUp();
        }

        private void Start()
        {
            pictures.FindActors();
            client = LocalMatchClient.Ensure();
            client.Connected += OnConnected;
            client.MessageReceived += OnMessage;
            if (Main.Instance != null)
                Main.Instance.onGameStateChanged += OnGameState;
            HUD.BallScored += OnScored;
            BallFeed.Faced += OnFaced;
            Bat.ShotStruck += OnStruck;
            Appeal.Shown += OnAppeal;
            CameraReplay.ReviewStarted += OnReview;
            CameraReplay.ReviewEnded += OnReviewEnded;
            Remember();

            if (room.Length > 0 && client.IsConnected)
            {
                // The next match, in the same room.
                client.Send(new LocalWireMessage { type = "update_config", config = Config() });
                SendState();
            }
            else
            {
                askedAt = Time.unscaledTime;
                client.Connect(LocalMatchSession.RelayUrl);
            }
        }

        private void OnDestroy()
        {
            if (client != null)
            {
                client.Connected -= OnConnected;
                client.MessageReceived -= OnMessage;
            }
            if (Main.Instance != null)
                Main.Instance.onGameStateChanged -= OnGameState;
            HUD.BallScored -= OnScored;
            BallFeed.Faced -= OnFaced;
            Bat.ShotStruck -= OnStruck;
            Appeal.Shown -= OnAppeal;
            CameraReplay.ReviewStarted -= OnReview;
            CameraReplay.ReviewEnded -= OnReviewEnded;
            if (instance == this)
                instance = null;
        }

        private static LocalMatchConfig Config()
        {
            bool real = MatchSides.Now(out SquadTeam yours, out SquadTeam theirs);
            return new LocalMatchConfig
            {
                solo = true, build = LocalVersion.Current, overs = GameSettings.Overs, venue = (int)MatchSetup.Venue,
                player1 = real ? yours.name : "Batter", player2 = real ? theirs.name : "AI",
                team1 = real ? yours.id : "", team2 = real ? theirs.id : "",
            };
        }

        private void OnConnected()
        {
            askedAt = Time.unscaledTime;
            // Back after the headset slept, or a new room.
            if (room.Length > 0)
                client.Send(new LocalWireMessage { type = "join_room", code = room, role = "vr" });
            else
                client.Send(new LocalWireMessage { type = "host_room", config = Config() });
        }

        private void OnMessage(LocalWireMessage msg)
        {
            switch (msg.type)
            {
                case "room_created":
                    room = msg.code;
                    problem = "";
                    askedAt = -1f;
                    SendState();
                    break;
                case "room_joined":
                    askedAt = -1f;
                    SendState();
                    break;
                case "error":
                    if (room.Length > 0)
                    {
                        // Its room is gone from the relay: another.
                        room = "";
                        client.Send(new LocalWireMessage { type = "host_room", config = Config() });
                        break;
                    }
                    askedAt = -1f;
                    problem = msg.reason == "Not in a room." ? TooOld : msg.reason;
                    break;
            }
        }

        private const string TooOld = "This relay cannot show matches yet: it needs updating.";

        private void Update()
        {
            if (askedAt >= 0f && Time.unscaledTime - askedAt > AnswerWithin)
            {
                askedAt = -1f;
                problem = client.IsConnected ? TooOld : "No connection to the relay. Still trying.";
            }
            // The score changes between balls too, and the match ends after the last one.
            if (Time.unscaledTime < lookAt)
                return;
            lookAt = Time.unscaledTime + LookEvery;
            Fill();
            if (room.Length > 0 && !ballOn && Said() != sent)
                SendState();
        }

        private void LateUpdate()
        {
            if (room.Length > 0)
                pictures.Tick(client);
        }

        private void Fill()
        {
            HUD hud = HUD.Instance;
            if (hud == null) return;
            LocalMatchConfig c = Config();
            state.phase = (int)(MatchFlow.Over ? eLocalPhase.MatchOver : eLocalPhase.Live);
            state.inningsNumber = MatchFlow.Target > 0 ? 2 : 1;
            state.target = MatchFlow.Target;
            state.battingPlayer = c.player1;
            state.bowlingPlayer = c.player2;
            state.battingHand = (int)(Main.Instance != null ? Main.Instance.BattingStyle : GameSettings.BattingStyle);
            state.runs = hud.Runs;
            state.wickets = hud.Wickets;
            state.overs = hud.Overs;
            state.balls = hud.Balls;
            state.totalOvers = FormatRules.IsTest(hud.TotalOvers) ? 0 : hud.TotalOvers;
            state.aiBowling = true;
            state.currentBowlerIndex = Mathf.Max(0, hud.NextBowlerIndex);
            state.freeHitNext = NoBalls.NextIsFreeHit;
            state.resultText = MatchFlow.Status ?? "";
            LivePictures.Names(state);
        }

        private string Said() => JsonUtility.ToJson(state);

        private void SendState()
        {
            Fill();
            sent = Said();
            client.Send(new LocalWireMessage { type = "match_state", state = state });
        }

        private void Remember()
        {
            HUD hud = HUD.Instance;
            if (hud == null) return;
            runsBefore = hud.Runs;
            wicketsBefore = hud.Wickets;
            oversBefore = hud.Overs;
        }

        // ---- The ball --------------------------------------------------------------------------------

        private void OnGameState()
        {
            Main main = Main.Instance;
            if (main == null) return;
            if (main.gameState == eGameState.InGame_SelectDelivery && !ballOn)
            {
                ballOn = true;
                outcome = default;
                Remember();
                pictures.BallStarted();
                client.Send(new LocalWireMessage { type = "ball_started", seq = ++seq, aiBowling = true });
            }
            else if (main.gameState == eGameState.InGame_DeliverBall)
                pictures.Released = true;
            else if (main.gameState == eGameState.InGame_ResetToReady && ballOn)
            {
                ballOn = false;
                SendResult(main);
            }
        }

        private void SendResult(Main main)
        {
            HUD hud = HUD.Instance;
            if (hud == null) return;
            Fill();
            bool wicket = hud.Wickets > wicketsBefore;
            int runs = Mathf.Max(0, hud.Runs - runsBefore);
            client.Send(new LocalWireMessage
            {
                type = "ball_result",
                ballResult = new LocalBallResult
                {
                    seq = seq, runs = runs, isWicket = wicket, howOut = wicket ? hud.LastDismissal : "",
                    outcomeText = !string.IsNullOrEmpty(outcome.Label) ? outcome.Label : wicket ? "OUT" : runs == 0 ? "DOT" : runs.ToString(),
                    isFreeHitNext = NoBalls.NextIsFreeHit, speedKph = main.lastDelivery.SpeedKph,
                    overComplete = hud.Overs > oversBefore, boundary = outcome.Boundary, say = Commentator.Said, state = state,
                },
            });
            Remember();
        }

        private void OnScored(BallOutcome o) => outcome = o;

        private void OnStruck(ShotInfo info) => pictures.Struck();

        private void OnFaced(BallRecord r)
        {
            LocalBallReport report = LivePictures.Report(r, null);
            if (report != null)
                client.Send(new LocalWireMessage { type = "ball_report", report = report });
        }

        private void OnAppeal(Appeal.Notice n) => client.Send(LivePictures.Appeal(n));
        private void OnReview(CameraReplay.ReviewView v) => client.Send(pictures.Review(v));
        private void OnReviewEnded() => client.Send(new LocalWireMessage { type = "review_end" });
    }
}
