using System;
using System.IO;
using UnityEngine;

namespace CricketVR.LocalMatch
{
    public enum eTimingDifficulty
    {
        Easy = 0,
        Medium = 1,
        Hard = 2,
    }

    public enum eTimingGrade
    {
        Green = 0,
        Yellow = 1,
        Red = 2,
    }

    public enum eLocalPhase
    {
        Lobby = 0,
        Live = 1,
        InningsBreak = 2,
        SuperOverBreak = 3,
        MatchOver = 4,
    }

    [Serializable]
    public class LocalMatchConfig
    {
        public string player1 = "Player 1";
        public string player2 = "Player 2";
        public bool player1BatsFirst = true;
        public int overs = 5;
        public int wickets = 5;
        public int venue = (int)eVenue.Stadium;
        public int pitch = (int)ePitch.Flat;
        public int crowd = (int)eCrowd.Packed;
        public int timeOfDay = (int)eTimeOfDay.Afternoon;
        /// (int)eWeather; 0, sunny, from a page without it.
        public int weather = (int)eWeather.Sunny;
        /// Not used since 2026-12-23: each batter plays with his own bat (FamilyProfiles, in the
        /// headset). Still sent, for a headset with an older build.
        public int batShield = (int)eDifficulty.Medium;
        /// The last over of a chase: both players go for this many off six balls (0: an ordinary match).
        public int lastOverTarget;
        public int timingDifficulty = (int)eTimingDifficulty.Medium;
        /// The laptop page's version (LocalVersion); 0 from before there was one.
        public int build;
        /// The bowler is in a headset too (HeadsetBowler): the two change jobs at the innings break.
        public bool headset;
        /// Each player's side (TeamBook ids); empty from a page without teams.
        public string team1 = "", team2 = "";
        /// Nobody bowls from outside: a quick match on the headset, sent out to be watched (WatchCast).
        public bool solo;

        public bool IsLastOver => lastOverTarget > 0;
        /// "5 overs", "1 over", "Last over: 12 to win".
        public string LengthText => IsLastOver ? $"Last over: {lastOverTarget} to win" : overs == 1 ? "1 over" : $"{overs} overs";

        public string FirstBatter => player1BatsFirst ? player1 : player2;
        public string FirstBowler => player1BatsFirst ? player2 : player1;
    }

    [Serializable]
    public class LocalDeliveryCommand
    {
        public int seq;
        public int bowlerIndex;
        public int delivery;            // (int)eDelivery
        public float pitchX;            // world X on pitch
        public float lineZ;             // batter-frame line (+ off side)
        public float speedNorm;         // 0..1 within bowler's speed range
        public bool roundTheWicket;
        public int timingGrade;         // (int)eTimingGrade
        public float timingError;       // -1..+1
        public float scatterPitch;      // applied pitch offset (m)
        public float scatterLine;       // applied line offset (m)
        public bool isNoBall;
    }

    [Serializable]
    public class LocalFieldUpdate
    {
        public string presetName = "";
        public float[] xs = new float[9];
        public float[] zs = new float[9];
    }

    [Serializable]
    public class LocalInningsSummary
    {
        public string battingPlayer = "";
        public string bowlingPlayer = "";
        public int runs;
        public int wickets;
        public int overs;
        public int balls;
        public int fours;
        public int sixes;

        public string ScoreText => $"{runs}/{wickets}";
        public string OversText => $"{overs}.{balls}";
    }

    [Serializable]
    public class LocalMatchState
    {
        public int phase = (int)eLocalPhase.Lobby;
        public int inningsNumber = 1;           // 1, 2, 3 (Super Over 1), 4 (Super Over 2)
        public int target;                      // 0 in innings 1 / SO1; runs+1 in chase
        public string battingPlayer = "Player 1";
        public string bowlingPlayer = "Player 2";
        /// The man on strike and the bowler, of the teams playing.
        public string batterName = "", bowlerName = "";
        public int battingHand = (int)eBattingStyle.RightHanded;
        public int runs;
        public int wickets;
        public int overs;
        public int balls;
        public int totalOvers = 5;
        public int maxWickets = 5;
        public int currentBowlerIndex;
        public int lastOverBowlerIndex = -1;
        public int specialBallsUsedThisOver;
        public bool freeHitNext;
        public bool vrReadyForInnings;
        public bool webReadyForInnings;
        public bool aiBowling;
        public int[] bowlerOversUsed = new int[8];
        /// How tired each bowler is (1 fresh) and how it is going for him, -1 to 1 (BowlerSpell).
        public float[] energy = BowlerSpell.Fresh();
        public float[] form = new float[BowlerSpell.Men];
        public LocalInningsSummary innings1 = new LocalInningsSummary();
        public LocalInningsSummary innings2 = new LocalInningsSummary();
        public LocalInningsSummary superOver1 = new LocalInningsSummary();
        public LocalInningsSummary superOver2 = new LocalInningsSummary();
        public bool isTie;
        public string winnerName = "";
        public string resultText = "";
    }

