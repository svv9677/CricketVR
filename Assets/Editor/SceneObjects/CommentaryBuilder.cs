using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Places the Commentator under the match scene's Systems: its voice (2D: he is in the box, not on the
/// field) and its caption, over the ball's result at the bowler's stumps. Run again: put back as here.
/// </summary>
public static class CommentaryBuilder
{
    /// Above BallResultText (3.4 m up, about 2 m tall with its own caption).
    private const float Height = 5.2f;

    [MenuItem("CricketVR/Scene Objects/Build Commentary")]
    public static void Build()
    {
        Scene scene = SceneObjectAssets.Open(StadiumBuilderUtil.MatchScene);
        GameObject go = StadiumBuilderUtil.SystemsChild(scene, "Commentary");
        AudioSource voice = StadiumBuilderUtil.Ensure<AudioSource>(go);
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        voice.priority = 10;
        Commentator c = StadiumBuilderUtil.Ensure<Commentator>(go);

        Transform old = go.transform.Find("Caption");
        GameObject cap = old != null ? old.gameObject : new GameObject("Caption");
        cap.transform.SetParent(go.transform, false);
        GameObject result = SceneObjectAssets.Root(scene, BallResultTextBuilder.ObjectName);
        float x = result != null ? result.transform.position.x : -10.4f;
        cap.transform.position = new Vector3(x, Height, 0f);
        TextMeshPro text = StadiumBuilderUtil.Ensure<TextMeshPro>(cap);
        text.fontSize = 4.2f;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.rectTransform.sizeDelta = new Vector2(13f, 1.6f);
        text.color = new Color(0.94f, 0.95f, 0.97f);
        var soft = AssetDatabase.LoadAssetAtPath<Material>(BallResultTextBuilder.MaterialPath);
        if (soft != null) text.fontSharedMaterial = soft;
        text.text = "";
        StadiumBuilderUtil.SetRef(c, "caption", text);
        SceneObjectAssets.Save(scene);
        Debug.Log("[CommentaryBuilder] Commentator placed in " + StadiumBuilderUtil.MatchScene);
    }
}
