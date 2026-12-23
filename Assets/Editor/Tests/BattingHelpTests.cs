using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// The Easy bat's help (BattingHelp): mistimed and off-middle hits keep their power, a dead bat stays dead.
public class BattingHelpTests
{
    private BatContact.Blade blade;
    private float scale;
    private static readonly Vector3 Ball = Vector3.right * 28f;
    private static readonly Quaternion FaceToBowler = Quaternion.LookRotation(Vector3.up, Vector3.left);

    [OneTimeSetUp]
    public void LoadBat()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Prefabs/Bat.prefab");
        blade = BatGeometry.FitBlade(prefab.GetComponent<MeshFilter>().sharedMesh.vertices);
        scale = prefab.transform.localScale.x;
    }

    private BatContact.Hit At(float z, Vector3 normal) => new BatContact.Hit
    { localBat = new Vector3(0f, blade.faceY, z), localNormal = normal, rotation = FaceToBowler };

    private Vector3 Plain(BatContact.Hit hit, float bat) =>
        BatContact.Respond(hit, blade, scale, Ball, Vector3.left * bat * 0.9f, BallFlight.Mass, 4f).velocity;

    private Vector3 Helped(BatContact.Hit hit, float batNow, float peak)
    {
        var swing = new BattingHelp.Swing();
        swing.Add(Vector3.left * peak, 0.95f);
        swing.Add(Vector3.left * batNow, 1f);
        BatContact.Hit h = BattingHelp.TowardMiddle(hit, blade, Ball);
        Vector3 v = BattingHelp.Velocity(Vector3.left * batNow, h.rotation * h.localNormal, swing, 1f);
        return BatContact.Respond(h, blade, scale, Ball, v, BallFlight.Mass, 4f).velocity;
    }

    [Test]
    public void OnlyEasyHelps()
    {
        Assert.IsTrue(BattingHelp.For(eDifficulty.Easy));
        Assert.IsFalse(BattingHelp.For(eDifficulty.Medium));
        Assert.IsFalse(BattingHelp.For(eDifficulty.Hard));
    }

    [Test]
    public void AShotJustPastItsPeakReachesTheRope()
    {
        // 16 m/s at the peak, 6 when it met the ball, high on the blade.
        BatContact.Hit high = At(blade.shoulderZ - 0.1f, Vector3.up);
        float plain = Plain(high, 6f).magnitude, helped = Helped(high, 6f, 16f).magnitude;
        Debug.Log($"[BattingHelpTests] past the peak, high on the bat: {plain:F1} -> {helped:F1} m/s");
        Assert.Less(plain, 12f);
        Assert.Greater(helped, 21f);
    }

    [Test]
    public void TheEndOfTheToeComesOffTheFace()
    {
        BatContact.Hit toe = At(blade.toeZ, new Vector3(0f, 0.3f, -0.95f).normalized);
        Vector3 v = Helped(toe, 14f, 14f);
        Assert.Less(v.x, -18f, "back toward the bowler, with pace");
    }

    [Test]
    public void ADeadBatStaysDead()
    {
        BatContact.Hit middle = At(blade.sweetZ, Vector3.up);
        Assert.AreEqual(Plain(middle, 0f).magnitude, Helped(middle, 0f, 0f).magnitude, 0.01f);
        // Drawing the bat back is not a swing at the ball.
        Assert.AreEqual(Plain(middle, 0f).magnitude, Helped(middle, 0f, -15f).magnitude, 0.01f);
    }

    [Test]
    public void AnOldSwingIsForgotten()
    {
        var swing = new BattingHelp.Swing();
        swing.Add(Vector3.left * 20f, 1f);
        Assert.AreEqual(20f, swing.Peak(Vector3.left, 1f + BattingHelp.PeakWindow * 0.9f), 1e-4f);
        Assert.AreEqual(0f, swing.Peak(Vector3.left, 1f + BattingHelp.PeakWindow * 1.1f), 1e-4f);
        swing.Clear();
        Assert.AreEqual(0f, swing.Peak(Vector3.left, 1f));
    }

    [Test]
    public void TheBackOfTheBatGetsNoHelp()
    {
        BatContact.Hit back = At(blade.toeZ, Vector3.down);
        Assert.AreEqual(back.localBat, BattingHelp.TowardMiddle(back, blade, Ball).localBat);
    }
}
