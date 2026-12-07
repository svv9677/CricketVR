using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > CricketVR > Add Outdoor Echo. Adds to GameMixer one Echo group (Receive, then SFX Reverb,
/// wet only) and a Send to it from the Bat, Stumps and Fielders groups, with the echo's level, decay
/// and delay exposed for OutdoorEcho. By reflection, as AudioMixerBuilder is. Run again on a mixer that
/// has the group, it only sets the reverb's sound and the sends.
/// </summary>
public static class OutdoorEchoBuilder
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    /// How much of each group goes to the echo (dB): voices less, so a call is not doubled.
    private const float SendDb = -4f, VoiceSendDb = -12f;
    private static readonly GameAudio.Channel[] Sent = { GameAudio.Channel.Bat, GameAudio.Channel.Stumps, GameAudio.Channel.Fielders };

    private static Type EditorType(string name) => typeof(Editor).Assembly.GetType("UnityEditor.Audio." + name);
    private static object Call(object on, string method, params object[] args) =>
        on.GetType().GetMethods(Any).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(on, args);
    private static object Get(object on, string property) => on.GetType().GetProperty(property, Any).GetValue(on);

    [MenuItem("Tools/CricketVR/Add Outdoor Echo")]
    public static void Build()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(AudioMixerBuilder.MixerPath);
        if (mixer == null)
        {
            Debug.LogError("[OutdoorEchoBuilder] No mixer.");
            return;
        }
        if (mixer.FindMatchingGroups("Master/Echo").Length > 0)
        {
            Tune(mixer);
            return;
        }
        object snapshot = Get(mixer, "TargetSnapshot");
        object master = Get(mixer, "masterGroup");
        object echo = Call(mixer, "CreateNewGroup", "Echo", false);
        Call(mixer, "AddChildToParent", echo, master);

        object receive = AddEffect(mixer, echo, "Receive", 0);
        object reverb = AddEffect(mixer, echo, "SFX Reverb", 1);
        Call(echo, "SetValueForVolume", mixer, snapshot, OutdoorEcho.Off.db);

        foreach (GameAudio.Channel channel in Sent)
        {
            object group = mixer.FindMatchingGroups("Master/" + channel)[0];
            object send = AddEffect(mixer, group, "Send", ((Array)Get(group, "effects")).Length);
            send.GetType().GetProperty("sendTarget", Any).SetValue(send, receive);
        }

        Expose(mixer, Activator.CreateInstance(EditorType("AudioGroupParameterPath"), echo, Call(echo, "GetGUIDForVolume")),
               Call(echo, "GetGUIDForVolume"), OutdoorEcho.Level);
        foreach (var (parameter, exposed) in new[] { ("Decay Time", OutdoorEcho.Decay), ("Reflect Delay", OutdoorEcho.Delay) })
        {
            object guid = Call(reverb, "GetGUIDForParameter", parameter);
            Expose(mixer, Activator.CreateInstance(EditorType("AudioEffectParameterPath"), echo, reverb, guid), guid, exposed);
        }

        Tune(mixer);
    }

    /// The reverb's sound (wet only; the tail dull and diffuse, no early slap) and the sends.
    private static void Tune(UnityEngine.Audio.AudioMixer mixer)
    {
        object snapshot = Get(mixer, "TargetSnapshot");
        object reverb = Effect(mixer.FindMatchingGroups("Master/Echo")[0], "SFX Reverb");
        foreach (var (name, value) in new[]
        {
            ("Dry Level", -10000f), ("Room", 0f), ("Room HF", -3500f), ("Decay Time", OutdoorEcho.Off.decay),
            ("Decay HF Ratio", 0.3f), ("Reflections", -1400f), ("Reflect Delay", OutdoorEcho.Off.delay),
            ("Reverb", -600f), ("Reverb Delay", 0.1f), ("Diffusion", 100f), ("Density", 100f),
        })
            Call(reverb, "SetValueForParameter", mixer, snapshot, name, value);
        foreach (GameAudio.Channel channel in Sent)
            Call(Effect(mixer.FindMatchingGroups("Master/" + channel)[0], "Send"), "SetValueForMixLevel", mixer, snapshot,
                 channel == GameAudio.Channel.Fielders ? VoiceSendDb : SendDb);
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
        Debug.Log("[OutdoorEchoBuilder] Echo set in " + AudioMixerBuilder.MixerPath);
    }

    private static object Effect(object group, string name) =>
        ((Array)Get(group, "effects")).Cast<object>().First(e => (string)Get(e, "effectName") == name);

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
