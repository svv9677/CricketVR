using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > CricketVR > Add Outdoor Echo. Adds to GameMixer one Echo group (Receive, then SFX Reverb,
/// wet only) and a Send to it from the Bat, Stumps and Fielders groups, with the echo's level, decay
/// and delay exposed for OutdoorEcho. By reflection, as AudioMixerBuilder is. Does nothing if the
/// group is already there.
/// </summary>
public static class OutdoorEchoBuilder
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private const float SendDb = -4f;

    private static Type EditorType(string name) => typeof(Editor).Assembly.GetType("UnityEditor.Audio." + name);
    private static object Call(object on, string method, params object[] args) =>
        on.GetType().GetMethods(Any).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(on, args);
    private static object Get(object on, string property) => on.GetType().GetProperty(property, Any).GetValue(on);

    [MenuItem("Tools/CricketVR/Add Outdoor Echo")]
    public static void Build()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(AudioMixerBuilder.MixerPath);
        if (mixer == null || mixer.FindMatchingGroups("Master/Echo").Length > 0)
        {
            Debug.Log("[OutdoorEchoBuilder] No mixer, or it already has the echo.");
            return;
        }
        object snapshot = Get(mixer, "TargetSnapshot");
        object master = Get(mixer, "masterGroup");
        object echo = Call(mixer, "CreateNewGroup", "Echo", false);
        Call(mixer, "AddChildToParent", echo, master);

        object receive = AddEffect(mixer, echo, "Receive", 0);
        object reverb = AddEffect(mixer, echo, "SFX Reverb", 1);
        foreach (var (name, value) in new[]
        {
            ("Dry Level", -10000f), ("Room", 0f), ("Room HF", -1500f), ("Decay Time", 0.8f), ("Decay HF Ratio", 0.5f),
            ("Reflections", -600f), ("Reflect Delay", 0.12f), ("Reverb", -400f), ("Reverb Delay", 0.05f),
            ("Diffusion", 70f), ("Density", 70f),
        })
            Call(reverb, "SetValueForParameter", mixer, snapshot, name, value);
        Call(echo, "SetValueForVolume", mixer, snapshot, OutdoorEcho.Off.db);

        foreach (GameAudio.Channel channel in new[] { GameAudio.Channel.Bat, GameAudio.Channel.Stumps, GameAudio.Channel.Fielders })
        {
            object group = mixer.FindMatchingGroups("Master/" + channel)[0];
            object send = AddEffect(mixer, group, "Send", ((Array)Get(group, "effects")).Length);
            send.GetType().GetProperty("sendTarget", Any).SetValue(send, receive);
            Call(send, "SetValueForMixLevel", mixer, snapshot, SendDb);
        }

        Expose(mixer, Activator.CreateInstance(EditorType("AudioGroupParameterPath"), echo, Call(echo, "GetGUIDForVolume")),
               Call(echo, "GetGUIDForVolume"), OutdoorEcho.Level);
        foreach (var (parameter, exposed) in new[] { ("Decay Time", OutdoorEcho.Decay), ("Reflect Delay", OutdoorEcho.Delay) })
        {
            object guid = Call(reverb, "GetGUIDForParameter", parameter);
            Expose(mixer, Activator.CreateInstance(EditorType("AudioEffectParameterPath"), echo, reverb, guid), guid, exposed);
        }

        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
        Debug.Log("[OutdoorEchoBuilder] Echo added to " + AudioMixerBuilder.MixerPath);
    }

    private static object AddEffect(UnityEngine.Object mixer, object group, string name, int index)
    {
        var effect = (UnityEngine.Object)Activator.CreateInstance(EditorType("AudioMixerEffectController"), name);
        effect.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
        AssetDatabase.AddObjectToAsset(effect, mixer);
        Call(effect, "PreallocateGUIDs");
        Call(group, "InsertEffect", effect, index);
        return effect;
    }

    private static void Expose(object mixer, object path, object guid, string name)
    {
        Call(mixer, "AddExposedParameter", path);
        PropertyInfo exposed = mixer.GetType().GetProperty("exposedParameters", Any);
        var list = (Array)exposed.GetValue(mixer);
        Type type = EditorType("ExposedAudioParameter");
        for (int i = 0; i < list.Length; i++)
        {
            object p = list.GetValue(i);
            if (!type.GetField("guid", Any).GetValue(p).Equals(guid))
                continue;
            type.GetField("name", Any).SetValue(p, name);
            list.SetValue(p, i);
        }
        exposed.SetValue(mixer, list);
    }
}
