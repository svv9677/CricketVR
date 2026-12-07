using System;
using System.Collections.Generic;
using CricketVR.LocalMatch;
using NUnit.Framework;

/// <summary>
/// The browser's live view plays the headset's telemetry through <see cref="LivePlayoutClock"/>.
/// These tests drive it with a made-up link: packets stamped by a headset clock, delivered in order
/// after a delay, and read by a browser ticking at 60 frames a second on an unrelated clock.
/// </summary>
public class LivePlayoutClockTests
{
    private const double BrowserClockOffset = 500.0;
    private const double Frame = 1.0 / 60.0;
    private const float MaxLead = 0.055f;

    private struct Packet
    {
        public float sim;
        public double arrival;
    }

    private sealed class Link
    {
        public readonly LivePlayoutClock Clock = new LivePlayoutClock();
        public double Now;
        public double Spacing = 0.025;
        public double Delay = 0.040;
        public double HeadsetClockOffset;
        public bool Sending = true;
        public bool HasPacket;
        public float Newest;
        public float Render;

        private readonly Queue<Packet> inFlight = new Queue<Packet>();
        private double nextSend;
        private double lastArrival;

        public void Resume()
        {
            nextSend = Now;
            Sending = true;
        }

        public void Step(double frame = Frame)
        {
            double end = Now + frame;
            while (Sending && nextSend <= end)
            {
                // One ordered stream: a delayed packet holds back the ones behind it.
                double arrival = Math.Max(lastArrival, nextSend + Delay);
                lastArrival = arrival;
                inFlight.Enqueue(new Packet { sim = (float)(nextSend + HeadsetClockOffset), arrival = arrival });
                nextSend += Spacing;
            }
            Now = end;

            while (inFlight.Count > 0 && inFlight.Peek().arrival <= Now)
            {
                Packet p = inFlight.Dequeue();
                Clock.OnPacket(p.sim, p.arrival + BrowserClockOffset);
                Newest = p.sim;
                HasPacket = true;
            }
            if (HasPacket)
                Render = Clock.Tick(Now + BrowserClockOffset, Newest, MaxLead);
        }

        public void Run(double seconds, Action<Link, float> eachFrame = null)
        {
            double until = Now + seconds;
            while (Now < until - 1e-9)
            {
                float before = Render;
                Step();
                eachFrame?.Invoke(this, before);
            }
        }
    }

    [Test]
    public void SteadyStream_PlaysAtBrowserSpeed_AndNeverRunsOutOfPackets()
    {
        var link = new Link();
        link.Run(1.0);

        link.Run(4.0, (l, before) =>
        {
            Assert.AreEqual(Frame, l.Render - before, Frame * 0.02, "playback must advance one browser frame per frame");
            Assert.Less(l.Render, l.Newest, "playback must stay behind the newest packet");
        });
        Assert.AreEqual(LivePlayoutClock.MinDelay, link.Clock.TargetDelay, 1e-4f, "a clean link sits at the floor");
    }

    [Test]
    public void SlowSendRate_DelayCoversTheGapBetweenPackets()
    {
        var link = new Link { Spacing = 0.100 };
        link.Run(1.0);

        link.Run(4.0, (l, before) => Assert.Less(l.Render, l.Newest, "ten packets a second must still never run dry"));
        Assert.GreaterOrEqual(link.Clock.TargetDelay, 0.100f);
        Assert.Less(link.Clock.TargetDelay, 0.130f);
    }

    [Test]
    public void LatePackets_RaiseTheDelay_AndPlaybackNeverGoesBackwards()
    {
        var link = new Link();
        link.Run(2.0);

        link.Delay = 0.160;     // the link gets 120 ms slower
        link.Run(3.0, (l, before) => Assert.GreaterOrEqual(l.Render, before, "playback must not step backwards"));

        Assert.GreaterOrEqual(link.Clock.TargetDelay, 0.120f + 0.025f, "delay must cover the lateness plus one packet gap");
        link.Run(1.0, (l, before) => Assert.Less(l.Render, l.Newest, "the raised delay must stop the freezes"));
    }

    [Test]
    public void Delay_RelaxesOnceTheLinkSettles()
    {
        var link = new Link();
        link.Run(2.0);
        link.Delay = 0.160;
        link.Run(1.0);
        float raised = link.Clock.TargetDelay;

        link.Delay = 0.040;
        link.Run(40.0);

        Assert.Greater(raised, 0.14f);
        Assert.Less(link.Clock.TargetDelay, 0.08f, "the cushion must shrink back once packets are on time again");
    }

    [Test]
    public void SlowBrowserFrame_DoesNotLeavePlaybackBehind()
    {
        var link = new Link();
        link.Run(2.0);
        float delayBefore = link.Clock.TargetDelay;
        float before = link.Render;

        link.Step(0.200);       // the browser takes 200 ms over one frame

        Assert.AreEqual(0.200, link.Render - before, 0.005, "playback must jump the full 200 ms, not fall behind and chase");
        Assert.AreEqual(delayBefore, link.Clock.TargetDelay, 1e-4f, "a slow frame is not a slow network");
    }

    [Test]
    public void OutOfPackets_WaitsJustPastTheNewestOne()
    {
        var link = new Link();
        link.Run(2.0);

        link.Sending = false;
        link.Run(1.0);

        Assert.AreEqual(link.Newest + MaxLead, link.Render, 1e-3f);
    }

    [Test]
    public void HeadsetPause_StartsOverInsteadOfLaggingBehind()
    {
        var link = new Link();
        link.Run(2.0);

        // The headset's clock stops for a second (pause menu), then carries on from where it was.
        link.Sending = false;
        link.Run(1.0);
        link.HeadsetClockOffset -= 1.0;
        link.Resume();
        link.Run(0.5);

        float behind = link.Newest - link.Render;
        Assert.Greater(behind, 0f);
        Assert.Less(behind, link.Clock.TargetDelay + 0.03f, "playback must be back within its normal delay");
    }

    [Test]
    public void NewTimeline_KeepsWhatItLearnedAboutTheLink()
    {
        var link = new Link { Delay = 0.040 };
        link.Run(2.0);
        link.Delay = 0.140;
        link.Run(1.0);
        float learned = link.Clock.TargetDelay;

        // New ball: the headset restarts its timestamps from zero.
        link.Clock.ResetTimeline();
        link.HeadsetClockOffset = -link.Now;
        link.Run(0.2);

        Assert.Greater(learned, 0.12f);
        Assert.GreaterOrEqual(link.Clock.TargetDelay, learned * 0.9f, "the delay must carry over to the next ball");
        Assert.Less(link.Render, link.Newest);
    }
}
