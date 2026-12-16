using NUnit.Framework;
using UnityEngine;

public class UmpireFreeHitTests
{
    private static UmpireSignals Umpire(out GameObject go)
    {
        go = new GameObject("umpire", typeof(Animator));
        return go.AddComponent<UmpireSignals>();
    }

    [Test]
    public void AFreeHitAlreadyMadeIsNotMadeAgainAtLaterBalls()
    {
        UmpireSignals u = Umpire(out GameObject go);
        try
        {
            u.Signal(UmpireSignal.FreeHit, -60f);      // made, and long since down
            u.EndForNextBall();
            Assert.AreEqual(UmpireSignal.None, u.Showing);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void AFreeHitStillToComeIsMadeAsTheNextBallStarts()
    {
        UmpireSignals u = Umpire(out GameObject go);
        try
        {
            u.Signal(UmpireSignal.NoBall);
            u.Queue(UmpireSignal.FreeHit);
            u.EndForNextBall();
            Assert.AreEqual(UmpireSignal.FreeHit, u.Showing);
        }
        finally { Object.DestroyImmediate(go); }
    }
}
