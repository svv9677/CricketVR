using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// The bowler in a headset of his own (G6): LocalBowlerVR.unity, the laptop page's screens hung in the
    /// air of the stadium (WebMatchApp, WebLiveStage), with the ground itself round him instead of a camera's
    /// picture of it. He stands on a small platform behind the bowler's arm.
    ///
    /// This adds what the headset has and the laptop has not: the controller's buttons, names from the
    /// family list in place of typing, and the way back to the menu. At the innings break the two headsets
    /// change jobs (LocalMatchVRBridge.HandOver, WebMatchApp), so nobody takes his off.
    ///
    ///   A       bowl, and again to stop the timing marker
    ///   B       howzat; and to ask for a review
    ///   X, Y    throw to the keeper's end, to the bowler's
    /// </summary>
    public sealed class HeadsetBowler : MonoBehaviour
    {
        public const string SceneName = "LocalBowlerVR";
        private const string HomeScene = "Splash";

        [SerializeField] private WebMatchApp app;
        [SerializeField] private GameObject canvas;
        [SerializeField] private TextMeshProUGUI batterLabel, bowlerLabel;

        private readonly List<string> names = new List<string>();
        private int batter, bowler;
        private bool leaving;

        private void Start()
        {
            OpenXRMenuInputModule.RegisterPanel(canvas);
            for (int i = 0; i < FamilyProfiles.Count; i++)
                if (!names.Contains(FamilyProfiles.Get(i).name))
                    names.Add(FamilyProfiles.Get(i).name);
            foreach (string other in new[] { "Player 1", "Player 2" })
                if (!names.Contains(other))
                    names.Add(other);
            bowler = Mathf.Max(0, names.IndexOf(FamilyProfiles.Current.name));
            batter = Next(bowler, bowler);
            ShowNames();
        }

        /// 0 who bats first (in the other headset), 1 who bowls first (in this one).
        public void OnCycleName(int which)
        {
            if (which == 0) batter = Next(batter, bowler);
            else bowler = Next(bowler, batter);
            ShowNames();
        }

        private int Next(int from, int not)
        {
            int i = (from + 1) % names.Count;
            return i == not ? (i + 1) % names.Count : i;
        }

        private void ShowNames()
        {
            if (batterLabel != null) batterLabel.text = $"Bats first: {names[batter]}";
            if (bowlerLabel != null) bowlerLabel.text = $"Bowls first (you): {names[bowler]}";
            app.SetNames(names[batter], names[bowler]);
        }

        public void OnLeave()
        {
            if (leaving) return;
            leaving = true;
            LocalMatchSession.LeaveAndClear();
            SceneFader.Load(HomeScene);
        }

        private void Update()
        {
            if (leaving) return;
            if (XRInput.GetDown(XRButton.A)) app.OnBowlPressed();
            if (XRInput.GetDown(XRButton.B)) app.OnShout();
            if (XRInput.GetDown(XRButton.X)) app.OnThrowPressed(0);
            if (XRInput.GetDown(XRButton.Y)) app.OnThrowPressed(1);
        }

        private void LateUpdate() => XRInput.LateUpdate();
    }
}
