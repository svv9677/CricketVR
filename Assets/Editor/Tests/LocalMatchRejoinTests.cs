using CricketVR.LocalMatch;
using NUnit.Framework;
using UnityEngine;

/// <summary>What the headset makes of the relay's room_joined reply.</summary>
public class LocalMatchRejoinTests
{
    [TearDown]
    public void Leave() => LocalMatchSession.Clear();

    static LocalWireMessage Parse(string json) => JsonUtility.FromJson<LocalWireMessage>(json);

    [Test]
    public void FirstJoinKeepsTheLaptopsSetupAndSetsNoField()
    {
        LocalWireMessage msg = Parse("{\"type\":\"room_joined\",\"code\":\"1234\",\"config\":" +
            "{\"player1\":\"Asha\",\"player2\":\"Ben\",\"player1BatsFirst\":true,\"overs\":2,\"wickets\":3}," +
            "\"matchState\":null,\"lastField\":null}");

        LocalMatchSession.StartVRSession(msg.code, msg.config, msg.matchState, msg.lastField);

        Assert.AreEqual("Asha", LocalMatchSession.Machine.State.battingPlayer);
        Assert.AreEqual(2, LocalMatchSession.Machine.State.totalOvers);
        Assert.IsNull(LocalMatchSession.PendingField);
    }

    [Test]
    public void RejoinRestoresTheCachedScoreAndField()
    {
        LocalWireMessage msg = Parse("{\"type\":\"room_joined\",\"code\":\"1234\",\"config\":{\"overs\":2}," +
            "\"matchState\":{\"phase\":1,\"totalOvers\":2,\"runs\":17,\"battingPlayer\":\"Asha\"}," +
            "\"lastField\":{\"xs\":[1,2,3,4,5,6,7,8,9],\"zs\":[9,8,7,6,5,4,3,2,1]}}");

        LocalMatchSession.StartVRSession(msg.code, msg.config, msg.matchState, msg.lastField);

        Assert.AreEqual(17, LocalMatchSession.Machine.State.runs);
        Assert.AreEqual(9f, LocalMatchSession.PendingField.xs[8]);
    }
}
