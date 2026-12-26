using UnityEngine;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Session-wide state for a Local Pass-and-Play match (VR Batter vs WebGL Laptop Bowler),
    /// surviving scene transitions between Splash and CricketVR just like CareerMatchSession.
    /// </summary>
    public static class LocalMatchSession
    {
        public const string RelayUrlPref = "CricketVR_LocalRelayUrl";
        public const string DefaultRelayUrl = "wss://cricketvr-local-match.cricketvr-cloudflare.workers.dev";

        public static bool Active { get; private set; }
        public static bool IsWebClient { get; private set; }
        public static string RoomCode { get; private set; }
        public static LocalMatchConfig Config { get; private set; }
        public static LocalMatchStateMachine Machine { get; private set; }
        public static LocalFieldUpdate PendingField { get; set; }
        public static LocalDeliveryCommand PendingDelivery { get; set; }
        public static bool BatterReadyForBall { get; set; }
        public static bool BowlerLockedBall { get; set; }
        public static bool RoundTheWicketNext { get; set; }
        public static bool AiBowling { get; set; }
        public static bool InningsSwapPending => Active && Machine != null &&
            ((eLocalPhase)Machine.State.phase == eLocalPhase.InningsBreak ||
             (eLocalPhase)Machine.State.phase == eLocalPhase.SuperOverBreak ||
             (eLocalPhase)Machine.State.phase == eLocalPhase.MatchOver);

        /// <summary>A person on the laptop has the field, and a page that can ask for reviews and call throws.</summary>
        public static bool BowlerCanCall => Active && !AiBowling && Config != null && Config.build >= LocalVersion.Reviews;

        /// <summary>...and one that can appeal, and knows about tiredness.</summary>
        public static bool BowlerCanAppeal => BowlerCanCall && Config.build >= LocalVersion.Spells;

        /// Which of the two players is in this headset; with two headsets it tells when they must change jobs.
        public static string PlayerHere { get; private set; } = "";
        /// Set while this headset goes from batting to bowling: its claim on the bowler's place.
        public static string BowlerToken { get; set; }

        /// <summary>True when Main.StartNextBall should not fire directly on A press (handled by LocalMatchVRBridge).</summary>
        public static bool InterceptStartBall => Active && !IsWebClient;

        public static string RelayUrl
        {
            get
            {
                try
                {
                    string overridePath = System.IO.Path.Combine(Application.persistentDataPath, "relay_url.txt");
                    if (System.IO.File.Exists(overridePath))
                    {
                        string fileUrl = System.IO.File.ReadAllText(overridePath).Trim();
                        if (!string.IsNullOrWhiteSpace(fileUrl))
                            return fileUrl;
                    }
                }
                catch { }

                string saved = PlayerPrefs.GetString(RelayUrlPref, DefaultRelayUrl);
                if (string.IsNullOrWhiteSpace(saved) || saved == "ws://localhost:8080" || saved == "ws://10.6.50.68:9090" || saved.Contains(".trycloudflare.com"))
                    return DefaultRelayUrl;
                return saved;
            }
            set
            {
                string trimmed = string.IsNullOrWhiteSpace(value) ? DefaultRelayUrl : value.Trim();
                PlayerPrefs.SetString(RelayUrlPref, trimmed);
                PlayerPrefs.Save();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clear();

        public static void StartVRSession(string roomCode, LocalMatchConfig config, LocalMatchState restoredState = null, LocalFieldUpdate lastField = null)
        {
            Active = true;
            IsWebClient = false;
            RoomCode = roomCode;
            Config = config ?? new LocalMatchConfig();
            Machine = new LocalMatchStateMachine(Config);
            // JsonUtility turns a null or missing object into one full of defaults, so "nothing cached"
            // arrives as a lobby state and a field with every position at zero.
            if (restoredState != null && restoredState.phase != (int)eLocalPhase.Lobby)
            {
                CopyState(restoredState, Machine.State);
            }
            PendingField = HasPositions(lastField) ? lastField : null;
            PendingDelivery = null;
            BatterReadyForBall = false;
            BowlerLockedBall = false;
            RoundTheWicketNext = false;
            AiBowling = restoredState != null && restoredState.aiBowling;
            PlayerHere = Machine.State.battingPlayer;
            ApplyConfigToGame();
        }

        private static bool HasPositions(LocalFieldUpdate field) =>
            field != null && field.xs != null && field.zs != null &&
            (System.Array.Exists(field.xs, v => v != 0f) || System.Array.Exists(field.zs, v => v != 0f));

        public static void StartWebSession(string roomCode, LocalMatchConfig config)
        {
            Active = true;
            IsWebClient = true;
            RoomCode = roomCode;
            Config = config ?? new LocalMatchConfig();
            Machine = new LocalMatchStateMachine(Config);
            PendingField = null;
            PendingDelivery = null;
            BatterReadyForBall = false;
            BowlerLockedBall = false;
            RoundTheWicketNext = false;
            AiBowling = false;
            PlayerHere = Machine.State.bowlingPlayer;
        }

        /// The batter's headset goes over to bowling in the same room, the match as it stands (two headsets).
        public static void BecomeBowler(string token)
        {
            LocalMatchState now = Machine.State;
            StartWebSession(RoomCode, Config);
            CopyState(now, Machine.State);
            PlayerHere = Machine.State.bowlingPlayer;
            AiBowling = Machine.State.aiBowling;
            BowlerToken = token;
            BowlingAttack.LocalDeliveryOverride = null;
            NoBalls.ForceNext = false;
            FieldCaptain.Suspended = false;
            MatchFlow.ClearOverrides();
        }

        /// <summary>Applies match config into CricketVR's global settings before loading CricketVR.unity.</summary>
        public static void ApplyConfigToGame()
        {
            if (Config == null)
                return;
            int overs = Machine != null && Machine.State != null && Machine.State.totalOvers > 0
                ? Machine.State.totalOvers
                : Mathf.Max(1, Config.overs);

            GameSettings.Overs = overs;
            // Not the bat: that is the batter's own (LocalBatters, FamilyProfiles).
            MatchSetup.Type = eMatchType.SetTotal;
            MatchSetup.Venue = (eVenue)Config.venue;
            MatchSetup.Pitch = (ePitch)Config.pitch;
            MatchSetup.Crowd = (eCrowd)Config.crowd;
            MatchSetup.TimeOfDay = (eTimeOfDay)Config.timeOfDay;
            MatchSetup.Weather = (eWeather)Config.weather;
            MatchFormat.Current = eMatchFormat.Five; // Never Test in local pass-and-play
            MatchFlow.KeepHistory = false;
            MatchFlow.YourName = Machine != null ? Machine.State.battingPlayer : Config.FirstBatter;
            MatchFlow.OpponentName = Machine != null ? Machine.State.bowlingPlayer : Config.FirstBowler;
        }

        /// <summary>Notifies the relay room that we left, disconnects the client, and clears all Local Match state.</summary>
        public static void LeaveAndClear()
        {
            LocalMatchClient client = LocalMatchClient.Instance;
            if (client != null)
            {
                if (client.IsConnected && Active)
                    client.Send(new LocalWireMessage { type = "leave_room" });
                client.Disconnect();
            }
            Clear();
        }

        public static void Clear()
        {
            Active = false;
            IsWebClient = false;
            RoomCode = null;
            PlayerHere = "";
            BowlerToken = null;
            Config = null;
            Machine = null;
            PendingField = null;
            PendingDelivery = null;
            BatterReadyForBall = false;
            BowlerLockedBall = false;
            RoundTheWicketNext = false;
            AiBowling = false;
            LocalBatters.Clear();
            BowlingAttack.LocalDeliveryOverride = null;
            NoBalls.ForceNext = false;
            FieldCaptain.Suspended = false;
            MatchFlow.ClearOverrides();
        }

        public static void CopyState(LocalMatchState src, LocalMatchState dst)
        {
            if (src == null || dst == null) return;
            string json = JsonUtility.ToJson(src);
            JsonUtility.FromJsonOverwrite(json, dst);
        }
    }
}
