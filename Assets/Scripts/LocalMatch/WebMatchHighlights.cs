using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// The highlights on the laptop (2026-12-25, roadmap I6): the balls MatchReel keeps, played one after
    /// another from the match-over screen, each with its caption, and the result to end on. The page
    /// records its own picture as they play, so once they have, "Save video" and "Share" have a file (no
    /// sound; nothing is sent anywhere unless the player shares it). A click stops the reel, and what was
    /// recorded of it is thrown away. For whoever is watching as well; not in the bowler's headset, which
    /// has no broadcast camera.
    ///
    /// Also what the commentator said, on the laptop: the line comes with the ball's result.
    /// </summary>
    public sealed partial class WebMatchApp
    {
        private const float EndCard = 3.5f;
        private const int RecordFps = 30;

        [Header("Highlights (not in the headset)")]
        [SerializeField] private GameObject highlightsRow;
        [SerializeField] private Button highlightsButton, saveReelButton, shareReelButton;
        [SerializeField] private TextMeshProUGUI highlightsLabel;
        [Tooltip("Over the whole screen while the reel plays: a click stops it.")]
        [SerializeField] private GameObject reelScreen;
        [SerializeField] private TextMeshProUGUI reelTitle, reelCaption;

        [Header("Commentary")]
        [SerializeField] private GameObject commentaryBar;
        [SerializeField] private TextMeshProUGUI commentaryText;
        [SerializeField] private AudioSource commentaryVoice;

        private readonly MatchReel reel = new MatchReel();
        private int reelAt = -1;
        private float reelEndAt;
        private bool reelRecording, reelSaved;
        private float commentaryUntil;

        private bool ReelPlaying => reelAt >= 0;

        /// A ball is about to be bowled: a match's first clears the last one's reel. `matchState` is as it
        /// was before it. (The facing batter's name moves on with the result, so it is kept from here.)
        private void ReelBallStarted()
        {
            StopReel();
            if (commentaryBar != null) commentaryBar.SetActive(false);
            LocalMatchState s = matchState;
            facingBatter = s.batterName;
            facingBowler = s.bowlerName;
            if (s.inningsNumber == 1 && s.overs == 0 && s.balls == 0 && s.runs == 0 && s.wickets == 0)
            {
                reel.Clear();
                reelSaved = false;
            }
        }

        private string facingBatter = "", facingBowler = "";

        /// The ball is over and its frames are still in the stage: keep them if it was worth seeing again.
        private void ReelBallDone(LocalBallResult r)
        {
            if (r == null) return;
            Commentate(r.say);
            int weight = MatchReel.Weight(r);
            if (inHeadset || liveStage == null || !reel.Wants(weight)) return;
            MatchReel.Describe(r, facingBatter, facingBowler, out string title, out string caption);
            reel.Add(new MatchReel.Clip { title = title, caption = caption, weight = weight, state = r.state ?? matchState, frames = liveStage.TakeBall() });
            reelSaved = false;
        }

        private void Commentate(string line)
        {
            string text = Commentary.Text(line);
            if (text == null) return;
            AudioClip clip = Commentary.Clip(line);
            if (clip != null && commentaryVoice != null)
            {
                commentaryVoice.Stop();
                commentaryVoice.clip = clip;
                commentaryVoice.Play();
            }
            if (commentaryBar == null || commentaryText == null) return;
            commentaryText.text = text;
            commentaryBar.SetActive(true);
            commentaryUntil = Time.unscaledTime + Commentary.Seconds(text, clip);
        }

        /// On the match-over screen: the buttons as they can be used.
        private void RefreshHighlights()
        {
            bool any = !inHeadset && reel.Clips.Count > 0;
            if (highlightsRow != null) highlightsRow.SetActive(any);
            if (!any) return;
            bool file = reelSaved && ReelFile.Ready;
            if (highlightsLabel != null) highlightsLabel.text = $"Highlights ({reel.Clips.Count})";
            if (saveReelButton != null) saveReelButton.gameObject.SetActive(file);
            if (shareReelButton != null) shareReelButton.gameObject.SetActive(file && ReelFile.CanShare);
        }

        public void OnPlayHighlights()
        {
            if (ReelPlaying || reel.Clips.Count == 0 || liveStage == null) return;
            if (matchOverOverlay != null) matchOverOverlay.SetActive(false);
            if (commentaryBar != null) commentaryBar.SetActive(false);
            if (topBar != null) topBar.SetActive(false);
            if (reelScreen != null) reelScreen.SetActive(true);
            reelSaved = false;
            reelRecording = ReelFile.Start(RecordFps);
            reelAt = 0;
            ShowReelClip();
        }

        /// A click anywhere on the reel.
        public void OnStopHighlights() => StopReel();

        public void OnSaveHighlights() => ReelFile.Give(ReelName(), ReelTitle(), share: false);
        public void OnShareHighlights() => ReelFile.Give(ReelName(), ReelTitle(), share: true);

        private void ShowReelClip()
        {
            // Past one whose frames cannot be read.
            while (reelAt < reel.Clips.Count)
            {
                MatchReel.Clip c = reel.Clips[reelAt];
                if (liveStage.PlayClip(c.frames))
                {
                    DressStage(c.state);
                    if (reelTitle != null) reelTitle.text = c.title;
                    if (reelCaption != null) reelCaption.text = c.caption;
                    return;
                }
                reelAt++;
            }
            reelEndAt = Time.unscaledTime + EndCard;
            if (reelTitle != null) reelTitle.text = ReelTitle();
            if (reelCaption != null) reelCaption.text = matchState.resultText;
        }

        private void UpdateHighlights()
        {
            if (commentaryBar != null && commentaryBar.activeSelf && Time.unscaledTime > commentaryUntil)
                commentaryBar.SetActive(false);
            if (!ReelPlaying)
            {
                // The file is put together just after the recorder stops.
                if (reelSaved && matchOverOverlay != null && matchOverOverlay.activeSelf &&
                    saveReelButton != null && !saveReelButton.gameObject.activeSelf && ReelFile.Ready)
                    RefreshHighlights();
                return;
            }
            if (reelAt < reel.Clips.Count)
            {
                if (liveStage.IsPlayingReplay) return;
                reelAt++;
                ShowReelClip();
            }
            else if (Time.unscaledTime > reelEndAt)
                EndReel(finished: true);
        }

        private void StopReel()
        {
            if (ReelPlaying) EndReel(finished: false);
        }

        private void EndReel(bool finished)
        {
            reelAt = -1;
            if (reelRecording) ReelFile.Stop(keep: finished);
            reelSaved = finished && reelRecording;
            reelRecording = false;
            liveStage.StopReplay();
            if (reelScreen != null) reelScreen.SetActive(false);
            if (topBar != null) topBar.SetActive(true);
            DressStage();
            if ((eLocalPhase)matchState.phase == eLocalPhase.MatchOver && matchOverOverlay != null)
                matchOverOverlay.SetActive(true);
            RefreshHighlights();
        }

        private string ReelTitle() => config.solo ? $"{matchState.battingPlayer}: {matchState.runs}/{matchState.wickets}" : $"{config.player1} v {config.player2}";

        /// A file name any system takes.
        private string ReelName()
        {
            var s = new StringBuilder("cricket-highlights");
            foreach (char ch in "-" + (config.solo ? matchState.battingPlayer : config.player1 + "-v-" + config.player2))
                s.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '-');
            return s.ToString();
        }

        /// The recorder in the page (Plugins/WebGL/LocalMatchReel.jslib); nothing in the Editor.
        private static class ReelFile
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            [DllImport("__Internal")] private static extern int LMREEL_Supported();
            [DllImport("__Internal")] private static extern int LMREEL_Start(int fps);
            [DllImport("__Internal")] private static extern void LMREEL_Stop(int keep);
            [DllImport("__Internal")] private static extern int LMREEL_Ready();
            [DllImport("__Internal")] private static extern int LMREEL_CanShare();
            [DllImport("__Internal")] private static extern void LMREEL_Give(string name, string title, int share);

            public static bool Start(int fps) => LMREEL_Supported() == 1 && LMREEL_Start(fps) == 1;
            public static void Stop(bool keep) => LMREEL_Stop(keep ? 1 : 0);
            public static bool Ready => LMREEL_Ready() == 1;
            public static bool CanShare => LMREEL_CanShare() == 1;
            public static void Give(string name, string title, bool share) => LMREEL_Give(name, title, share ? 1 : 0);
#else
            public static bool Start(int fps) => false;
            public static void Stop(bool keep) { }
            public static bool Ready => false;
            public static bool CanShare => false;
            public static void Give(string name, string title, bool share) { }
#endif
        }
    }
}
