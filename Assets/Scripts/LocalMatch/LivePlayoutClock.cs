using System;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Decides which moment of the headset's telemetry the browser should be showing right now.
    ///
    /// The headset stamps every packet with its own clock. This class learns the offset between that
    /// clock and the browser's from the packets that arrive fastest, then plays back at the browser's
    /// own pace, a fixed distance behind. Playback therefore runs at a steady 1x: a late packet, a
    /// burst of packets, or a slow browser frame no longer speeds it up, slows it down, or leaves it
    /// trailing behind.
    ///
    /// The distance behind (<see cref="TargetDelay"/>) is the smallest that keeps a packet in hand:
    /// one packet spacing plus how late packets have recently been. It grows at once when a packet
    /// is late and shrinks back over the next several seconds once the link settles.
    ///
    /// No Unity types, so it runs in plain C# tests.
    /// </summary>
    public sealed class LivePlayoutClock
    {
        public const float MinDelay = 0.06f;
        public const float MaxDelay = 0.25f;

        private const float SafetyMargin = 0.005f;
        private const float LateHeadroom = 1.25f;
        private const float MaxSpacing = 0.15f;
        private const float SpacingDecaySeconds = 1.5f;
        private const float LateDecaySeconds = 8f;
        /// <summary>Lets the offset follow clock drift between the two devices (seconds per second).</summary>
        private const double BaselineLeak = 0.001;
        /// <summary>A packet this late means the headset clock stopped (pause) or the link stalled: start over.</summary>
        private const float ResyncLateness = 0.4f;
        private const float SnapError = 0.4f;
        private const float SlewGain = 2f;
        private const float MaxSlowDown = 0.12f;
        private const float MaxSpeedUp = 0.15f;

        private bool hasBaseline;
        private double baseline;            // headset time minus browser time, for the fastest packets
        private double lastPacketWall;
        private float lastPacketSim;
        private float spacingPeak;
        private float latePeak;

        private bool hasRender;
        private double renderTime;
        private double lastTickWall;

        /// <summary>How far behind the newest possible packet playback currently sits, in seconds.</summary>
        public float TargetDelay { get; private set; } = MinDelay;

        /// <summary>True once a packet has arrived on the current timeline.</summary>
        public bool IsRunning => hasBaseline;

        /// <summary>
        /// The headset restarted its timestamps (new ball). What was learned about the link is kept,
        /// so the next ball starts with the right delay instead of relearning it.
        /// </summary>
        public void ResetTimeline()
        {
            hasBaseline = false;
            hasRender = false;
        }

        /// <param name="simTime">The packet's headset timestamp, in seconds.</param>
        /// <param name="wallNow">The browser's clock when the packet arrived, in seconds.</param>
        public void OnPacket(float simTime, double wallNow)
        {
            double sample = simTime - wallNow;
            if (!hasBaseline)
            {
                baseline = sample;
                hasBaseline = true;
            }
            else
            {
                float wallDt = (float)Math.Max(0.0, wallNow - lastPacketWall);
                baseline -= BaselineLeak * wallDt;
                spacingPeak *= (float)Math.Exp(-wallDt / SpacingDecaySeconds);
                latePeak *= (float)Math.Exp(-wallDt / LateDecaySeconds);

                float simDt = simTime - lastPacketSim;
                if (simDt > 0f)
                    spacingPeak = Math.Max(spacingPeak, Math.Min(simDt, MaxSpacing));

                double late = baseline - sample;
                if (late <= 0.0 || late > ResyncLateness)
                    baseline = sample;
                else
                    latePeak = Math.Max(latePeak, (float)late);
            }

            lastPacketWall = wallNow;
            lastPacketSim = simTime;
            float wanted = spacingPeak + latePeak * LateHeadroom + SafetyMargin;
            TargetDelay = Math.Min(Math.Max(wanted, MinDelay), MaxDelay);
        }

        /// <summary>
        /// Advances playback to the browser's current time and returns the headset timestamp to show.
        /// Never moves backwards except when it has to start over.
        /// </summary>
        /// <param name="newestPacketTime">Headset timestamp of the newest packet in hand.</param>
        /// <param name="maxLead">How far past the newest packet playback may run before it waits.</param>
        public float Tick(double wallNow, float newestPacketTime, float maxLead)
        {
            if (!hasBaseline)
                return (float)renderTime;

            double target = wallNow + baseline - TargetDelay;
            double dt = hasRender ? Math.Max(0.0, wallNow - lastTickWall) : 0.0;
            lastTickWall = wallNow;
            renderTime += dt;

            double err = target - renderTime;
            if (!hasRender || Math.Abs(err) > SnapError)
            {
                renderTime = target;
                hasRender = true;
            }
            else
            {
                // The delay changed: drift onto the new target instead of jumping.
                double step = Math.Min(Math.Max(err * SlewGain, -MaxSlowDown), MaxSpeedUp) * dt;
                if (Math.Abs(step) > Math.Abs(err))
                    step = err;
                renderTime += step;
            }

            // Out of packets: wait here. The late packet that ends the wait also raises the delay
            // by about the time spent waiting, so playback resumes at 1x instead of in slow motion.
            double ceiling = (double)newestPacketTime + maxLead;
            if (renderTime > ceiling)
                renderTime = ceiling;
            return (float)renderTime;
        }
    }
}
