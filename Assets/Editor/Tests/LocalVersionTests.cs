using System.Collections.Generic;
using System.Linq;
using CricketVR.LocalMatch;
using NUnit.Framework;

/// <summary>The two devices telling each other their version (LocalVersion).</summary>
public class LocalVersionTests
{
    /// Everything sent, as it is at LocalVersion.Current. When this test fails, what is sent has changed:
    /// add one to LocalVersion.Current, and put the new number and text here.
    private const int At = 4;
    private const string Shape = "LocalBallReport=14/f81a657a LocalBallResult=13/180a2960 LocalDeliveryCommand=12/9141848d LocalFieldUpdate=3/aeab26aa LocalInningsSummary=8/32d34b5a LocalMatchConfig=17/fb5b118b LocalMatchListing=2/141a4b40 LocalMatchState=31/d52a43b8 LocalReview=21/e84bcfe5 LocalWireMessage=29/7413a239";

    [Test]
    public void AChangeInWhatIsSentNeedsANewVersion()
    {
        Assert.AreEqual(Shape, ShapeNow(), "what is sent has changed: see the comment here. Now: " + ShapeNow());
        Assert.AreEqual(At, LocalVersion.Current);
    }

    /// Each class's own fields, by number and a checksum of their names and types.
    private static string ShapeNow()
    {
        var seen = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
        void Add(System.Type t)
        {
            if (t.IsArray) t = t.GetElementType();
            if (t.IsGenericType) t = t.GetGenericArguments()[0];
            if (t.Namespace != typeof(LocalWireMessage).Namespace || t.IsEnum || seen.ContainsKey(t.Name))
                return;
            seen[t.Name] = "";
            var fields = t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                          .OrderBy(f => f.Name, System.StringComparer.Ordinal).ToArray();
            uint sum = 2166136261;
            foreach (char c in string.Join(",", fields.Select(f => f.Name + ":" + f.FieldType.Name)))
                sum = (sum ^ c) * 16777619;
            seen[t.Name] = $"{fields.Length}/{sum:x8}";
            foreach (var f in fields)
                Add(f.FieldType);
        }
        Add(typeof(LocalWireMessage));
        return string.Join(" ", seen.Select(p => $"{p.Key}={p.Value}"));
    }

    [Test]
    public void OnlyADifferenceIsMentioned()
    {
        Assert.IsEmpty(LocalVersion.Message(LocalVersion.Current, true));
        Assert.IsEmpty(LocalVersion.Message(LocalVersion.Current, false));
        StringAssert.Contains("Reload", LocalVersion.Message(0, true));
        StringAssert.Contains("Install", LocalVersion.Message(LocalVersion.Current + 1, true));
        StringAssert.Contains("Install", LocalVersion.Message(0, false));
        StringAssert.Contains("Reload", LocalVersion.Message(LocalVersion.Current + 1, false));
    }
}
