using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Root controller for LocalBowlerWeb.unity (the laptop Unity WebGL companion app).
    /// Orchestrates room creation, match setup, live bowling/fielding dashboard, adaptive
    /// full-screen BroadcastCamera transitions, innings role swaps, Super Over, and rematches. Somebody who
    /// only watches: WebMatchWatch.cs.
    /// </summary>
    public sealed partial class WebMatchApp : MonoBehaviour
    {
        private static readonly int[] OverOptions = { 1, 2, 5, 10, 20, 50 };
        /// After the overs on the same button: the last over of a chase, with this many needed.
        private static readonly int[] LastOverTargets = { 8, 12, 16 };
        private static readonly int[] WicketOptions = { 3, 5, 10 };

        [Header("Core References")]
        [SerializeField] private WebLiveStage liveStage;
        [SerializeField] private WebPitchMap pitchMap;
        [SerializeField] private WebTimingMeter timingMeter;
        [SerializeField] private WebFieldRadar fieldRadar;
        [SerializeField] private TeamSheet teamSheet;

        [Tooltip("This is the bowler's headset (LocalBowlerVR), not the laptop page.")]
        [SerializeField] private bool inHeadset;

        [Header("Screen Panels")]
        [SerializeField] private GameObject setupPanel;
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private GameObject topBar;
        [SerializeField] private GameObject controlSidebar;
        [SerializeField] private GameObject fieldRadarPanel;
        [SerializeField] private GameObject ballResultBanner;
        [SerializeField] private GameObject swapOverlay;
        [SerializeField] private GameObject matchOverOverlay;

        [Header("Setup Controls")]
        [SerializeField] private TMP_InputField player1Input;
        [SerializeField] private TMP_InputField player2Input;
        [SerializeField] private TMP_InputField relayUrlInput;
        [SerializeField] private TextMeshProUGUI batFirstLabel;
        [SerializeField] private TextMeshProUGUI oversLabel;
        [SerializeField] private TextMeshProUGUI wicketsLabel;
        [SerializeField] private TextMeshProUGUI venueLabel;
        [SerializeField] private TextMeshProUGUI pitchLabel;
        [SerializeField] private TextMeshProUGUI crowdLabel;
        [SerializeField] private TextMeshProUGUI timeLabel;
        [SerializeField] private TextMeshProUGUI weatherLabel;
        [SerializeField] private TextMeshProUGUI shieldLabel;
        [SerializeField] private TextMeshProUGUI timingDiffLabel;
        [SerializeField] private TextMeshProUGUI setupStatusLabel;

        [Header("Teams")]
        [SerializeField] private TeamCarousel team1Carousel;
        [SerializeField] private TeamCarousel team2Carousel;
        [SerializeField] private TextMeshProUGUI teamSetLabel;

        [Header("Lobby UI")]
        [SerializeField] private TextMeshProUGUI lobbyCodeLabel;
        [SerializeField] private TextMeshProUGUI lobbyPeerLabel;
        [SerializeField] private TextMeshProUGUI lobbySummaryLabel;
        [SerializeField] private Button lobbyStartButton;

        [Header("Live Top Bar & Result")]
        [SerializeField] private TextMeshProUGUI scoreLabel;
        [SerializeField] private TextMeshProUGUI statusLineLabel;
        [SerializeField] private TextMeshProUGUI roomPillLabel;
        [SerializeField] private Button aiBowlingButton;
        [SerializeField] private TextMeshProUGUI aiBowlingButtonLabel;
        [SerializeField] private TextMeshProUGUI resultBannerText;
        [SerializeField] private Button replayButton;

        [Header("Appeals & Throws")]
        [SerializeField] private GameObject appealBar;
        [SerializeField] private TextMeshProUGUI appealText;
        [SerializeField] private Button reviewButton;
        [SerializeField] private TextMeshProUGUI reviewButtonLabel;
        [SerializeField] private GameObject throwBar;
        [SerializeField] private Button[] throwButtons = new Button[2];
        [SerializeField] private GameObject howzatBar;
        [SerializeField] private WebBallReport ballReport;
        [SerializeField] private Button[] savedFieldButtons = new Button[SavedFields.Slots];
        [SerializeField] private TextMeshProUGUI[] savedFieldLabels = new TextMeshProUGUI[SavedFields.Slots];
        [SerializeField] private TextMeshProUGUI saveFieldLabel;

        [Header("Bowling Controls")]
        [SerializeField] private Button[] bowlerButtons = new Button[8];
        [SerializeField] private TextMeshProUGUI[] bowlerButtonLabels = new TextMeshProUGUI[8];
        [SerializeField] private TextMeshProUGUI activeBowlerLabel;
        [SerializeField] private TextMeshProUGUI roundWicketLabel;
        [SerializeField] private Slider paceSlider;
        [SerializeField] private TextMeshProUGUI paceLabel;
        [SerializeField] private Button[] deliveryButtons = new Button[6];
        [SerializeField] private TextMeshProUGUI[] deliveryButtonLabels = new TextMeshProUGUI[6];
        [SerializeField] private TextMeshProUGUI specialsLeftLabel;
        [SerializeField] private Button bowlButton;
        [SerializeField] private TextMeshProUGUI bowlButtonLabel;
        [SerializeField] private TextMeshProUGUI readyHintLabel;

        [Header("Swap & Match Over UI")]
        [SerializeField] private TextMeshProUGUI swapHeading;
        [SerializeField] private TextMeshProUGUI swapBody;
        [SerializeField] private Button swapReadyButton;
        [SerializeField] private TextMeshProUGUI swapReadyLabel;
        [SerializeField] private Button superOverAcceptButton;
        [SerializeField] private Button superOverDeclineButton;
        [SerializeField] private TextMeshProUGUI matchOverHeading;
        [SerializeField] private TextMeshProUGUI matchOverBody;

        private LocalMatchConfig config = new LocalMatchConfig();
        private readonly SpecialBallTracker specialTracker = new SpecialBallTracker();
        private LocalMatchClient client;
        private LocalMatchState matchState = new LocalMatchState();

        private int overOptIdx = 2;         // 5 overs
        private int wicketOptIdx = 1;       // 5 wickets
        private int selectedBowlerIdx;
        private bool roundTheWicket;
        private eDelivery selectedDelivery = eDelivery.Stock;
        private int deliverySeq;
        private bool peerConnected;
        private bool ballLocked;
        private bool ballInProgress;
        private bool batterReady;
        private bool needBowlerPickForNewOver;
        private bool aiBowling;
        private string roomCode = "";
        /// The headset's version (LocalVersion), and when it connected: one that never says is an old one.
        private int headsetBuild;
        private float headsetSince;
        private const float HelloWithin = 2f;
        private float appealUntil, askUntil;
        /// He has gone up for this ball; the next press on a field of his own saves it there.
        private bool shouted, savingField;
        /// Coming into a match that is on, from batting in it (LocalMatchSession.BecomeBowler).
        private bool resuming;

        private void Awake()
        {
            // Per Unity Web optimization guidance, let browser requestAnimationFrame drive frame rate.
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.targetFrameRate = -1;
#endif
            if (teamSheet == null)
                teamSheet = Resources.Load<TeamSheet>("Data/QuickPlayTeams");
        }

        private void Start()
        {
            if (relayUrlInput != null)
                relayUrlInput.text = DetectDefaultRelayUrl();
            if (player1Input != null && string.IsNullOrEmpty(player1Input.text))
                player1Input.text = config.player1;
            if (player2Input != null && string.IsNullOrEmpty(player2Input.text))
                player2Input.text = config.player2;

            if (timingMeter != null)
                timingMeter.Locked += OnTimingLocked;
            if (fieldRadar != null)
                fieldRadar.FieldChanged += OnRadarFieldChanged;

            if (team1Carousel != null) team1Carousel.Changed += t => PickTeam(t, first: true);
            if (team2Carousel != null) team2Carousel.Changed += t => PickTeam(t, first: false);
            RememberedTeams();
            ShowFor(watching: false);
            ShowOnlyScreen(setupPanel);
            RefreshSetupLabels();
            RefreshBowlerButtons();
            RefreshDeliveryButtons();
            RefreshSavedFields();
            if (inHeadset && LocalMatchSession.IsWebClient && !string.IsNullOrEmpty(LocalMatchSession.BowlerToken))
                Resume();
        }

        /// This headset batted; now it bowls, in the same room.
        private void Resume()
        {
            resuming = true;
            config = LocalMatchSession.Config;
            roomCode = LocalMatchSession.RoomCode;
            matchState = LocalMatchSession.Machine.State;
            peerConnected = true;
            ShowOnlyScreen(null);
            AttachClient();
            client.Connect(LocalMatchSession.RelayUrl);
        }

        public void SetNames(string bats, string bowls)
        {
            if (resuming) return;
            config.player1BatsFirst = true;
            config.player1 = bats;
            config.player2 = bowls;
            if (player1Input != null) player1Input.text = bats;
            if (player2Input != null) player2Input.text = bowls;
        }

        private void OnDestroy()
        {
            if (timingMeter != null)
                timingMeter.Locked -= OnTimingLocked;
            if (fieldRadar != null)
                fieldRadar.FieldChanged -= OnRadarFieldChanged;
            DetachClient();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                OnBowlPressed();
            UpdateAppeal();
            UpdateHowzat();
            UpdateThrow();
            UpdateHighlights();
            // An older headset never says hello: look again once it has had the time to.
            if (peerConnected && headsetBuild == 0 && headsetSince > 0f && Time.unscaledTime - headsetSince > HelloWithin)
            {
                headsetSince = 0f;
                RefreshLobby();
                RefreshReadyHint();
            }
        }

        // ---- Appeals, reviews and throws ---------------------------------------------------------------

        /// Space, or A in the headset: start the timing marker, and stop it (a person bowling only).
        public void OnBowlPressed()
        {
            if (!aiBowling && controlSidebar != null && controlSidebar.activeInHierarchy && !ballInProgress && !ballLocked)
                OnBowlButtonClicked();
        }

        /// B in the headset: ask for a review if one is offered, or else go up for it.
        public void OnShout()
        {
            if (Time.unscaledTime < askUntil) OnReviewClicked();
            else if (howzatBar != null && howzatBar.activeSelf) OnHowzat();
        }

        public void OnThrowPressed(int end)
        {
            if (throwBar != null && throwBar.activeSelf) OnThrowTo(end);
        }

        /// While the ball is with the batter: he may go up for an LBW the others let pass (once a ball).
        private void UpdateHowzat()
        {
            if (howzatBar == null) return;
            bool show = !aiBowling && ballInProgress && !shouted && headsetBuild >= LocalVersion.Spells &&
                        liveStage != null && liveStage.AtTheBatter && !appealBar.activeSelf;
            if (howzatBar.activeSelf != show)
                howzatBar.SetActive(show);
            if (show && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
                OnHowzat();
        }

        public void OnHowzat()
        {
            if (shouted) return;
            shouted = true;
            client?.Send(new LocalWireMessage { type = "howzat" });
        }

        private void ShowAppeal(LocalReview r)
        {
            if (appealBar == null || r == null) return;
            appealBar.SetActive(true);
            appealText.text = $"<b>{r.title}</b>" + (string.IsNullOrEmpty(r.caption) ? "" : $"\n<size=65%>{r.caption}</size>");
            askUntil = r.mayAsk ? Time.unscaledTime + r.seconds : 0f;
            appealUntil = Time.unscaledTime + Mathf.Max(4f, r.seconds);
            reviewButton.gameObject.SetActive(r.mayAsk);
            if (r.mayAsk)
                reviewButtonLabel.text = $"REVIEW IT ({(inHeadset ? "B" : "R")}) · {r.bowlerLeft} left";
        }

        private void UpdateAppeal()
        {
            if (appealBar == null || !appealBar.activeSelf) return;
            bool mayAsk = Time.unscaledTime < askUntil;
            if (reviewButton.gameObject.activeSelf != mayAsk)
                reviewButton.gameObject.SetActive(mayAsk);
            if (mayAsk && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                OnReviewClicked();
            if (Time.unscaledTime > appealUntil && (liveStage == null || !liveStage.IsPlayingReplay))
                appealBar.SetActive(false);
        }

        public void OnReviewClicked()
        {
            if (Time.unscaledTime >= askUntil) return;
            askUntil = 0f;
            client?.Send(new LocalWireMessage { type = "review_request" });
        }

        /// While the ball is in the field: which end the throw goes to (K the keeper's, B the bowler's).
        private void UpdateThrow()
        {
            if (throwBar == null) return;
            bool show = !aiBowling && ballInProgress && headsetBuild >= LocalVersion.Reviews &&
                        liveStage != null && liveStage.InTheField && !liveStage.IsPlayingReplay;
            if (throwBar.activeSelf != show)
                throwBar.SetActive(show);
            if (!show || Keyboard.current == null) return;
            if (Keyboard.current.kKey.wasPressedThisFrame) OnThrowTo(0);
            else if (Keyboard.current.bKey.wasPressedThisFrame) OnThrowTo(1);
        }

        /// 0 the keeper's end, 1 the bowler's. He may change his mind until the ball leaves the hand.
        public void OnThrowTo(int end)
        {
            client?.Send(new LocalWireMessage { type = "throw_end", strikersEnd = end == 0 });
            ShowThrowChoice(end);
        }

        private void ShowThrowChoice(int end)
        {
            for (int i = 0; i < throwButtons.Length; i++)
                if (throwButtons[i] != null)
                    throwButtons[i].GetComponent<Image>().color = i == end ? new Color(0.13f, 0.68f, 0.37f) : new Color(0.16f, 0.21f, 0.30f);
        }

        /// What to update when the headset and this page differ; empty while that is not known.
        private string VersionWarning() =>
            !peerConnected || (headsetBuild == 0 && headsetSince > 0f) ? "" : LocalVersion.Message(headsetBuild, onHeadset: false);

        private static string DetectDefaultRelayUrl()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string abs = Application.absoluteURL;
            if (!string.IsNullOrEmpty(abs) && (abs.StartsWith("http://") || abs.StartsWith("https://")))
            {
                try
                {
                    var uri = new Uri(abs);
                    string scheme = uri.Scheme == "https" ? "wss" : "ws";
                    string portPart = uri.IsDefaultPort ? "" : $":{uri.Port}";
                    return $"{scheme}://{uri.Host}{portPart}";
                }
                catch { }
            }
#endif
            return LocalMatchSession.RelayUrl;
        }

        // ---- Teams -------------------------------------------------------------------------------------

        private const string KeyTeam1 = "local_team1", KeyTeam2 = "local_team2";

        /// The last two played with here; at first two IPL teams.
        private void RememberedTeams()
        {
            SquadTeam one = TeamBook.Find(PlayerPrefs.GetString(KeyTeam1, "")), two = TeamBook.Find(PlayerPrefs.GetString(KeyTeam2, ""));
            bool good = one != null && two != null && one != two && one.set == two.set;
            config.team1 = good ? one.id : TeamBook.DefaultYours;
            config.team2 = good ? two.id : TeamBook.DefaultTheirs;
            ShowTeams();
        }

        private void ShowTeams()
        {
            eTeamSet set = TeamBook.Find(config.team1).set;
            if (team1Carousel != null) team1Carousel.Show(TeamBook.Of(set), config.team1);
            if (team2Carousel != null) team2Carousel.Show(TeamBook.Of(set), config.team2);
            if (teamSetLabel != null) teamSetLabel.text = set == eTeamSet.IPL ? "Teams: IPL" : "Teams: International";
            PlayerPrefs.SetString(KeyTeam1, config.team1);
            PlayerPrefs.SetString(KeyTeam2, config.team2);
            DressStage();
        }

        public void OnCycleTeamSet()
        {
            bool ipl = TeamBook.Find(config.team1).set != eTeamSet.IPL;
            System.Collections.Generic.List<SquadTeam> nations = TeamBook.Of(eTeamSet.International);
            config.team1 = ipl ? TeamBook.DefaultYours : nations[0].id;
            config.team2 = ipl ? TeamBook.DefaultTheirs : nations[1].id;
            ShowTeams();
        }

        private void PickTeam(SquadTeam t, bool first)
        {
            string before = first ? config.team1 : config.team2;
            if (first) config.team1 = t.id;
            else config.team2 = t.id;
            if (config.team1 == config.team2)
            {
                // The other player's already: they change over.
                if (first) config.team2 = before;
                else config.team1 = before;
            }
            ShowTeams();
        }

        /// The players on the ground in the colours of the two sides.
        private void DressStage()
        {
            if (!ReelPlaying)
                DressStage(topBar != null && topBar.activeSelf ? matchState : null);
        }

        private void DressStage(LocalMatchState state)
        {
            if (liveStage != null && MatchSides.Of(config, state, out SquadTeam batting, out SquadTeam bowling))
                liveStage.Dress(batting, bowling, state != null ? state.bowlerName : matchState?.bowlerName);
        }

        /// Who can bowl, by the number the headset knows them by: his team's, or from before there were
        /// teams (an older headset) the team sheet's.
        private SidePlayer[] Bowlers()
        {
            if (headsetBuild >= LocalVersion.Teams && MatchSides.Of(config, matchState, out _, out SquadTeam bowling))
                return bowling.Attack().ToArray();
            if (teamSheet == null || teamSheet.bowlers == null)
                return new SidePlayer[0];
            return Array.ConvertAll(teamSheet.bowlers, b => new SidePlayer { name = b.name, bowls = b.kind });
        }

        private static string KindOf(SidePlayer p) => BowlerArm.KindName(p.bowls.Value, p.leftArm);

        /// "Tarun  (CSK)".
        private string WithTeam(string player)
        {
            SquadTeam t = TeamBook.Find(player == config.player1 ? config.team1 : config.team2);
            return t == null || t.name == player ? player : $"{player}  ({t.code})";
        }

        private string Facing() => string.IsNullOrEmpty(matchState.batterName) ? "" : $"  ·  {matchState.batterName} facing {matchState.bowlerName}";

        private string RelayInput() => relayUrlInput != null && !string.IsNullOrWhiteSpace(relayUrlInput.text)
            ? relayUrlInput.text.Trim() : LocalMatchSession.DefaultRelayUrl;

        // ---- Setup Controls (wired by LocalMatchSceneBuilder) --------------------------------------

        public void OnToggleBatFirst() { config.player1BatsFirst = !config.player1BatsFirst; RefreshSetupLabels(); }
        public void OnCycleOvers()
        {
            overOptIdx = (overOptIdx + 1) % (OverOptions.Length + LastOverTargets.Length);
            bool lastOver = overOptIdx >= OverOptions.Length;
            config.overs = lastOver ? 1 : OverOptions[overOptIdx];
            config.lastOverTarget = lastOver ? LastOverTargets[overOptIdx - OverOptions.Length] : 0;
            RefreshSetupLabels();
        }
        public void OnCycleWickets() { wicketOptIdx = (wicketOptIdx + 1) % WicketOptions.Length; config.wickets = WicketOptions[wicketOptIdx]; RefreshSetupLabels(); }
        public void OnCycleVenue() { config.venue = config.venue == (int)eVenue.Stadium ? (int)eVenue.ClubGround : (int)eVenue.Stadium; RefreshSetupLabels(); }
        public void OnCyclePitch() { config.pitch = (config.pitch + 1) % 3; RefreshSetupLabels(); }
        public void OnCycleCrowd() { config.crowd = (config.crowd + 1) % 3; RefreshSetupLabels(); }
        public void OnCycleTimeOfDay() { config.timeOfDay = (config.timeOfDay + 1) % 3; RefreshSetupLabels(); }
        public void OnCycleWeather() { config.weather = (config.weather + 1) % 3; RefreshSetupLabels(); }
        /// Nothing to change here: each batter has his own bat, chosen in the headset (FamilyProfiles).
        public void OnCycleShield() { }
        public void OnCycleTimingDiff() { config.timingDifficulty = (config.timingDifficulty + 1) % 3; RefreshSetupLabels(); }

        public void OnCreateRoom()
        {
            if (player1Input != null && !string.IsNullOrWhiteSpace(player1Input.text))
                config.player1 = player1Input.text.Trim();
            if (player2Input != null && !string.IsNullOrWhiteSpace(player2Input.text))
                config.player2 = player2Input.text.Trim();

            watch = 0;
            roomCode = "";
            string url = RelayInput();
            LocalMatchSession.RelayUrl = url;

            if (setupStatusLabel != null)
                setupStatusLabel.text = $"Connecting to {url}...";

            AttachClient();
            client.Connect(url);
        }

        public void OnEnterDashboardFromLobby()
        {
            EnterLiveDashboard();
        }

        // ---- Live Bowling & Field Actions ----------------------------------------------------------

        public void OnSelectBowler(int index)
        {
            if (ballInProgress || ballLocked)
                return;
            int count = BowlerCount();
            if (index < 0 || index >= count)
                return;
            bool isSO = matchState != null && matchState.inningsNumber >= 3;
            bool midOver = matchState != null && matchState.balls > 0 && !needBowlerPickForNewOver;
            if (midOver)
                return;
            if (!LocalBowlerRules.CanSelect(index, matchState.lastOverBowlerIndex, matchState.bowlerOversUsed, count, matchState.totalOvers, isSO))
                return;

            selectedBowlerIdx = index;
            needBowlerPickForNewOver = false;
            eBowlerKind kind = ActiveBowlerKind();
            selectedDelivery = SpecialBallTracker.BaseDelivery(kind);

            client?.Send(new LocalWireMessage
            {
                type = "bowler_selected",
                bowlerIndex = selectedBowlerIdx,
                roundTheWicket = roundTheWicket,
            });

            if (fieldRadar != null)
            {
                fieldRadar.SetGroundContext(matchState.overs, matchState.totalOvers,
                    (eBattingStyle)matchState.battingHand, BowlerRepertoire.BaseType(kind));
            }
            RefreshAllLiveUI();
        }

        public void OnToggleRoundTheWicket()
        {
            if (ballInProgress || ballLocked) return;
            roundTheWicket = !roundTheWicket;
            client?.Send(new LocalWireMessage
            {
                type = "bowler_selected",
                bowlerIndex = selectedBowlerIdx,
                roundTheWicket = roundTheWicket,
            });
            RefreshBowlerButtons();
        }

        public void OnPaceSliderChanged(float _) => RefreshPaceLabel();

        public void OnSelectDeliverySlot(int slot)
        {
            if (ballInProgress || ballLocked) return;
            eBowlerKind kind = ActiveBowlerKind();
            eDelivery[] list = SpecialBallTracker.AvailableDeliveries(kind);
            if (slot < 0 || slot >= list.Length) return;
            eDelivery d = list[slot];
            if (!specialTracker.CanBowl(kind, d)) return;
            selectedDelivery = d;
            RefreshDeliveryButtons();
        }

        public void OnToggleFieldRadar()
        {
            if (fieldRadarPanel != null)
                fieldRadarPanel.SetActive(!fieldRadarPanel.activeSelf);
            // They share the left of the screen.
            if (fieldRadarPanel != null && fieldRadarPanel.activeSelf) ballReport?.Hide();
        }

        public void OnToggleAiBowling()
        {
            aiBowling = !aiBowling;
            if (fieldRadar != null) fieldRadar.Interactable = !aiBowling;
            if (matchState != null)
                matchState.aiBowling = aiBowling;

            client?.Send(new LocalWireMessage
            {
                type = "ai_bowling",
                aiBowling = aiBowling,
            });

            if (aiBowling)
            {
                timingMeter?.ResetMeter();
                ballLocked = false;
                SetControlsVisible(false);
            }
            else
            {
                int count = BowlerCount();
                if (matchState != null && count > 0)
                    selectedBowlerIdx = Mathf.Clamp(matchState.currentBowlerIndex, 0, count - 1);
                needBowlerPickForNewOver = false;
                if (matchState != null && (eLocalPhase)matchState.phase == eLocalPhase.Live && !ballInProgress)
                    SetControlsVisible(true);
            }

            RefreshAiBowlingButton();
            RefreshAllLiveUI();
        }

        public void OnFieldPreset(int presetIndex)
        {
            if (fieldRadar != null)
                fieldRadar.ApplyPresetIndex(presetIndex);
        }

        /// "Save": the next of his own fields he presses takes the one that is set.
        public void OnSaveField()
        {
            savingField = !savingField;
            RefreshSavedFields();
        }

        public void OnSavedField(int slot)
        {
            if (fieldRadar == null) return;
            if (savingField)
            {
                fieldRadar.SaveTo(slot);
                savingField = false;
            }
            else if (fieldRadar.Interactable)
                fieldRadar.ApplySaved(slot);
            RefreshSavedFields();
        }

        private void RefreshSavedFields()
        {
            for (int i = 0; i < savedFieldButtons.Length; i++)
            {
                if (savedFieldButtons[i] == null) continue;
                savedFieldButtons[i].interactable = savingField || SavedFields.Has(i);
                savedFieldButtons[i].GetComponent<Image>().color = savingField ? new Color(0.85f, 0.50f, 0.08f) : new Color(0.16f, 0.21f, 0.30f);
                savedFieldLabels[i].text = $"Mine {i + 1}\n<size=75%>{(savingField ? "Save here" : SavedFields.Name(i))}</size>";
            }
            if (saveFieldLabel != null)
                saveFieldLabel.text = savingField ? "Cancel" : "Save";
        }

        public void OnBowlButtonClicked()
        {
            if (ballInProgress || ballLocked)
                return;
            if (fieldRadar != null && !fieldRadar.IsValid)
            {
                if (readyHintLabel != null)
                    readyHintLabel.text = "<color=#EF4444>Fix illegal field before bowling!</color>";
                return;
            }
            if (needBowlerPickForNewOver)
            {
                if (readyHintLabel != null)
                    readyHintLabel.text = "<color=#F59E0B>Pick a new bowler for this over first.</color>";
                return;
            }

            if (timingMeter != null)
            {
                if (!timingMeter.IsRunning)
                {
                    liveStage?.StopReplay();
                    timingMeter.Begin();
                    if (bowlButtonLabel != null)
                        bowlButtonLabel.text = inHeadset ? "LOCK TIMING! (A)" : "LOCK TIMING! (Space)";
                }
                else
                {
                    timingMeter.LockNow();
                }
            }
            else
            {
                OnTimingLocked(new TimingMeter.Outcome { grade = eTimingGrade.Green });
            }
        }

        public void OnWatchReplayClicked()
        {
            if (liveStage == null || !liveStage.HasReplay)
                return;
            if (liveStage.IsPlayingReplay)
                liveStage.StopReplay();
            else
                liveStage.StartReplay();
        }

        // ---- Innings Swap, Super Over & Rematch Actions --------------------------------------------

        public void OnSwapReadyClicked()
        {
            if (swapReadyLabel != null) swapReadyLabel.text = "Waiting for VR batter...";
            if (swapReadyButton != null) swapReadyButton.interactable = false;
            client?.Send(new LocalWireMessage
            {
                type = "innings_ready",
                role = "web",
                ready = true,
            });
        }

        public void OnSuperOverChoice(bool accept)
        {
            client?.Send(new LocalWireMessage
            {
                type = "super_over_choice",
                ready = accept,
            });
        }

        public void OnRematchClicked(bool swapSides)
        {
            client?.Send(new LocalWireMessage
            {
                type = "rematch",
                swapSides = swapSides,
            });
        }

        // ---- Callbacks from Timing Meter, Radar & Relay --------------------------------------------

        private void OnTimingLocked(TimingMeter.Outcome outcome)
        {
            ballLocked = true;
            deliverySeq++;

            var cmd = new LocalDeliveryCommand
            {
                seq = deliverySeq,
                bowlerIndex = selectedBowlerIdx,
                delivery = (int)selectedDelivery,
                pitchX = pitchMap != null ? pitchMap.TargetPitchX : 3.8f,
                lineZ = pitchMap != null ? pitchMap.TargetLineZ : 0.2f,
                speedNorm = paceSlider != null ? paceSlider.value : 0.65f,
                roundTheWicket = roundTheWicket,
                timingGrade = (int)outcome.grade,
                timingError = outcome.error,
                scatterPitch = outcome.scatterPitch,
                scatterLine = outcome.scatterLine,
                isNoBall = outcome.isNoBall,
            };

            client?.Send(new LocalWireMessage
            {
                type = "delivery_locked",
                delivery = cmd,
            });

            if (bowlButton != null) bowlButton.interactable = false;
            if (bowlButtonLabel != null) bowlButtonLabel.text = "Delivery Locked";
            RefreshReadyHint();
        }

        private void OnRadarFieldChanged(LocalFieldUpdate update, Vector3[] worldPositions)
        {
            liveStage?.PreviewFieldPositions(worldPositions);
            client?.Send(new LocalWireMessage
            {
                type = "field_update",
                field = update,
            });
        }

        private void AttachClient()
        {
            DetachClient();
            client = LocalMatchClient.Ensure();
            client.Connected += OnConnected;
            client.Disconnected += OnDisconnected;
            client.MessageReceived += OnMessage;
            client.BinaryReceived += OnBinaryTelemetry;
        }

        private void DetachClient()
        {
            if (client == null) return;
            client.Connected -= OnConnected;
            client.Disconnected -= OnDisconnected;
            client.MessageReceived -= OnMessage;
            client.BinaryReceived -= OnBinaryTelemetry;
        }

        private void OnConnected()
        {
            if (watch > 0)
            {
                AskToWatch();
                return;
            }
            if (string.IsNullOrEmpty(roomCode))
            {
                config.build = LocalVersion.Current;
                config.headset = inHeadset;
                client.Send(new LocalWireMessage { type = "create_room", config = config });
            }
            else
            {
                if (!string.IsNullOrEmpty(LocalMatchSession.BowlerToken))
                {
                    client.Take(roomCode, "web", LocalMatchSession.BowlerToken);
                    LocalMatchSession.BowlerToken = null;
                }
                else
                    client.Send(new LocalWireMessage { type = "join_room", code = roomCode, role = "web" });
            }
        }

        private void OnDisconnected()
        {
            if (setupPanel != null && setupPanel.activeSelf && setupStatusLabel != null)
                setupStatusLabel.text = "<color=#EF4444>Disconnected — retrying...</color>";
        }

        private void OnBinaryTelemetry(byte[] data, int length)
        {
            liveStage?.OnTelemetryPacket(data, length, client != null ? client.LastBinaryAgeSeconds : 0f);
        }

        private void OnMessage(LocalWireMessage msg)
        {
            if (watch > 0)
            {
                OnWatched(msg);
                return;
            }
            switch (msg.type)
            {
                case "error":
                    if (setupPanel != null && setupPanel.activeSelf && setupStatusLabel != null)
                        setupStatusLabel.text = $"<color=#EF4444>{msg.reason}</color>";
                    break;

                case "room_created":
                    roomCode = msg.code;
                    peerConnected = msg.vrConnected;
                    LocalMatchSession.StartWebSession(roomCode, config);
                    matchState = LocalMatchSession.Machine.State;
                    ShowLobby();
                    break;

                case "room_joined":
                    if (msg.role == "vr")
                        BecomeBatter(msg);
                    else if (resuming)
                    {
                        resuming = false;
                        peerConnected = msg.peerConnected;
                        headsetSince = Time.unscaledTime;
                        EnterLiveDashboard();
                        // This page's own state is the match as this headset left it: the innings has begun.
                        ApplyMatchState(msg.matchState != null && msg.matchState.phase != (int)eLocalPhase.Lobby ? msg.matchState : matchState);
                    }
                    break;

                case "swap_roles":
                    // Two headsets, and this one bats next: give up the bowler's place for the batter's.
                    if (inHeadset)
                    {
                        client.Send(new LocalWireMessage { type = "swap_roles_ok", reason = client.RoomToken });
                        client.Take(roomCode, "vr", msg.reason);
                    }
                    break;

                case "ball_report":
                    if (fieldRadarPanel == null || !fieldRadarPanel.activeSelf)
                        ballReport?.Show(msg.report, matchState != null && matchState.battingHand == (int)eBattingStyle.LeftHanded);
                    break;

                case "peer_status":
                    if (msg.role == "vr")
                    {
                        peerConnected = msg.connected;
                        if (msg.connected)
                        {
                            headsetBuild = 0;
                            headsetSince = Time.unscaledTime;
                        }
                        if (peerConnected && aiBowling)
                            client?.Send(new LocalWireMessage { type = "ai_bowling", aiBowling = true });
                        RefreshLobby();
                        RefreshReadyHint();
                    }
                    break;

                case "hello":
                    headsetBuild = msg.build;
                    RefreshLobby();
                    RefreshBowlerButtons();
                    RefreshReadyHint();
                    break;

                case "appeal":
                    ShowAppeal(msg.review);
                    break;

                case "review_show":
                    liveStage?.StartReview(msg.review);
                    break;

                case "review_end":
                    liveStage?.EndReview();
                    break;

                case "batter_ready":
                    batterReady = msg.ready;
                    if (matchState != null)
                        matchState.battingHand = msg.battingHand;
                    pitchMap?.SetBattingHand((eBattingStyle)msg.battingHand == eBattingStyle.LeftHanded);
                    fieldRadar?.SetGroundContext(matchState.overs, matchState.totalOvers,
                        (eBattingStyle)msg.battingHand, BowlerRepertoire.BaseType(ActiveBowlerKind()));
                    RefreshReadyHint();
                    break;

                case "ball_started":
                    ballInProgress = true;
                    ballLocked = false;
                    batterReady = false;
                    ReelBallStarted();
                    if (ballResultBanner != null) ballResultBanner.SetActive(false);
                    if (appealBar != null) appealBar.SetActive(false);
                    ShowThrowChoice(-1);
                    shouted = false;
                    ballReport?.Hide();
                    // Minimize tactical UI so the live BroadcastCamera fills the screen!
                    SetControlsVisible(false);
                    liveStage?.BeginLiveBall();
                    break;

                case "ball_result":
                    ballInProgress = false;
                    ballLocked = false;
                    batterReady = false;
                    liveStage?.EndLiveBall();
                    ReelBallDone(msg.ballResult);
                    if (msg.ballResult != null)
                    {
                        if (msg.ballResult.state != null)
                            ApplyMatchState(msg.ballResult.state);
                        pitchMap?.ShowLastBall(msg.ballResult.pitchX, msg.ballResult.lineZ);
                        ShowBallResultBanner(msg.ballResult);
                        if (msg.ballResult.overComplete)
                        {
                            needBowlerPickForNewOver = !aiBowling;
                            if (aiBowling && BowlerCount() > 0)
                                selectedBowlerIdx = Mathf.Clamp(matchState.currentBowlerIndex, 0, BowlerCount() - 1);
                            else
                                AutoSelectEligibleBowlerIfOnlyOne();
                        }
                    }
                    timingMeter?.ResetMeter();
                    if ((eLocalPhase)matchState.phase == eLocalPhase.Live)
                    {
                        SetControlsVisible(!aiBowling);
                        RefreshAllLiveUI();
                    }
                    break;

                case "match_state":
                    if (msg.state != null)
                    {
                        ApplyMatchState(msg.state);
                        if (lobbyPanel != null && lobbyPanel.activeSelf && (eLocalPhase)matchState.phase == eLocalPhase.Live)
                            EnterLiveDashboard();
                    }
                    break;
            }
        }

        /// The batter's place in the room is this headset's now, with the match as the relay has it.
        private void BecomeBatter(LocalWireMessage msg)
        {
            DetachClient();
            LocalMatchSession.StartVRSession(msg.code, msg.config, msg.matchState, msg.lastField);
            LocalBatters.Pick(LocalMatchSession.Machine.State.battingPlayer, swapped: false);
            LocalMatchSession.Machine.State.battingHand = (int)GameSettings.BattingStyle;
            LocalMatchClient.Instance.Send(new LocalWireMessage { type = "hello", build = LocalVersion.Current });
            SceneFader.Load(MainMenuScreen.CricketScene);
        }

        private void ApplyMatchState(LocalMatchState incoming)
        {
            matchState = incoming;
            DressStage();
            if (topBar == null || !topBar.activeSelf)
                aiBowling = incoming.aiBowling;
            if (aiBowling && BowlerCount() > 0)
                selectedBowlerIdx = Mathf.Clamp(incoming.currentBowlerIndex, 0, BowlerCount() - 1);
            if (fieldRadar != null) fieldRadar.Interactable = !aiBowling;
            specialTracker.SetUsed(matchState.specialBallsUsedThisOver);
            pitchMap?.SetBattingHand((eBattingStyle)matchState.battingHand == eBattingStyle.LeftHanded);
            fieldRadar?.SetGroundContext(matchState.overs, matchState.totalOvers,
                (eBattingStyle)matchState.battingHand, BowlerRepertoire.BaseType(ActiveBowlerKind()));

            eLocalPhase phase = (eLocalPhase)matchState.phase;
            if (phase != eLocalPhase.MatchOver) StopReel();
            if (phase == eLocalPhase.InningsBreak || phase == eLocalPhase.SuperOverBreak)
            {
                ShowSwapOverlay(phase == eLocalPhase.SuperOverBreak);
            }
            else if (phase == eLocalPhase.MatchOver)
            {
                ShowMatchOverOverlay();
            }
            else if (phase == eLocalPhase.Live)
            {
                if (swapOverlay != null) swapOverlay.SetActive(false);
                if (matchOverOverlay != null) matchOverOverlay.SetActive(false);
                if (topBar != null && topBar.activeSelf && !ballInProgress)
                {
                    SetControlsVisible(!aiBowling);
                    RefreshAllLiveUI();
                }
            }
            RefreshAiBowlingButton();
        }

        // ---- Screen State Transitions & Visual Refreshes -------------------------------------------

        private void ShowOnlyScreen(GameObject active)
        {
            if (setupPanel != null) setupPanel.SetActive(active == setupPanel);
            if (lobbyPanel != null) lobbyPanel.SetActive(active == lobbyPanel);
            if (topBar != null) topBar.SetActive(active == topBar);
            if (controlSidebar != null) controlSidebar.SetActive(false);
            if (fieldRadarPanel != null) fieldRadarPanel.SetActive(false);
            if (ballResultBanner != null) ballResultBanner.SetActive(false);
            if (swapOverlay != null) swapOverlay.SetActive(false);
            if (matchOverOverlay != null) matchOverOverlay.SetActive(false);
            if (appealBar != null) appealBar.SetActive(false);
            if (throwBar != null) throwBar.SetActive(false);
            if (howzatBar != null) howzatBar.SetActive(false);
            ballReport?.Hide();
        }

        private void ShowLobby()
        {
            ShowOnlyScreen(lobbyPanel);
            RefreshLobby();
        }

        private void RefreshLobby()
        {
            if (lobbyCodeLabel != null) lobbyCodeLabel.text = roomCode;
            if (lobbyPeerLabel != null)
                lobbyPeerLabel.text = peerConnected
                    ? "<color=#22C55E>Meta Quest VR Connected!</color>"
                    : inHeadset ? "<color=#F59E0B>Waiting for the batter to enter this code in Local Match...</color>"
                    : "<color=#F59E0B>Waiting for Quest VR to enter this code...</color>";
            if (lobbySummaryLabel != null)
            {
                string venue = (eVenue)config.venue == eVenue.ClubGround ? "Club Ground" : "Stadium";
                lobbySummaryLabel.text = $"{WithTeam(config.FirstBatter)} bats first vs {WithTeam(config.FirstBowler)} · {config.LengthText} · {config.wickets} wkts · {venue}";
            }
            string behind = VersionWarning();
            if (behind.Length > 0 && lobbySummaryLabel != null)
                lobbySummaryLabel.text += $"\n<color=#F59E0B>{behind}</color>";
            if (lobbyStartButton != null) lobbyStartButton.interactable = peerConnected;
        }

        private void EnterLiveDashboard()
        {
            ShowOnlyScreen(topBar);
            DressStage();
            SetControlsVisible(!aiBowling);
            timingMeter?.Configure((eTimingDifficulty)config.timingDifficulty);
            if (fieldRadar != null)
            {
                fieldRadar.SetGroundContext(matchState.overs, matchState.totalOvers,
                    (eBattingStyle)matchState.battingHand, BowlerRepertoire.BaseType(ActiveBowlerKind()));
                if (!aiBowling)
                    fieldRadar.ApplyPreset(LocalFieldRules.Preset.Standard, notify: true);
            }
            if (roomPillLabel != null) roomPillLabel.text = $"ROOM {roomCode}";
            RefreshAiBowlingButton();
            RefreshAllLiveUI();
        }

        private void SetControlsVisible(bool visible)
        {
            if (controlSidebar != null) controlSidebar.SetActive(visible);
            if (!visible && fieldRadarPanel != null) fieldRadarPanel.SetActive(false);
        }

        private void ShowBallResultBanner(LocalBallResult res)
        {
            if (ballResultBanner == null || resultBannerText == null) return;
            ballResultBanner.SetActive(true);
            string speed = res.speedKph > 10f ? $" · {res.speedKph:0} km/h" : "";
            string extra = res.isFreeHitNext ? " · <color=#F59E0B>FREE HIT NEXT</color>" : "";
            string how = res.isWicket && !string.IsNullOrEmpty(res.howOut) ? $" · {res.howOut}" : "";
            resultBannerText.text = $"<b>{res.outcomeText}</b>{how}{speed}{extra}";
            if (replayButton != null)
                replayButton.interactable = liveStage != null && liveStage.HasReplay;
        }

        private void ShowSwapOverlay(bool isSuperOverPrompt)
        {
            SetControlsVisible(false);
            ballReport?.Hide();
            if (ballResultBanner != null) ballResultBanner.SetActive(false);
            if (swapOverlay != null) swapOverlay.SetActive(true);

            if (isSuperOverPrompt)
            {
                if (swapHeading != null) swapHeading.text = "MATCH TIED!";
                if (swapBody != null)
                    swapBody.text = $"{matchState.resultText}\n\nPlay a 1-over Super Over (2 wickets each)?";
                if (swapReadyButton != null) swapReadyButton.gameObject.SetActive(false);
                if (superOverAcceptButton != null) superOverAcceptButton.gameObject.SetActive(true);
                if (superOverDeclineButton != null) superOverDeclineButton.gameObject.SetActive(true);
            }
            else
            {
                if (swapHeading != null)
                    swapHeading.text = matchState.inningsNumber == 4 ? "SUPER OVER — SWAP ROLES!" : "INNINGS BREAK — SWAP ROLES!";
                if (swapBody != null)
                    swapBody.text =
                        $"<b>Target: {matchState.target}</b>\n{matchState.resultText}\n\n" +
                        (inHeadset
                            ? $"<b>{matchState.battingPlayer}</b>, you bat next. Keep the headset on, and pick up the bat."
                            : $"<b>{matchState.battingPlayer}</b> puts on the Quest VR headset.\n" +
                              $"<b>{matchState.bowlingPlayer}</b> takes the laptop to bowl!");
                if (swapReadyButton != null)
                {
                    swapReadyButton.gameObject.SetActive(true);
                    swapReadyButton.interactable = true;
                }
                if (swapReadyLabel != null) swapReadyLabel.text = inHeadset ? "Ready to Bat" : "Ready to Bowl 2nd Innings";
                if (superOverAcceptButton != null) superOverAcceptButton.gameObject.SetActive(false);
                if (superOverDeclineButton != null) superOverDeclineButton.gameObject.SetActive(false);
                needBowlerPickForNewOver = false;
                selectedBowlerIdx = 0;
            }
        }

        private void ShowMatchOverOverlay()
        {
            SetControlsVisible(false);
            if (swapOverlay != null) swapOverlay.SetActive(false);
            if (ballResultBanner != null) ballResultBanner.SetActive(false);
            // Not over the highlights, should the headset send the state again while they play.
            if (matchOverOverlay != null) matchOverOverlay.SetActive(!ReelPlaying);
            RefreshHighlights();

            if (matchOverHeading != null)
                matchOverHeading.text = matchState.isTie ? "MATCH TIED" : $"{matchState.winnerName.ToUpperInvariant()} WINS!";
            if (matchOverBody != null)
            {
                string so = matchState.inningsNumber >= 3
                    ? $"\nSuper Over: {matchState.superOver1.battingPlayer} {matchState.superOver1.ScoreText} vs {matchState.superOver2.battingPlayer} {matchState.superOver2.ScoreText}"
                    : "";
                matchOverBody.text =
                    $"<b>{matchState.resultText}</b>\n\n" +
                    $"{matchState.innings1.battingPlayer}: {matchState.innings1.ScoreText} ({matchState.innings1.OversText} ov)\n" +
                    $"{matchState.innings2.battingPlayer}: {matchState.innings2.ScoreText} ({matchState.innings2.OversText} ov){so}";
            }
        }

        private void RefreshSetupLabels()
        {
            string p1 = player1Input != null && !string.IsNullOrWhiteSpace(player1Input.text) ? player1Input.text.Trim() : config.player1;
            string p2 = player2Input != null && !string.IsNullOrWhiteSpace(player2Input.text) ? player2Input.text.Trim() : config.player2;
            if (batFirstLabel != null) batFirstLabel.text = $"Bats First: {(config.player1BatsFirst ? p1 : p2)}";
            if (oversLabel != null) oversLabel.text = config.IsLastOver ? config.LengthText : $"Overs: {config.overs}";
            if (wicketsLabel != null) wicketsLabel.text = $"Wickets: {config.wickets}";
            if (venueLabel != null) venueLabel.text = $"Venue: {((eVenue)config.venue == eVenue.ClubGround ? "Club Ground" : "Stadium")}";
            if (pitchLabel != null) pitchLabel.text = $"Pitch: {MatchSetup.Name((ePitch)config.pitch)}";
            if (crowdLabel != null) crowdLabel.text = $"Crowd: {(eCrowd)config.crowd}";
            if (timeLabel != null) timeLabel.text = $"Time: {(eTimeOfDay)config.timeOfDay}";
            if (weatherLabel != null) weatherLabel.text = $"Weather: {PitchWear.Name((eWeather)config.weather)}";
            if (shieldLabel != null)
                shieldLabel.text = "Bat: set in headset";
            if (timingDiffLabel != null) timingDiffLabel.text = $"Bowling Timing: {(eTimingDifficulty)config.timingDifficulty}";
        }

        private void RefreshAllLiveUI()
        {
            RefreshScorebar();
            RefreshBowlerButtons();
            RefreshDeliveryButtons();
            RefreshPaceLabel();
            RefreshReadyHint();
            if (bowlButton != null) bowlButton.interactable = !ballLocked && !ballInProgress;
            if (bowlButtonLabel != null && !ballLocked) bowlButtonLabel.text = inHeadset ? "BOWL (A)" : "BOWL (Space)";
            if (timingMeter != null && matchState != null)
                timingMeter.GreenScale = headsetBuild >= LocalVersion.Spells ? BowlerSpell.Green(matchState.energy, matchState.form, selectedBowlerIdx) : 1f;
        }

        private void RefreshScorebar()
        {
            if (matchState == null) return;
            if (scoreLabel != null)
                scoreLabel.text = $"<b>{WithTeam(matchState.battingPlayer)}</b>  {matchState.runs}/{matchState.wickets}  ({matchState.overs}.{matchState.balls}{(matchState.totalOvers > 0 ? "/" + matchState.totalOvers : "")} ov)";

            if (statusLineLabel != null)
            {
                string chase = matchState.target > 0
                    ? $"Need {Mathf.Max(0, matchState.target - matchState.runs)} off {Mathf.Max(0, matchState.totalOvers * 6 - (matchState.overs * 6 + matchState.balls))}"
                    : $"Innings 1 · {(aiBowling ? "AI bowling" : $"{matchState.bowlingPlayer} bowling")}";
                string fh = matchState.freeHitNext ? "  ·  <color=#F59E0B>FREE HIT</color>" : "";
                string aiTag = aiBowling ? "  ·  <color=#22C55E>AI BOWL ON</color>" : "";
                string limit = LocalFieldRules.LimitText(matchState.overs, matchState.totalOvers);
                if (limit.Length > 0)
                    limit = matchState.overs < FormatRules.PowerplayOvers(matchState.totalOvers)
                        ? $"  ·  <color=#F59E0B>{limit}</color>" : $"  ·  {limit}";
                statusLineLabel.text = chase + Facing() + limit + fh + aiTag;
            }
            RefreshAiBowlingButton();
        }

        private void RefreshAiBowlingButton()
        {
            if (aiBowlingButtonLabel != null)
                aiBowlingButtonLabel.text = aiBowling ? "AI Bowl: ON" : "AI Bowl: OFF";
            if (aiBowlingButton != null)
            {
                Image bg = aiBowlingButton.GetComponent<Image>();
                if (bg != null)
                    bg.color = aiBowling
                        ? new Color(0.13f, 0.68f, 0.37f, 1f)
                        : new Color(0.16f, 0.21f, 0.30f, 1f);
            }
        }

        private void RefreshBowlerButtons()
        {
            SidePlayer[] bowlers = Bowlers();
            int count = bowlers.Length;
            bool isSO = matchState != null && matchState.inningsNumber >= 3;
            bool midOver = matchState != null && matchState.balls > 0 && !needBowlerPickForNewOver;
            int quota = LocalBowlerRules.Quota(matchState != null ? matchState.totalOvers : config.overs, isSO);

            for (int i = 0; i < bowlerButtons.Length; i++)
            {
                if (bowlerButtons[i] == null) continue;
                bool exists = i < count;
                bowlerButtons[i].gameObject.SetActive(exists);
                if (!exists) continue;

                SidePlayer entry = bowlers[i];
                int used = matchState != null && matchState.bowlerOversUsed != null && i < matchState.bowlerOversUsed.Length
                    ? matchState.bowlerOversUsed[i] : 0;
                bool canPick = !midOver && LocalBowlerRules.CanSelect(i, matchState.lastOverBowlerIndex, matchState.bowlerOversUsed, count, matchState.totalOvers, isSO);
                bowlerButtons[i].interactable = canPick || i == selectedBowlerIdx;

                Image bg = bowlerButtons[i].GetComponent<Image>();
                if (bg != null)
                    bg.color = i == selectedBowlerIdx
                        ? new Color(0.14f, 0.55f, 0.92f)
                        : canPick ? new Color(0.16f, 0.20f, 0.27f) : new Color(0.10f, 0.12f, 0.16f, 0.6f);

                if (i < bowlerButtonLabels.Length && bowlerButtonLabels[i] != null)
                    bowlerButtonLabels[i].text = $"{entry.name}\n<size=72%>{KindOf(entry)} ({used}/{quota}){(headsetBuild >= LocalVersion.Spells ? "  " + BowlerSpell.Bar(matchState.energy, i) : "")}</size>";
            }

            if (activeBowlerLabel != null && count > 0)
            {
                SidePlayer active = bowlers[Mathf.Clamp(selectedBowlerIdx, 0, count - 1)];
                activeBowlerLabel.text = needBowlerPickForNewOver
                    ? "<color=#F59E0B>Select Bowler for Next Over</color>"
                    : $"{active.name} · {KindOf(active)}" + (headsetBuild >= LocalVersion.Spells
                        ? $"\n<size=75%>{BowlerSpell.Words(matchState.energy, matchState.form, selectedBowlerIdx)}</size>" : "");
            }
            if (roundWicketLabel != null)
                roundWicketLabel.text = roundTheWicket ? "Round the Wicket" : "Over the Wicket";
        }

        private void RefreshDeliveryButtons()
        {
            eBowlerKind kind = ActiveBowlerKind();
            eDelivery[] list = SpecialBallTracker.AvailableDeliveries(kind);
            if (!specialTracker.CanBowl(kind, selectedDelivery))
                selectedDelivery = SpecialBallTracker.BaseDelivery(kind);

            for (int i = 0; i < deliveryButtons.Length; i++)
            {
                if (deliveryButtons[i] == null) continue;
                bool exists = i < list.Length;
                deliveryButtons[i].gameObject.SetActive(exists);
                if (!exists) continue;

                eDelivery d = list[i];
                bool isSpec = SpecialBallTracker.IsSpecial(kind, d);
                bool usable = specialTracker.CanBowl(kind, d);
                deliveryButtons[i].interactable = usable;

                Image bg = deliveryButtons[i].GetComponent<Image>();
                if (bg != null)
                    bg.color = d == selectedDelivery
                        ? (isSpec ? new Color(0.85f, 0.46f, 0.08f) : new Color(0.13f, 0.68f, 0.37f))
                        : usable ? new Color(0.16f, 0.20f, 0.27f) : new Color(0.10f, 0.12f, 0.16f, 0.5f);

                if (i < deliveryButtonLabels.Length && deliveryButtonLabels[i] != null)
                    deliveryButtonLabels[i].text = BowlerRepertoire.Name(d, kind) + (isSpec ? " *" : "");
            }

            if (specialsLeftLabel != null)
            {
                int rem = specialTracker.Remaining;
                string pips = "";
                for (int p = 0; p < SpecialBallTracker.MaxPerOver; p++)
                    pips += p < rem ? "<color=#F59E0B>O </color>" : "<color=#475569>- </color>";
                specialsLeftLabel.text = $"Specials this over: {pips}({rem}/{SpecialBallTracker.MaxPerOver})";
            }
        }

        private void RefreshPaceLabel()
        {
            if (paceLabel == null) return;
            Vector2 range = BowlingAttack.SpeedRange(ActiveBowlerKind());
            float norm = paceSlider != null ? paceSlider.value : 0.65f;
            float speedX = Mathf.Lerp(range.x, range.y, norm);
            if (headsetBuild >= LocalVersion.Spells && matchState != null)
                speedX *= BowlerSpell.Pace(matchState.energy, selectedBowlerIdx);
            float kph = (speedX / Constants.ConfigImpulseMass) * 3.6f;
            paceLabel.text = $"Pace: {kph:0} km/h";
        }

        private void RefreshReadyHint()
        {
            if (readyHintLabel == null) return;
            if (!peerConnected)
                readyHintLabel.text = "<color=#EF4444>VR headset reconnecting...</color>";
            else if (ballLocked && !batterReady)
                readyHintLabel.text = "<color=#22C55E>Delivery locked! Waiting for VR batter to press Ready (A)...</color>";
            else if (batterReady)
                readyHintLabel.text = "<color=#22C55E>VR batter is READY — press Bowl!</color>";
            else
            {
                string change = matchState != null && matchState.balls == 0
                    ? LocalFieldRules.LimitChange(matchState.overs, matchState.totalOvers) : "";
                string behind = VersionWarning();
                readyHintLabel.text = behind.Length > 0 ? $"<color=#F59E0B>{behind}</color>" : change.Length > 0
                    ? $"<color=#F59E0B>{change}.</color>"
                    : "Set field, pick pitch spot & delivery, then press Bowl.";
            }
        }

        private void AutoSelectEligibleBowlerIfOnlyOne()
        {
            int count = BowlerCount();
            bool isSO = matchState != null && matchState.inningsNumber >= 3;
            if (!LocalBowlerRules.CanSelect(selectedBowlerIdx, matchState.lastOverBowlerIndex, matchState.bowlerOversUsed, count, matchState.totalOvers, isSO))
            {
                for (int i = 0; i < count; i++)
                {
                    if (LocalBowlerRules.CanSelect(i, matchState.lastOverBowlerIndex, matchState.bowlerOversUsed, count, matchState.totalOvers, isSO))
                    {
                        selectedBowlerIdx = i;
                        break;
                    }
                }
            }
        }

        private int BowlerCount() => Bowlers().Length;

        private eBowlerKind ActiveBowlerKind()
        {
            SidePlayer[] bowlers = Bowlers();
            return bowlers.Length == 0 ? eBowlerKind.Fast : bowlers[Mathf.Clamp(selectedBowlerIdx, 0, bowlers.Length - 1)].bowls.Value;
        }
    }
}
