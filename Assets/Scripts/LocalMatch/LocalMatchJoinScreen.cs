using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// VR MenuScreen ("local_match") for entering a 4-digit room code from the WebGL laptop
    /// bowler app, reviewing the match setup, picking batting hand, and entering the stadium.
    /// Built by Tools > CricketVR > Build Menu Prefabs (LocalMatchMenuBuilder).
    /// </summary>
    public sealed class LocalMatchJoinScreen : MenuScreen
    {
        [SerializeField] private TextMeshProUGUI codeDisplay;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI summaryText;
        [SerializeField] private SegmentedControl handControl;
        [Tooltip("Who is in the headset (FamilyProfiles), between two arrows.")]
        [SerializeField] private TextMeshProUGUI batterLabel;
        [SerializeField] private Button joinButton;
        [SerializeField] private TextMeshProUGUI joinButtonLabel;
        [SerializeField] private TextMeshProUGUI serverLabel;

        private string enteredCode = "";
        private bool connecting;
        private bool joined;
        private LocalMatchClient client;

        public override void OnShow()
        {
            enteredCode = "";
            connecting = false;
            joined = false;
            RefreshUI("Enter the 4-digit code the bowler sees.");
        }

        public override void OnHide()
        {
            DetachClient();
        }

        private void OnDestroy()
        {
            DetachClient();
        }

        // ---- Keypad & Actions (wired in MenuRoot.prefab) -------------------------------------------

        public void OnDigit(int digit)
        {
            if (joined || enteredCode.Length >= 4)
                return;
            enteredCode += Mathf.Clamp(digit, 0, 9).ToString();
            RefreshUI(enteredCode.Length == 4 ? "Press Join Room to connect." : "Enter 4-digit room code.");
        }

        public void OnBackspace()
        {
            if (joined || enteredCode.Length == 0)
                return;
            enteredCode = enteredCode.Substring(0, enteredCode.Length - 1);
            RefreshUI("Enter 4-digit room code.");
        }

        public void OnClear()
        {
            if (joined || LocalMatchSession.Active)
            {
                DetachClient();
                LocalMatchSession.LeaveAndClear();
                joined = false;
                connecting = false;
            }
            enteredCode = "";
            RefreshUI("Enter the 4-digit code the bowler sees.");
        }

        /// The next or previous person in the headset; his hand and handicap come with him.
        public void OnBatter(int step)
        {
            int n = FamilyProfiles.Count;
            FamilyProfiles.Select((FamilyProfiles.CurrentIndex + step + n) % n);
            if (joined && LocalMatchSession.Machine != null)
                LocalBatters.Confirm(LocalMatchSession.Machine.State.battingPlayer);
            RefreshBatter();
            SendHand();
        }

        private void RefreshBatter()
        {
            if (batterLabel != null)
                batterLabel.text = FamilyProfiles.Current.name;
            if (handControl != null)
                handControl.SetValueWithoutNotify(GameSettings.BattingStyle == eBattingStyle.LeftHanded ? 1 : 0);
        }

        public void OnHand(int i)
        {
            GameSettings.BattingStyle = i == 1 ? eBattingStyle.LeftHanded : eBattingStyle.RightHanded;
            SendHand();
        }

        private void SendHand()
        {
            if (joined && LocalMatchSession.Machine != null)
            {
                LocalMatchSession.Machine.State.battingHand = (int)GameSettings.BattingStyle;
                client?.Send(new LocalWireMessage
                {
                    type = "batter_ready",
                    ready = false,
                    battingHand = (int)GameSettings.BattingStyle,
                });
            }
        }

        public void OnJoinOrEnter()
        {
            if (joined)
            {
                LocalMatchSession.ApplyConfigToGame();
                client?.Send(new LocalWireMessage
                {
                    type = "innings_ready",
                    role = "vr",
                    ready = true,
                    battingHand = (int)GameSettings.BattingStyle,
                });
                SceneFader.Load(MainMenuScreen.CricketScene);
                return;
            }

            if (enteredCode.Length != 4)
            {
                RefreshUI("<color=#F59E0B>Enter all 4 digits first.</color>");
                return;
            }

            connecting = true;
            RefreshUI($"Connecting to {LocalMatchSession.RelayUrl}...");
            AttachClient();
            client.Connect(LocalMatchSession.RelayUrl);
        }

        /// This headset bowls (HeadsetBowler): it makes the room, and the batter's headset enters the code.
        public void OnBowlHere()
        {
            DetachClient();
            LocalMatchSession.LeaveAndClear();
            joined = false;
            connecting = false;
            SceneFader.Load(HeadsetBowler.SceneName);
        }

        public new void OnBack()
        {
            DetachClient();
            LocalMatchSession.LeaveAndClear();
            joined = false;
            connecting = false;
            base.OnBack();
        }

        // ---- Relay Client Callbacks ----------------------------------------------------------------

        private void AttachClient()
        {
            DetachClient();
            client = LocalMatchClient.Ensure();
            client.Connected += OnConnected;
            client.Disconnected += OnDisconnected;
            client.MessageReceived += OnMessage;
        }

        private void DetachClient()
        {
            if (client == null) return;
            client.Connected -= OnConnected;
            client.Disconnected -= OnDisconnected;
            client.MessageReceived -= OnMessage;
        }

        private void OnConnected()
        {
            if (!connecting || joined) return;
            RefreshUI($"Connected. Joining room {enteredCode}...");
            client.Send(new LocalWireMessage
            {
                type = "join_room",
                code = enteredCode,
                role = "vr",
            });
        }

        private void OnDisconnected()
        {
            if (connecting && !joined)
            {
                connecting = false;
                RefreshUI("<color=#FF6B4A>Could not reach relay server. Check Wi-Fi / server URL.</color>");
            }
        }

        private void OnMessage(LocalWireMessage msg)
        {
            if (msg.type == "error")
            {
                connecting = false;
                RefreshUI($"<color=#FF6B4A>{msg.reason}</color>");
                return;
            }

            if (msg.type == "room_joined")
            {
                connecting = false;
                joined = true;
                LocalMatchSession.StartVRSession(msg.code, msg.config, msg.matchState, msg.lastField);
                if (LocalMatchSession.Machine != null)
                    LocalBatters.Pick(LocalMatchSession.Machine.State.battingPlayer, swapped: false);
                if (LocalMatchSession.Machine != null)
                    LocalMatchSession.Machine.State.battingHand = (int)GameSettings.BattingStyle;
                client?.Send(new LocalWireMessage { type = "hello", build = LocalVersion.Current });
                string behind = LocalVersion.Message(msg.config != null ? msg.config.build : 0, onHeadset: true);
                RefreshUI(behind.Length > 0
                    ? $"<color=#F59E0B>Joined room {msg.code}. {behind}</color>"
                    : $"<color=#22C55E>Joined room {msg.code}!</color> Press Enter Stadium when ready.");
            }
            else if (msg.type == "update_config" && joined && msg.config != null)
            {
                LocalMatchSession.StartVRSession(LocalMatchSession.RoomCode, msg.config, null, LocalMatchSession.PendingField);
                LocalBatters.Clear();   // the names, or who bats first, may be others now
                LocalBatters.Pick(LocalMatchSession.Machine.State.battingPlayer, swapped: false);
                RefreshUI($"<color=#22C55E>Joined room {LocalMatchSession.RoomCode}</color> (settings updated).");
            }
        }

        private void RefreshUI(string status)
        {
            RefreshBatter();
            if (codeDisplay != null)
            {
                char[] slots = { '_', '_', '_', '_' };
                for (int i = 0; i < enteredCode.Length && i < 4; i++)
                    slots[i] = enteredCode[i];
                codeDisplay.text = $"{slots[0]}  {slots[1]}  {slots[2]}  {slots[3]}";
            }
            if (statusText != null)
                statusText.text = status;
            if (serverLabel != null)
                serverLabel.text = $"Server: {LocalMatchSession.RelayUrl}";
            if (summaryText != null)
            {
                if (joined && LocalMatchSession.Config != null)
                {
                    LocalMatchConfig c = LocalMatchSession.Config;
                    string venueName = (eVenue)c.venue == eVenue.ClubGround ? "Club Ground" : "Stadium";
                    summaryText.text =
                        $"<b>{c.FirstBatter}</b> bats first vs <b>{c.FirstBowler}</b>\n" +
                        $"{c.LengthText} · {c.wickets} wkts · {venueName} · {MatchSetup.Name((ePitch)c.pitch)} pitch";
                }
                else
                {
                    summaryText.text = "The bowler makes the room, on the laptop page or in a second headset, and gets the code.";
                }
            }
            if (joinButtonLabel != null)
                joinButtonLabel.text = joined ? "Enter Stadium" : (connecting ? "Connecting..." : "Join Room");
            if (joinButton != null)
                joinButton.interactable = !connecting && (joined || enteredCode.Length == 4);
        }
    }
}
