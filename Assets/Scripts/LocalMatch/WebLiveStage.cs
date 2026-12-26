using System.Collections.Generic;
using UnityEngine;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Replicates the live VR stadium action in LocalBowlerWeb.unity from compact binary bone-pose
    /// telemetry frames. Packets are buffered by timestamp and played back on the browser's own
    /// clock (see <see cref="LivePlayoutClock"/>), so uneven arrival over the internet still shows
    /// as steady motion at the browser's refresh rate.
    /// </summary>
    [DefaultExecutionOrder(50)] // After LocalMatchClient has read this frame's packets.
    public sealed class WebLiveStage : MonoBehaviour
    {
        // Exact BroadcastCamera.cs constants so camera framing & pan/zoom match the replay cam 1:1.
        private const float TightFov = 7f;
        private const float WideFov = 42f;
        private const float PanRate = 5f;
        private const float ZoomOutRate = 2.2f;
        private const float ZoomInRate = 1.1f;
        private const float HoldTight = 0.45f;
        private const float FielderFov = 13f;
        private const float CrowdFov = 24f;
        private const float BoundaryRadius = 68f;
        private const float SlowPace = 5f;
        private const float FastPace = 15f;
        private const float FramePerDegree = 2.4f;

        // Enough frames to cover LivePlayoutClock.MaxDelay at any send rate, with room for a burst.
        private const int MaxLiveFrames = 32;
        private const float MaxExtrapolation = 0.055f;

        /// <summary>From headset eye to helmet centre (exact match to ReplayActors.EyeToHeadCentre).</summary>
        private static readonly Vector3 EyeToHeadCentre = new Vector3(0f, 0.02f, -0.08f);

        [Header("Camera & Actors")]
        [SerializeField] private Camera broadcastLens;
        [SerializeField] private Transform ballVisual;
        [SerializeField] private Transform batVisual;
        [SerializeField] private Transform batterHeadVisual;
        [SerializeField] private Transform bowlerVisual;
        [SerializeField] private Transform keeperVisual;
        [SerializeField] private Transform[] fielderVisuals = new Transform[9];
        [SerializeField] private Transform[] stumpVisuals = new Transform[10];
        [Tooltip("Ball tracking's lines, and its three answers on the canvas.")]
        [SerializeField] private ReviewTrack track;
        [SerializeField] private TrackingPanel trackingPanel;

        [Tooltip("The fielders' own, for how they stand before the match is on.")]
        [SerializeField] private RuntimeAnimatorController idle;
        [Tooltip("The bowler is in a headset: the ground is round him, and there is no camera to aim.")]
        [SerializeField] private bool inHeadset;

        private Vector3 camPosition;
        private Vector3 camHomeForward;
        private Vector3 camAim;
        private float camFov;

        // Cached humanoid bones for each visual actor so we pose them directly like ReplayActors.
        private Transform[] bowlerBones;
        private Transform[] keeperBones;
        private Transform[][] fielderBones;

        // Pooled timestamped interpolation buffer for smooth live playback
        private readonly Stack<LocalTelemetryFrame> framePool = new Stack<LocalTelemetryFrame>(MaxLiveFrames + 4);
        private readonly List<LocalTelemetryFrame> liveFrames = new List<LocalTelemetryFrame>(MaxLiveFrames + 4);
        private readonly LivePlayoutClock playout = new LivePlayoutClock();

        // Recorded frames of the current/last live delivery for smooth interpolated Replay on laptop
        private readonly List<byte[]> replayBuffer = new List<byte[]>(480);
        private bool recordingReplay;
        private bool playingReplay;
        private float replayTime;
        private float replayStartTime;
        private float replayEndTime;
        private int replayCursor;
        private readonly List<LocalTelemetryFrame> replayDecoded = new List<LocalTelemetryFrame>(480);

        private Vector3[] initialStumpPos;
        private Quaternion[] initialStumpRot;

        // What the third umpire is looking at (LocalReview), until the decision; the same timings as the headset's.
        private LocalReview review;
        private float reviewHeld;
        private byte lastState;

        /// The ball has been hit (or got past the keeper) and is in the field.
        public bool InTheField => recordingReplay && lastState == (byte)eGameState.InGame_BallHitLoop;

        /// The ball is on its way to the batter, or with him: when an LBW is appealed for.
        public bool AtTheBatter => recordingReplay && !playingReplay && lastState == (byte)eGameState.InGame_DeliverBallLoop;

        public bool IsPlayingReplay => playingReplay;
        public bool HasReplay => replayBuffer.Count > 4;

        private void Awake()
        {
            if (broadcastLens == null && !inHeadset)
                broadcastLens = Camera.main;
            if (broadcastLens != null)
            {
                broadcastLens.targetTexture = null;
                broadcastLens.targetDisplay = 0;
                broadcastLens.enabled = true;
                camPosition = broadcastLens.transform.position;
                camHomeForward = broadcastLens.transform.forward;
                ResetCamera();
            }

            if (stumpVisuals != null && stumpVisuals.Length > 0)
            {
                initialStumpPos = new Vector3[stumpVisuals.Length];
                initialStumpRot = new Quaternion[stumpVisuals.Length];
                for (int i = 0; i < stumpVisuals.Length; i++)
                {
                    if (stumpVisuals[i] != null)
                    {
                        initialStumpPos[i] = stumpVisuals[i].position;
                        initialStumpRot[i] = stumpVisuals[i].rotation;
                    }
                }
            }

            for (int i = 0; i < MaxLiveFrames + 4; i++)
                framePool.Push(new LocalTelemetryFrame());
        }

        private void Start()
        {
            // Extract bones in Start (after all Animators initialize), then freeze Animator so
            // streamed Quest VR bone poses drive every limb directly without Animator overwriting them.
            bowlerBones = ExtractAndFreezeHumanoid(bowlerVisual);
            keeperBones = ExtractAndFreezeHumanoid(keeperVisual);
            if (fielderVisuals != null)
            {
                fielderBones = new Transform[fielderVisuals.Length][];
                for (int i = 0; i < fielderVisuals.Length; i++)
                    fielderBones[i] = ExtractAndFreezeHumanoid(fielderVisuals[i]);
            }
        }

        private Transform[] ExtractAndFreezeHumanoid(Transform actorRoot)
        {
            if (actorRoot == null) return null;
            foreach (SkinnedMeshRenderer smr in actorRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;

            Animator anim = actorRoot.GetComponentInChildren<Animator>(true);
            if (anim == null)
                return null;
            if (!anim.isInitialized)
                anim.Rebind();
            if (!anim.isHuman)
                return null;

            var bones = new Transform[LocalTelemetryBones.Count];
            for (int b = 0; b < LocalTelemetryBones.Count; b++)
                bones[b] = anim.GetBoneTransform(LocalTelemetryBones.Tracked[b]);
            // Standing easy until the first picture comes, not with his arms out.
            if (idle != null)
            {
                anim.enabled = true;   // the fielders' come switched off, and then do not move
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.runtimeAnimatorController = idle;
                anim.Play("0 Idle", 0, 0f);
                anim.Update(0f);
            }
            anim.enabled = false;
            return bones;
        }

        public void ResetCamera()
        {
            camAim = camHomeForward.sqrMagnitude > 1e-4f ? camHomeForward.normalized : Vector3.right;
            camFov = TightFov;
            ApplyCamera();
        }

        /// What the headset's screen shows for an appeal, from the frames already here.
        public void StartReview(LocalReview r)
        {
            if (r == null || !DecodeReplay())
                return;
            review = r;
            reviewHeld = 0f;
            playingReplay = true;
            replayCursor = 0;
            replayStartTime = Mathf.Max(r.from, replayDecoded[0].time);
            replayEndTime = Mathf.Min(r.to, replayDecoded[replayDecoded.Count - 1].time);
            replayTime = replayStartTime;
            ResetStumps();
            trackingPanel?.Hide();
            if (track != null)
            {
                track.Clear();
                if (r.tracking)
                    track.Set(new List<Vector3>(r.path), new List<Vector3>(r.ahead));
            }
        }

        public void EndReview()
        {
            if (review == null)
                return;
            review = null;
            playingReplay = false;
            track?.Clear();
            trackingPanel?.Hide();
            ResetCamera();
        }

        private void StepReview(float dt)
        {
            if (replayTime < replayEndTime)
                replayTime = Mathf.Min(replayTime + dt * review.speed, replayEndTime);
            else
                reviewHeld += dt;
            while (replayCursor + 1 < replayDecoded.Count - 1 && replayDecoded[replayCursor + 1].time < replayTime)
                replayCursor++;
            LocalTelemetryFrame a = replayDecoded[replayCursor], b = replayDecoded[replayCursor + 1];
            float span = b.time - a.time;
            ApplyInterpolated(a, b, span > 1e-4f ? Mathf.Clamp01((replayTime - a.time) / span) : 1f, dt, 0f);
            if (broadcastLens != null)
            {
                broadcastLens.transform.SetPositionAndRotation(review.eye, Quaternion.LookRotation(review.at - review.eye, Vector3.up));
                broadcastLens.fieldOfView = review.fov;
            }
            if (!review.tracking)
                return;
            track?.Follow(Mathf.InverseLerp(replayStartTime + CameraReplay.TrackLead, replayEndTime, replayTime));
            track?.Reveal(reviewHeld / CameraReplay.DrawAhead);
            if (reviewHeld > 0f)
                trackingPanel?.Show(review.Read, reviewHeld > CameraReplay.PitchingAt, reviewHeld > CameraReplay.ImpactAt, reviewHeld > CameraReplay.WicketsAt);
        }

        /// Both sides in their teams' colours: the fielders, the bowler and the keeper, and the batter's helmet.
        /// Their skin tones as the headset has them (SkinTones).
        public void Dress(SquadTeam batting, SquadTeam fielding, string bowler)
        {
            foreach (Transform t in fielderVisuals)
                if (t != null) SkinTones.Wear(t, SkinTones.Fielder(fielding.id, t));
            if (keeperVisual != null) SkinTones.Wear(keeperVisual, SkinTones.Fielder(fielding.id, keeperVisual));
            SkinTones.Wear(bowlerVisual, string.IsNullOrEmpty(bowler) ? fielding.id + "/bowler" : bowler);
            TeamKits kits = TeamKits.Load();
            if (kits == null || !kits.Fielding(batting, fielding, out Material shirt, out Material legs))
                return;
            foreach (Transform t in fielderVisuals) Wear(t, shirt, legs);
            Wear(bowlerVisual, shirt, legs);
            Wear(keeperVisual, shirt, legs);
            Transform helmet = batterHeadVisual != null ? batterHeadVisual.Find("Helmet") : null;
            if (helmet != null && helmet.TryGetComponent(out Renderer shell))
            {
                Material[] mats = shell.sharedMaterials;
                mats[0] = kits.helmets[TeamBook.IndexOf(batting.id)];
                shell.sharedMaterials = mats;
            }
        }

        private static void Wear(Transform t, Material shirt, Material legs)
        {
            if (t == null) return;
            foreach (SkinnedMeshRenderer skin in t.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                TeamKits.Wear(skin, shirt, legs);
        }

        public void BeginLiveBall()
        {
            EndReview();
            playingReplay = false;
            ClearLiveBuffer();
            replayBuffer.Clear();
            recordingReplay = true;
            ResetStumps();
            ResetCamera();
        }

        public void EndLiveBall()
        {
            recordingReplay = false;
        }

        public void StartReplay()
        {
            EndReview();
            if (DecodeReplay())
                BeginReplay(0.75f);
        }

        private float replaySpeed = 0.75f;

        private void BeginReplay(float speed)
        {
            replaySpeed = speed;
            playingReplay = true;
            replayCursor = 0;
            replayStartTime = replayDecoded[0].time;
            replayEndTime = replayDecoded[replayDecoded.Count - 1].time;
            replayTime = replayStartTime;
            ResetStumps();
            ResetCamera();
        }

        /// The last ball's packets for the highlights, cut to the ball itself (MatchReel.Trim).
        public List<byte[]> TakeBall()
        {
            var times = new List<float>(replayBuffer.Count);
            var states = new List<byte>(replayBuffer.Count);
            var kept = new List<byte[]>(replayBuffer.Count);
            LocalTelemetryFrame f = RentFrame();
            foreach (byte[] packet in replayBuffer)
            {
                if (!LocalTelemetryFrame.TryDecode(packet, packet.Length, f)) continue;
                if (times.Count > 0 && f.time < times[times.Count - 1] - 0.1f)
                {
                    times.Clear();      // from before the headset's clock started again, as in DecodeReplay
                    states.Clear();
                    kept.Clear();
                }
                times.Add(f.time);
                states.Add(f.gameState);
                kept.Add(packet);
            }
            ReturnFrame(f);
            MatchReel.Trim(times, states, out int from, out int to);
            return kept.GetRange(from, to - from);
        }

        /// Play a ball kept by TakeBall, at its own speed. False if its packets cannot be read.
        public bool PlayClip(List<byte[]> packets)
        {
            EndReview();
            if (packets == null || !Decode(packets))
                return false;
            BeginReplay(1f);
            return true;
        }

        private bool DecodeReplay() => HasReplay && Decode(replayBuffer);

        private bool Decode(List<byte[]> packets)
        {
            replayDecoded.Clear();
            for (int i = 0; i < packets.Count; i++)
            {
                var f = new LocalTelemetryFrame();
                byte[] buf = packets[i];
                if (LocalTelemetryFrame.TryDecode(buf, buf.Length, f))
                {
                    // Skip out-of-order or stale pre-reset frames so replay time is monotonic.
                    if (replayDecoded.Count > 0 && f.time < replayDecoded[replayDecoded.Count - 1].time - 0.1f)
                        replayDecoded.Clear();
                    if (replayDecoded.Count == 0 || f.time > replayDecoded[replayDecoded.Count - 1].time + 1e-4f)
                        replayDecoded.Add(f);
                }
            }

            return replayDecoded.Count >= 2;
        }

        public void StopReplay()
        {
            playingReplay = false;
            ResetCamera();
        }

        public void PreviewFieldPositions(Vector3[] worldPositions)
        {
            if (worldPositions == null || fielderVisuals == null)
                return;
            for (int i = 0; i < fielderVisuals.Length && i < worldPositions.Length; i++)
            {
                if (fielderVisuals[i] == null) continue;
                Vector3 p = worldPositions[i];
                fielderVisuals[i].position = new Vector3(p.x, 0f, p.z);
                Vector3 toPitch = new Vector3(BallDelivery.BatsmanStumpsX - p.x, 0f, -p.z);
                if (toPitch.sqrMagnitude > 0.1f)
                    fielderVisuals[i].rotation = Quaternion.LookRotation(toPitch.normalized, Vector3.up);
            }
        }

        /// <param name="ageSeconds">How long the packet waited between arriving and this call.</param>
        public void OnTelemetryPacket(byte[] data, int length, float ageSeconds = 0f)
        {
            LocalTelemetryFrame decoded = RentFrame();
            if (!LocalTelemetryFrame.TryDecode(data, length, decoded))
            {
                ReturnFrame(decoded);
                return;
            }

            lastState = decoded.gameState;
            if (recordingReplay && replayBuffer.Count < 480)
            {
                var copy = new byte[length];
                System.Buffer.BlockCopy(data, 0, copy, 0, length);
                replayBuffer.Add(copy);
            }

            // Detect simulation clock reset (new delivery) or large jump and reset buffer cleanly.
            if (liveFrames.Count > 0)
            {
                float prevSim = liveFrames[liveFrames.Count - 1].time;
                if (decoded.time < prevSim - 0.25f || decoded.time > prevSim + 2.5f)
                {
                    ClearLiveBuffer();
                }
                else if (decoded.time <= prevSim + 1e-4f)
                {
                    ReturnFrame(decoded);
                    return;
                }
            }

            playout.OnPacket(decoded.time, Time.unscaledTimeAsDouble - ageSeconds);

            liveFrames.Add(decoded);
            while (liveFrames.Count > MaxLiveFrames)
            {
                ReturnFrame(liveFrames[0]);
                liveFrames.RemoveAt(0);
            }
        }

        private void Update()
        {
            // Capped for camera easing only; the playout clock reads the real time itself.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (playingReplay)
            {
                if (review != null)
                    StepReview(dt);
                else
                    StepReplay(dt);
                return;
            }

            if (!playout.IsRunning || liveFrames.Count == 0)
                return;

            float newest = liveFrames[liveFrames.Count - 1].time;
            float renderTime = playout.Tick(Time.unscaledTimeAsDouble, newest, MaxExtrapolation);

            // Discard frames strictly older than the interpolation pair.
            while (liveFrames.Count > 2 && liveFrames[1].time <= renderTime)
            {
                ReturnFrame(liveFrames[0]);
                liveFrames.RemoveAt(0);
            }

            if (liveFrames.Count == 1 || renderTime <= liveFrames[0].time)
            {
                LocalTelemetryFrame first = liveFrames[0];
                ApplyInterpolated(first, first, 1f, dt, 0f);
                return;
            }

            LocalTelemetryFrame last = liveFrames[liveFrames.Count - 1];
            if (renderTime >= last.time)
            {
                // Brief Wi-Fi gap: hold actor poses and gently extrapolate ball trajectory up to 55 ms.
                float extra = Mathf.Min(renderTime - last.time, MaxExtrapolation);
                ApplyInterpolated(last, last, 1f, dt, extra);
                return;
            }

            // Find bracketing pair [a, b] where a.time <= renderTime <= b.time.
            int idx = 0;
            while (idx + 1 < liveFrames.Count - 1 && liveFrames[idx + 1].time < renderTime)
                idx++;

            LocalTelemetryFrame a = liveFrames[idx];
            LocalTelemetryFrame b = liveFrames[idx + 1];
            float span = b.time - a.time;
            float alpha = span > 1e-4f ? Mathf.Clamp01((renderTime - a.time) / span) : 1f;
            ApplyInterpolated(a, b, alpha, dt, 0f);
        }

        private void StepReplay(float dt)
        {
            if (replayDecoded.Count < 2)
            {
                playingReplay = false;
                return;
            }

            replayTime += dt * replaySpeed;
            if (replayTime >= replayEndTime)
            {
                playingReplay = false;
                ResetCamera();
                return;
            }

            while (replayCursor + 1 < replayDecoded.Count - 1 && replayDecoded[replayCursor + 1].time < replayTime)
                replayCursor++;

            LocalTelemetryFrame a = replayDecoded[replayCursor];
            LocalTelemetryFrame b = replayDecoded[replayCursor + 1];
            float span = b.time - a.time;
            float alpha = span > 1e-4f ? Mathf.Clamp01((replayTime - a.time) / span) : 1f;
            ApplyInterpolated(a, b, alpha, dt, 0f);
        }

        private void ApplyInterpolated(LocalTelemetryFrame a, LocalTelemetryFrame b, float t, float dt, float extrapolateDt)
        {
            bool ballJustAppeared = b.BallVisible && !a.BallVisible;
            Vector3 ballPos = ballJustAppeared ? b.ballPos : Vector3.Lerp(a.ballPos, b.ballPos, t);
            Vector3 ballVel = ballJustAppeared ? b.ballVel : Vector3.Lerp(a.ballVel, b.ballVel, t);

            if (extrapolateDt > 0f && b.BallVisible && ballVel.sqrMagnitude > 1f)
                ballPos += ballVel * extrapolateDt + 0.5f * Physics.gravity * (extrapolateDt * extrapolateDt);

            if (ballVisual != null)
            {
                ballVisual.gameObject.SetActive(b.BallVisible);
                ballVisual.position = ballPos;
            }
            if (batVisual != null)
            {
                batVisual.position = Vector3.Lerp(a.batPos, b.batPos, t);
                batVisual.rotation = Quaternion.Slerp(a.batRot, b.batRot, t);
            }
            if (batterHeadVisual != null)
            {
                Quaternion hr = Quaternion.Slerp(a.headRot, b.headRot, t);
                Vector3 hp = Vector3.Lerp(a.headPos, b.headPos, t) + hr * EyeToHeadCentre;
                batterHeadVisual.SetPositionAndRotation(hp, hr);
            }

            int fielderSlot = 0;
            for (int i = 0; i < b.actorCount; i++)
            {
                LocalTelemetryActor ab = b.actors[i];
                LocalTelemetryActor aa = i < a.actorCount ? a.actors[i] : ab;

                Transform target = null;
                Transform[] bones = null;
                if (ab.role == 0) { target = bowlerVisual; bones = bowlerBones; }
                else if (ab.role == 1) { target = keeperVisual; bones = keeperBones; }
                else if (fielderVisuals != null && fielderSlot < fielderVisuals.Length)
                {
                    target = fielderVisuals[fielderSlot];
                    bones = fielderBones != null && fielderSlot < fielderBones.Length ? fielderBones[fielderSlot] : null;
                    fielderSlot++;
                }

                if (target == null) continue;
                target.SetPositionAndRotation(
                    Vector3.Lerp(aa.position, ab.position, t),
                    Quaternion.Slerp(aa.rotation, ab.rotation, t));

                if (ab.hasBones != 0 && bones != null)
                {
                    if (bones[0] != null)
                        bones[0].localPosition = aa.hasBones != 0
                            ? Vector3.Lerp(aa.hipsLocalPos, ab.hipsLocalPos, t)
                            : ab.hipsLocalPos;
                    int baseIdx = i * LocalTelemetryBones.Count;
                    for (int bi = 0; bi < LocalTelemetryBones.Count; bi++)
                    {
                        Transform bone = bones[bi];
                        if (bone == null) continue;
                        Quaternion rb = b.boneLocalRots[baseIdx + bi];
                        bone.localRotation = aa.hasBones != 0 && i < a.actorCount
                            ? Quaternion.Slerp(a.boneLocalRots[baseIdx + bi], rb, t)
                            : rb;
                    }
                }
            }

            if (b.StumpsDisturbed && stumpVisuals != null)
            {
                for (int i = 0; i < b.stumpCount && i < stumpVisuals.Length; i++)
                {
                    if (stumpVisuals[i] == null) continue;
                    if (a.StumpsDisturbed && i < a.stumpCount)
                    {
                        stumpVisuals[i].SetPositionAndRotation(
                            Vector3.Lerp(a.stumps[i].position, b.stumps[i].position, t),
                            Quaternion.Slerp(a.stumps[i].rotation, b.stumps[i].rotation, t));
                    }
                    else
                    {
                        stumpVisuals[i].SetPositionAndRotation(b.stumps[i].position, b.stumps[i].rotation);
                    }
                }
            }

            StepBroadcastCamera(b, ballPos, ballVel, dt);
        }

        private void StepBroadcastCamera(LocalTelemetryFrame f, Vector3 ballPos, Vector3 ballVel, float dt)
        {
            if (broadcastLens == null)
                return;

            Vector3 targetAim = camHomeForward;
            float targetFov = TightFov;

            if (f.HasContact && f.time > f.contactTime)
            {
                Vector3 toBall = ballPos - camPosition;
                if (toBall.sqrMagnitude > 1e-4f)
                    targetAim = toBall.normalized;
                if (f.time - f.contactTime > HoldTight)
                {
                    float apart = Vector3.Angle(toBall, f.contactPoint - camPosition);
                    float wide = Mathf.Clamp(TightFov + apart * FramePerDegree, TightFov, WideFov);
                    float pace = ballVel.magnitude;
                    float settle = Mathf.InverseLerp(FastPace, SlowPace, pace);
                    bool gone = new Vector2(ballPos.x, ballPos.z).magnitude > BoundaryRadius;
                    float close = gone ? CrowdFov : FielderFov;
                    targetFov = Mathf.Lerp(wide, Mathf.Min(wide, close), settle);
                }
            }

            camAim = Vector3.Slerp(camAim, targetAim, 1f - Mathf.Exp(-PanRate * dt)).normalized;
            float rate = targetFov > camFov ? ZoomOutRate : ZoomInRate;
            camFov = Mathf.Lerp(camFov, targetFov, 1f - Mathf.Exp(-rate * dt));
            ApplyCamera();
        }

        private void ApplyCamera()
        {
            if (broadcastLens == null) return;
            broadcastLens.transform.SetPositionAndRotation(camPosition, Quaternion.LookRotation(camAim, Vector3.up));
            broadcastLens.fieldOfView = camFov;
        }

        private void ResetStumps()
        {
            if (stumpVisuals == null || initialStumpPos == null) return;
            for (int i = 0; i < stumpVisuals.Length; i++)
            {
                if (stumpVisuals[i] == null) continue;
                stumpVisuals[i].SetPositionAndRotation(initialStumpPos[i], initialStumpRot[i]);
            }
        }

        private void ClearLiveBuffer()
        {
            for (int i = 0; i < liveFrames.Count; i++)
                ReturnFrame(liveFrames[i]);
            liveFrames.Clear();
            playout.ResetTimeline();
        }

        private LocalTelemetryFrame RentFrame() =>
            framePool.Count > 0 ? framePool.Pop() : new LocalTelemetryFrame();

        private void ReturnFrame(LocalTelemetryFrame f)
        {
            if (f != null && framePool.Count < MaxLiveFrames + 8)
                framePool.Push(f);
        }
    }
}