    [Serializable]
    public class LocalBallResult
    {
        public int seq;
        public string outcomeText = "";
        public int runs;
        public bool isWicket;
        public string howOut = "";      // "Rohit lbw b Khan  12 (9)" (empty: not out)
        public bool isWide;
        public bool isNoBall;
        public bool isFreeHitNext;
        public float speedKph;
        public float pitchX;
        public float lineZ;
        public bool overComplete;
        /// 4 or 6 over the rope off the bat (a no-ball too); 0 from an older headset, and for anything else.
        public int boundary;
        /// What the commentator said of it (Commentary's clip name, "four_2"); empty for nothing.
        public string say = "";
        public LocalMatchState state;
    }

    /// <summary>
    /// An appeal, as the bowler's laptop shows it: the words, whether the bowler may ask for a review, and
    /// what is on the third umpire's screen (from one camera, over the frames the laptop already has).
    /// </summary>
    [Serializable]
    public class LocalReview
    {
        public string title = "", caption = "";
        /// The bowler may ask, for this long.
        public bool mayAsk;
        public float seconds;
        public int bowlerLeft, batterLeft;

        /// Part of the ball to show, in its own time, and the camera.
        public float from, to, speed = 1f, fov = 20f;
        public Vector3 eye, at;
        /// Ball tracking: where it went and was going, and the three answers.
        public bool tracking;
        public Vector3[] path = new Vector3[0], ahead = new Vector3[0];
        public int pitching, impact, wickets;
        public string pitchingText = "", impactText = "", wicketsText = "";

        public BallTracking Read => new BallTracking
        {
            pitching = (eTracking)pitching, impact = (eTracking)impact, wickets = (eTracking)wickets,
            pitchingText = pitchingText, impactText = impactText, wicketsText = wicketsText,
        };
    }

    [Serializable]
    public class LocalMatchListing
    {
        public string code = "", label = "";
    }

    /// <summary>
    /// Flat JSON envelope compatible with Unity's JsonUtility for all control-plane messages.
    /// </summary>
    [Serializable]
    public class LocalWireMessage
    {
        public string type;
        public string code;
        public string token;             // proves a rejoin is the same client
        public string role;
        public string reason;
        public bool connected;
        public bool peerConnected;
        public bool vrConnected;
        public bool left;
        public bool ready;
        public int battingHand;
        public int seq;
        public int bowlerIndex;
        public bool roundTheWicket;
        public bool swapSides;
        public bool aiBowling;
        public int build;               // hello: the headset's version (LocalVersion)
        public bool strikersEnd;        // throw_end
        public long t;

        public LocalMatchConfig config;
        public LocalMatchState state;
        public LocalMatchState matchState;
        public LocalFieldUpdate field;
        public LocalFieldUpdate lastField;
        public LocalDeliveryCommand delivery;
        public LocalBallResult ballResult;
        public LocalReview review;
        public LocalBallReport report;  // ball_report
        public LocalMatchListing[] matches;   // matches: what is being played on this network
    }

    /// <summary>
    /// Canonical humanoid bones streamed for every player (bowler, keeper, 9 fielders) so mocap
    /// bowling actions, keeper dives, fielder sprints, ragdoll dives, and throws reproduce identically
    /// to CricketVR's ReplayActors on the laptop client.
    /// </summary>
    public static class LocalTelemetryBones
    {
        public static readonly HumanBodyBones[] Tracked =
        {
            HumanBodyBones.Hips,
            HumanBodyBones.Spine,
            HumanBodyBones.Chest,
            HumanBodyBones.Neck,
            HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder,
            HumanBodyBones.LeftUpperArm,
            HumanBodyBones.LeftLowerArm,
            HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder,
            HumanBodyBones.RightUpperArm,
            HumanBodyBones.RightLowerArm,
            HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg,
            HumanBodyBones.LeftLowerLeg,
            HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg,
            HumanBodyBones.RightLowerLeg,
            HumanBodyBones.RightFoot,
        };

