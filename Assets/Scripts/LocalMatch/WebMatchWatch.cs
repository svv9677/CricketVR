using TMPro;
using UnityEngine;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// The laptop page for somebody who only watches (H9): the live picture, the score, each ball and the
    /// reviews of a match being played on a headset, whether against a bowler on another laptop or a quick
    /// match with Spectators on (WatchCast). He types the code; on the family's own relay the matches being
    /// played at home are also listed, so he need not. He can send nothing, and has none of the controls.
    /// </summary>
    public sealed partial class WebMatchApp
    {
        [Header("Watching (laptop only)")]
        [SerializeField] private TMP_InputField watchInput;
        [SerializeField] private GameObject[] watchList = new GameObject[0];
        [SerializeField] private TextMeshProUGUI[] watchListLabels = new TextMeshProUGUI[0];
        [Tooltip("On only for a player: AI bowling, the field, playing again.")]
        [SerializeField] private GameObject[] playersOnly = new GameObject[0];
        [SerializeField] private GameObject stopWatchingButton;

        /// 1 looking for matches, 2 watching (or trying to).
        private int watch;
        private string[] listed = new string[0];

        private bool Watching => watch == 2;

        /// The Watch button: the code typed, or with none, what is being played on this network.
        public void OnWatch()
        {
            string code = watchInput != null ? watchInput.text.Trim() : "";
            if (code.Length > 0) Watch(code);
            else StartWatching(1, "Looking for matches...");
        }

        public void OnWatchListed(int i)
        {
            if (i < listed.Length) Watch(listed[i]);
        }

        private void Watch(string code)
        {
            roomCode = code;
            StartWatching(2, $"Joining match {code}...");
        }

        private void StartWatching(int what, string words)
        {
            watch = what;
            if (setupStatusLabel != null) setupStatusLabel.text = words;
            string url = RelayInput();
            AttachClient();
            if (client.IsConnected && client.ConnectedUrl == url)
                AskToWatch();
            else
                client.Connect(url);
        }

        private void AskToWatch()
        {
            if (watch == 1) client.Send(new LocalWireMessage { type = "list_matches" });
            else client.Send(new LocalWireMessage { type = "watch_room", code = roomCode });
        }

        public void OnStopWatching() => StopWatching("Ready to create room.");

        private void StopWatching(string words)
        {
            client?.Send(new LocalWireMessage { type = "leave_room" });
            client?.Disconnect();
            DetachClient();
            watch = 0;
            roomCode = "";
            peerConnected = false;
            ballInProgress = false;
            liveStage?.EndReview();
            liveStage?.EndLiveBall();
            liveStage?.StopReplay();
            ShowFor(watching: false);
            config = new LocalMatchConfig();
            matchState = new LocalMatchState();
            overOptIdx = 2;
            wicketOptIdx = 1;
            RememberedTeams();
            ShowOnlyScreen(setupPanel);
            RefreshSetupLabels();
            if (setupStatusLabel != null) setupStatusLabel.text = words;
        }

        private void ShowFor(bool watching)
        {
            foreach (GameObject g in playersOnly)
                if (g != null) g.SetActive(!watching);
            if (stopWatchingButton != null) stopWatchingButton.SetActive(watching);
        }

        private void ShowList(LocalMatchListing[] matches)
        {
            listed = new string[Mathf.Min(matches != null ? matches.Length : 0, watchList.Length)];
            for (int i = 0; i < watchList.Length; i++)
            {
                bool on = i < listed.Length;
                watchList[i].SetActive(on);
                if (!on) continue;
                listed[i] = matches[i].code;
                watchListLabels[i].text = matches[i].label;
            }
            if (setupStatusLabel != null)
                setupStatusLabel.text = listed.Length > 0 ? "Being played now: press one to watch." : "Type the match's code, from the headset or the bowler's laptop.";
        }

        /// Everything that comes while watching or looking (OnMessage hands it over).
        private void OnWatched(LocalWireMessage msg)
        {
            switch (msg.type)
            {
                case "matches":
                    ShowList(msg.matches);
                    break;

                case "error":
                    string why = msg.reason == "Not in a room." ? "This relay cannot show matches yet: it needs updating." : msg.reason;
                    if (topBar != null && topBar.activeSelf) StopWatching(why);
                    else
                    {
                        watch = 0;
                        roomCode = "";
                        client.Disconnect();
                        if (setupStatusLabel != null) setupStatusLabel.text = $"<color=#EF4444>{why}</color>";
                    }
                    break;

                case "room_joined":
                    bool again = topBar != null && topBar.activeSelf;   // the link dropped and came back
                    config = msg.config ?? new LocalMatchConfig();
                    peerConnected = msg.peerConnected;
                    if (!again)
                    {
                        ShowOnlyScreen(topBar);
                        ShowFor(watching: true);
                    }
                    if (roomPillLabel != null) roomPillLabel.text = $"WATCHING {roomCode}";
                    ShowWatched(msg.matchState ?? new LocalMatchState());
                    break;

                case "update_config":
                    if (msg.config != null) config = msg.config;
                    DressStage();
                    break;

                case "match_state":
                    ShowWatched(msg.state);
                    break;

                case "peer_status":
                    if (msg.role == "vr")
                    {
                        peerConnected = msg.connected;
                        RefreshWatchedBar();
                    }
                    break;

                case "room_closed":
                    StopWatching("That match is over: the players have left.");
                    break;

                case "ball_started":
                    ballInProgress = true;
                    ReelBallStarted();
                    if (ballResultBanner != null) ballResultBanner.SetActive(false);
                    if (appealBar != null) appealBar.SetActive(false);
                    ballReport?.Hide();
                    liveStage?.BeginLiveBall();
                    break;

                case "ball_result":
                    ballInProgress = false;
                    liveStage?.EndLiveBall();
                    ReelBallDone(msg.ballResult);
                    if (msg.ballResult != null)
                    {
                        ShowWatched(msg.ballResult.state);
                        if ((eLocalPhase)matchState.phase == eLocalPhase.Live)
                            ShowBallResultBanner(msg.ballResult);
                    }
                    break;

                case "ball_report":
                    ballReport?.Show(msg.report, matchState.battingHand == (int)eBattingStyle.LeftHanded);
                    break;

                case "appeal":
                    // The bowler's to ask for, not his.
                    if (msg.review != null) msg.review.mayAsk = false;
                    ShowAppeal(msg.review);
                    break;

                case "review_show":
                    liveStage?.StartReview(msg.review);
                    break;

                case "review_end":
                    liveStage?.EndReview();
                    break;
            }
        }

        private void ShowWatched(LocalMatchState now)
        {
            if (now == null) return;
            matchState = now;
            aiBowling = now.aiBowling;
            DressStage();
            RefreshWatchedBar();
            var phase = (eLocalPhase)now.phase;
            bool over = phase == eLocalPhase.MatchOver, pause = phase == eLocalPhase.InningsBreak || phase == eLocalPhase.SuperOverBreak;
            if (swapOverlay != null) swapOverlay.SetActive(pause);
            if (!over) StopReel();
            if (matchOverOverlay != null) matchOverOverlay.SetActive(over && !ReelPlaying);
            if (over || pause)
            {
                ballReport?.Hide();
                if (ballResultBanner != null) ballResultBanner.SetActive(false);
            }
            if (pause)
            {
                swapReadyButton.gameObject.SetActive(false);
                superOverAcceptButton.gameObject.SetActive(false);
                superOverDeclineButton.gameObject.SetActive(false);
                swapHeading.text = phase == eLocalPhase.SuperOverBreak ? "MATCH TIED!" : "INNINGS BREAK";
                swapBody.text = $"{now.resultText}\n\n<b>{now.battingPlayer}</b> bats next" + (now.target > 0 ? $", with {now.target} to win." : ".");
            }
            if (over)
            {
                ShowMatchOverOverlay();
                if (config.solo)
                {
                    matchOverHeading.text = "MATCH OVER";
                    matchOverBody.text = $"<b>{now.resultText}</b>\n\n{now.battingPlayer}: {now.runs}/{now.wickets} ({now.overs}.{now.balls} ov)";
                }
            }
        }

        private void RefreshWatchedBar()
        {
            if (!peerConnected)
            {
                if (statusLineLabel != null) statusLineLabel.text = "<color=#F59E0B>Waiting for the headset...</color>";
                return;
            }
            RefreshScorebar();
            if (config.solo && statusLineLabel != null)
                statusLineLabel.text = matchState.resultText + Facing();
        }
    }
}
