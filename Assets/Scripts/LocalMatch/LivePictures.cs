using System.Collections.Generic;
using UnityEngine;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// What a headset sends of its match for a laptop to draw (WebLiveStage): where the ball, the bat, the
    /// batter's head, the fielding side and the stumps are, many times a second, and the messages for an
    /// appeal and a review. Used by the match against a person (LocalMatchVRBridge) and by a quick match
    /// that is being watched (WatchCast).
    /// </summary>
    public sealed class LivePictures
    {
        private const float LiveInterval = 1f / 40f;   // 40 Hz while the ball is live, for smooth playback
        // 30 Hz between balls. At 10 Hz the batter's bat and head reached the browser as ten straight-line
        // segments a second, which looked choppy on the live view while the bowler was choosing a ball.
        private const float IdleInterval = 1f / 30f;

        private struct CachedActorRig
        {
            public Transform root;
            public Transform visible;
            public Transform[] bones;
            public byte role;
        }

        public readonly List<AnimatedFielder> Fielders = new List<AnimatedFielder>();
        /// The ball has left the bowler's hand.
        public bool Released;

        private readonly LocalTelemetryFrame frame = new LocalTelemetryFrame();
        private readonly List<Transform> stumpPieces = new List<Transform>();
        private readonly List<CachedActorRig> cachedActors = new List<CachedActorRig>(LocalTelemetryFrame.MaxActors);
        private readonly Dictionary<Transform, Transform[]> actorBonesCache = new Dictionary<Transform, Transform[]>();
        private float nextAt, startedAt, contactTime;
        private bool contact;
        private Vector3 contactPoint;

        public void BallStarted()
        {
            startedAt = Time.time;
            contact = false;
            Released = false;
        }

        public void Struck()
        {
            if (contact) return;
            contact = true;
            contactTime = Time.time - startedAt;
            contactPoint = Main.Instance != null && Main.Instance.theBall != null
                ? Main.Instance.theBall.transform.position
                : Vector3.zero;
        }

        /// Each frame, after everybody is in his final pose.
        public void Tick(LocalMatchClient client)
        {
            if (client == null || !client.IsConnected || Main.Instance == null)
                return;
            eGameState gs = Main.Instance.gameState;
            bool live = gs != eGameState.InGame_Ready && gs != eGameState.None && gs != eGameState.InMenu;
            float interval = live ? LiveInterval : IdleInterval;
            float now = Time.unscaledTime;
            if (now < nextAt)
                return;
            // Advance by fixed interval so packet cadence doesn't drift when frames vary slightly.
            nextAt = (now - nextAt > interval * 2f) ? now + interval : nextAt + interval;
            client.SendBinary(Pack(Main.Instance));
        }

        /// Who is batting and bowling now, by name, for the laptop's top bar.
        public static void Names(LocalMatchState st)
        {
            HUD hud = HUD.Instance;
            if (hud == null) return;
            st.batterName = hud.CurrentBatsman != null ? hud.CurrentBatsman.Name : "";
            st.bowlerName = hud.CurrentBowler != null ? hud.CurrentBowler.Name : "";
        }

        public static LocalWireMessage Appeal(Appeal.Notice n)
        {
            bool bowlers = n.side == eReviewSide.Fielding;
            // Words for him, not for the batter with the headset on.
            string caption = !n.offered ? n.caption : bowlers ? n.caption.Replace(".  Bowler may review", "") : "LBW. The batter may ask for a review";
            return new LocalWireMessage
            {
                type = "appeal",
                review = new LocalReview
                {
                    title = n.title, caption = caption, mayAsk = n.offered && bowlers, seconds = n.seconds,
                    bowlerLeft = Reviews.Fielding, batterLeft = Reviews.Batting,
                },
            };
        }

        public LocalWireMessage Review(CameraReplay.ReviewView v)
        {
            var r = new LocalReview
            {
                from = v.shot.from - startedAt, to = v.shot.to - startedAt, speed = v.shot.speed, fov = v.shot.fov,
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
            return new LocalWireMessage { type = "review_show", review = r };
        }

        public void FindActors()
        {
            Fielders.Clear();
            foreach (AnimatedFielder f in AnimatedFielder.All)
                if (f != null && !f.IsBowler && f.isActiveAndEnabled && f.gameObject.activeInHierarchy)
                    Fielders.Add(f);
            Fielders.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            stumpPieces.Clear();
            // Batting end first, as the browser's scene lists them (LocalMatchSceneBuilder).
            Stumps[] ends = Object.FindObjectsByType<Stumps>(FindObjectsSortMode.None);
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
            for (int i = 0; i < Fielders.Count && cachedActors.Count < LocalTelemetryFrame.MaxActors; i++)
                if (Fielders[i] != null)
                    AddCachedActor(Fielders[i].transform, 2);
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

        private byte[] Pack(Main main)
        {
            frame.flags = 0;
            frame.Released = Released;
            frame.HasContact = contact;
            frame.BallVisible = main.theBall != null && main.theBall.activeInHierarchy;
            frame.LeftArm = AnimatedBowler.Instance != null && AnimatedBowler.Instance.LeftArm;
            frame.gameState = (byte)main.gameState;
            frame.time = Time.time - startedAt;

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
            frame.contactPoint = contactPoint;
            frame.contactTime = contactTime;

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

            return frame.Encode();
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

        public static bool LeftHanded =>
            (Main.Instance != null ? Main.Instance.BattingStyle : GameSettings.BattingStyle) == eBattingStyle.LeftHanded;

        /// The ball, measured (BallLedger): what the laptop is told about it. `aim`: what the bowler asked
        /// for; null when the game bowled it. Null for a dead ball.
        public static LocalBallReport Report(BallRecord r, LocalDeliveryCommand aim)
        {
            if (r.end == eBallEnd.Dead || Main.Instance == null)
                return null;
            Ball ball = Main.Instance.theBallScript;
            Vector3 pitch = ball != null ? ball.lastPitchPoint : new Vector3(float.NaN, 0f, 0f);
            return BallReports.Make(r, aim, pitch.x, BallLedgerMath.LineInBatterFrame(pitch.z, LeftHanded));
        }
    }
}