        public const int Count = 19;
    }

    public struct LocalTelemetryActor
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 hipsLocalPos;
        public byte role;       // 0=bowler, 1=keeper, 2=fielder
        public byte hasBones;   // 1 if boneLocalRots are populated
    }

    public struct LocalTelemetryStump
    {
        public Vector3 position;
        public Quaternion rotation;
    }

    /// <summary>
    /// Compact binary telemetry packet v2 streamed from Quest VR -> Laptop at 30–35 Hz during play.
    /// Includes full quantized humanoid bone poses (19 bones x 11 players = ~2.1 KB/frame, ~65 KB/s
    /// at 30 Hz) so all mocap bowling actions, dives, catches, and throws match ReplayActors exactly.
    /// </summary>
    public sealed class LocalTelemetryFrame
    {
        public const byte Magic = 0x4C;
        public const byte Version = 0x02;
        public const int MaxActors = 12;
        public const int MaxStumps = 10;

        public byte flags;          // bit0=released, bit1=hasContact, bit2=ballVisible, bit3=leftArm, bit4=stumpsDisturbed
        public byte gameState;      // (byte)eGameState
        public float time;
        public Vector3 ballPos;
        public Vector3 ballVel;
        public Vector3 batPos;
        public Quaternion batRot;
        public Vector3 headPos;
        public Quaternion headRot;
        public Vector3 contactPoint;
        public float contactTime;
        public int actorCount;
        public readonly LocalTelemetryActor[] actors = new LocalTelemetryActor[MaxActors];
        /// <summary>Flat array [actorIndex * LocalTelemetryBones.Count + boneIndex].</summary>
        public readonly Quaternion[] boneLocalRots = new Quaternion[MaxActors * LocalTelemetryBones.Count];
        public int stumpCount;
        public readonly LocalTelemetryStump[] stumps = new LocalTelemetryStump[MaxStumps];

        public LocalTelemetryFrame()
        {
            for (int i = 0; i < boneLocalRots.Length; i++)
                boneLocalRots[i] = Quaternion.identity;
        }

        public bool Released
        {
            get => (flags & 1) != 0;
            set => flags = value ? (byte)(flags | 1) : (byte)(flags & ~1);
        }

        public bool HasContact
        {
            get => (flags & 2) != 0;
            set => flags = value ? (byte)(flags | 2) : (byte)(flags & ~2);
        }

        public bool BallVisible
        {
            get => (flags & 4) != 0;
            set => flags = value ? (byte)(flags | 4) : (byte)(flags & ~4);
        }

        public bool LeftArm
        {
            get => (flags & 8) != 0;
            set => flags = value ? (byte)(flags | 8) : (byte)(flags & ~8);
        }

        public bool StumpsDisturbed
        {
            get => (flags & 16) != 0;
            set => flags = value ? (byte)(flags | 16) : (byte)(flags & ~16);
        }

        public byte[] Encode()
        {
            using var ms = new MemoryStream(2500);
            using var bw = new BinaryWriter(ms);
            bw.Write(Magic);
            bw.Write(Version);
            bw.Write(flags);
            bw.Write(gameState);
            bw.Write(time);
            WriteVec3(bw, ballPos);
            WriteVec3(bw, ballVel);
            WriteVec3(bw, batPos);
            WriteQuat16(bw, batRot);
            WriteVec3(bw, headPos);
            WriteQuat16(bw, headRot);
            WriteVec3(bw, contactPoint);
            bw.Write(contactTime);

            int ac = Mathf.Clamp(actorCount, 0, MaxActors);
            bw.Write((byte)ac);
            for (int i = 0; i < ac; i++)
            {
                LocalTelemetryActor a = actors[i];
                WriteVec3(bw, a.position);
                WriteQuat16(bw, a.rotation);
                bw.Write(a.role);
                bw.Write(a.hasBones);
                if (a.hasBones != 0)
                {
                    WriteVec3(bw, a.hipsLocalPos);
                    int baseIdx = i * LocalTelemetryBones.Count;
                    for (int b = 0; b < LocalTelemetryBones.Count; b++)
                        WriteQuat16(bw, boneLocalRots[baseIdx + b]);
                }
            }

            int sc = StumpsDisturbed ? Mathf.Clamp(stumpCount, 0, MaxStumps) : 0;
            bw.Write((byte)sc);
            for (int i = 0; i < sc; i++)
            {
                LocalTelemetryStump s = stumps[i];
                WriteVec3(bw, s.position);
                WriteQuat16(bw, s.rotation);
            }
            return ms.ToArray();
        }

        public static bool TryDecode(byte[] data, int length, LocalTelemetryFrame dst)
        {
            if (data == null || dst == null || length < 70)
                return false;
            try
            {
                using var ms = new MemoryStream(data, 0, length, false);
                using var br = new BinaryReader(ms);
                if (br.ReadByte() != Magic || br.ReadByte() != Version)
                    return false;
                dst.flags = br.ReadByte();
                dst.gameState = br.ReadByte();
                dst.time = br.ReadSingle();
                dst.ballPos = ReadVec3(br);
                dst.ballVel = ReadVec3(br);
                dst.batPos = ReadVec3(br);
                dst.batRot = ReadQuat16(br);
                dst.headPos = ReadVec3(br);
                dst.headRot = ReadQuat16(br);
                dst.contactPoint = ReadVec3(br);
                dst.contactTime = br.ReadSingle();

                int ac = br.ReadByte();
                if (ac > MaxActors) return false;
                dst.actorCount = ac;
                for (int i = 0; i < ac; i++)
                {
                    var a = new LocalTelemetryActor
                    {
                        position = ReadVec3(br),
                        rotation = ReadQuat16(br),
                        role = br.ReadByte(),
                        hasBones = br.ReadByte(),
                    };
                    if (a.hasBones != 0)
                    {
                        a.hipsLocalPos = ReadVec3(br);
                        int baseIdx = i * LocalTelemetryBones.Count;
                        for (int b = 0; b < LocalTelemetryBones.Count; b++)
                            dst.boneLocalRots[baseIdx + b] = ReadQuat16(br);
                    }
                    dst.actors[i] = a;
                }

                int sc = br.ReadByte();
                if (sc > MaxStumps) return false;
                dst.stumpCount = sc;
                for (int i = 0; i < sc; i++)
                {
                    dst.stumps[i] = new LocalTelemetryStump
                    {
                        position = ReadVec3(br),
                        rotation = ReadQuat16(br),
                    };
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void WriteVec3(BinaryWriter bw, Vector3 v)
        {
            bw.Write(v.x); bw.Write(v.y); bw.Write(v.z);
        }

        private static Vector3 ReadVec3(BinaryReader br) =>
            new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

        private static void WriteQuat16(BinaryWriter bw, Quaternion q)
        {
            float mag = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (mag < 1e-5f)
            {
                q = Quaternion.identity;
            }
            else
            {
                float inv = 1f / mag;
                q.x *= inv; q.y *= inv; q.z *= inv; q.w *= inv;
            }
            bw.Write((short)Mathf.RoundToInt(Mathf.Clamp(q.x, -1f, 1f) * 32767f));
            bw.Write((short)Mathf.RoundToInt(Mathf.Clamp(q.y, -1f, 1f) * 32767f));
            bw.Write((short)Mathf.RoundToInt(Mathf.Clamp(q.z, -1f, 1f) * 32767f));
            bw.Write((short)Mathf.RoundToInt(Mathf.Clamp(q.w, -1f, 1f) * 32767f));
        }

        private static Quaternion ReadQuat16(BinaryReader br)
        {
            const float inv = 1f / 32767f;
            var q = new Quaternion(br.ReadInt16() * inv, br.ReadInt16() * inv, br.ReadInt16() * inv, br.ReadInt16() * inv);
            float mag = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return mag > 1e-4f ? new Quaternion(q.x / mag, q.y / mag, q.z / mag, q.w / mag) : Quaternion.identity;
        }
    }
}
