using System;
using System.Collections.Concurrent;
using System.Text;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.IO;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
#endif

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Cross-platform WebSocket transport for Local Match:
    /// - Meta Quest (Android IL2CPP) & Unity Editor: System.Net.WebSockets.ClientWebSocket
    /// - Unity WebGL: browser WebSocket via Assets/Plugins/WebGL/LocalMatchWebSocket.jslib
    /// Dispatches all callbacks on the Unity main thread and handles automatic reconnection.
    /// </summary>
    public sealed class LocalMatchClient : MonoBehaviour
    {
        public static LocalMatchClient Instance { get; private set; }

        public event Action Connected;
        public event Action Disconnected;
        public event Action<LocalWireMessage> MessageReceived;
        public event Action<byte[], int> BinaryReceived;

        public bool IsConnected { get; private set; }
        /// <summary>
        /// While <see cref="BinaryReceived"/> is being raised: how long that message waited between
        /// arriving and being read this frame. Always 0 outside the browser build.
        /// </summary>
        public float LastBinaryAgeSeconds { get; private set; }
        public string ConnectedUrl { get; private set; }
        /// This device's claim on its place in the room. The two headsets swap them to change jobs.
        public string RoomToken => roomToken;

        private bool wantConnected;
        private float reconnectAt;
        private float nextPingAt;
        private int reconnectAttempt;
        private string roomCode;
        private string roomToken;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void LMWS_Connect(string url);
        [DllImport("__Internal")] private static extern void LMWS_Close();
        [DllImport("__Internal")] private static extern int LMWS_GetState();
        [DllImport("__Internal")] private static extern int LMWS_SendText(string text);
        [DllImport("__Internal")] private static extern int LMWS_SendBinary(byte[] data, int length);
        [DllImport("__Internal")] private static extern int LMWS_PopText(byte[] outBuf, int maxLen);
        [DllImport("__Internal")] private static extern int LMWS_PopBinary(byte[] outBuf, int maxLen);
        [DllImport("__Internal")] private static extern int LMWS_LastBinaryAgeMs();

        private readonly byte[] textBuf = new byte[65536];
        private readonly byte[] binBuf = new byte[16384];
        private int lastWebState;
#else
        private ClientWebSocket socket;
        private CancellationTokenSource cts;
        private readonly ConcurrentQueue<string> incomingText = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<byte[]> incomingBinary = new ConcurrentQueue<byte[]>();
        private readonly ConcurrentQueue<bool> connectionEvents = new ConcurrentQueue<bool>();
        private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);

        /// Live pictures waiting to go. Past this many a new one is skipped: queued without end behind a slow
        /// link they put the laptop further and further behind, and the ball results with them.
        private const int MaxQueuedFrames = 3;
        private int queuedFrames;
#endif

        public static LocalMatchClient Ensure()
        {
            if (Instance != null)
                return Instance;
            var go = new GameObject("LocalMatchClient");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<LocalMatchClient>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            Disconnect();
            if (Instance == this)
                Instance = null;
        }

        public void Connect(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                url = LocalMatchSession.DefaultRelayUrl;
            ConnectedUrl = url.Trim();
            wantConnected = true;
            reconnectAttempt = 0;
            OpenSocket();
        }

        public void Disconnect()
        {
            wantConnected = false;
            CloseSocket();
            if (IsConnected)
            {
                IsConnected = false;
                Disconnected?.Invoke();
            }
        }

        /// Take this place in the room, with the claim of whoever has it now.
        public void Take(string code, string role, string token)
        {
            roomCode = code;
            roomToken = token;
            Send(new LocalWireMessage { type = "join_room", code = code, role = role });
        }

        public void Send(LocalWireMessage message)
        {
            if (message == null || !IsConnected)
                return;
            if (message.type == "join_room" && message.code == roomCode)
                message.token = roomToken;
            string json = JsonUtility.ToJson(message);
            SendText(json);
        }

        public void SendText(string json)
        {
            if (!IsConnected || string.IsNullOrEmpty(json))
                return;
#if UNITY_WEBGL && !UNITY_EDITOR
            LMWS_SendText(json);
#else
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            _ = SendNativeAsync(bytes, WebSocketMessageType.Text);
#endif
        }

        public void SendBinary(byte[] data)
        {
            if (!IsConnected || data == null || data.Length == 0)
                return;
#if UNITY_WEBGL && !UNITY_EDITOR
            LMWS_SendBinary(data, data.Length);
#else
            _ = SendNativeAsync(data, WebSocketMessageType.Binary);
#endif
        }

        private void Update()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            int state = LMWS_GetState();
            if (state != lastWebState)
            {
                lastWebState = state;
                if (state == 2)
                {
                    IsConnected = true;
                    reconnectAttempt = 0;
                    nextPingAt = Time.unscaledTime + 15f;
                    Connected?.Invoke();
                }
                else if (state == 0 && IsConnected)
                {
                    IsConnected = false;
                    ScheduleReconnect();
                    Disconnected?.Invoke();
                }
                else if (state == 0 && wantConnected)
                {
                    ScheduleReconnect();
                }
            }

            if (IsConnected)
            {
                int guard = 0;
                while (guard++ < 32)
                {
                    int n = LMWS_PopText(textBuf, textBuf.Length);
                    if (n <= 0) break;
                    int len = Array.IndexOf(textBuf, (byte)0, 0, Math.Min(n, textBuf.Length));
                    if (len < 0) len = n;
                    DispatchText(Encoding.UTF8.GetString(textBuf, 0, len));
                }
                guard = 0;
                while (guard++ < 24)
                {
                    int n = LMWS_PopBinary(binBuf, binBuf.Length);
                    if (n <= 0) break;
                    LastBinaryAgeSeconds = LMWS_LastBinaryAgeMs() * 0.001f;
                    BinaryReceived?.Invoke(binBuf, n);
                }
            }
#else
            while (connectionEvents.TryDequeue(out bool opened))
            {
                if (opened)
                {
                    IsConnected = true;
                    reconnectAttempt = 0;
                    nextPingAt = Time.unscaledTime + 15f;
                    Connected?.Invoke();
                }
                else
                {
                    bool was = IsConnected;
                    IsConnected = false;
                    if (wantConnected) ScheduleReconnect();
                    if (was) Disconnected?.Invoke();
                }
            }

            int count = 0;
            while (count++ < 32 && incomingText.TryDequeue(out string txt))
                DispatchText(txt);

            count = 0;
            while (count++ < 24 && incomingBinary.TryDequeue(out byte[] bin))
                BinaryReceived?.Invoke(bin, bin.Length);
#endif

            if (IsConnected && Time.unscaledTime >= nextPingAt)
            {
                nextPingAt = Time.unscaledTime + 15f;
                Send(new LocalWireMessage { type = "ping", t = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
            }

            if (!IsConnected && wantConnected && reconnectAt > 0f && Time.unscaledTime >= reconnectAt)
            {
                reconnectAt = 0f;
                OpenSocket();
            }
        }

        private void DispatchText(string json)
        {
            if (string.IsNullOrEmpty(json))
                return;
            try
            {
                LocalWireMessage msg = JsonUtility.FromJson<LocalWireMessage>(json);
                if (msg == null || string.IsNullOrEmpty(msg.type))
                    return;
                if (!string.IsNullOrEmpty(msg.token))
                {
                    roomCode = msg.code;
                    roomToken = msg.token;
                }
                if (msg.type == "replaced")
                    wantConnected = false; // or two clients take the slot from each other forever
                MessageReceived?.Invoke(msg);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalMatchClient] Failed to parse message: {ex.Message}");
            }
        }

        private void ScheduleReconnect()
        {
            reconnectAttempt = Mathf.Min(reconnectAttempt + 1, 6);
            float delay = Mathf.Min(10f, 1.0f * Mathf.Pow(1.6f, reconnectAttempt - 1));
            reconnectAt = Time.unscaledTime + delay;
        }

        private void OpenSocket()
        {
            CloseSocket();
#if UNITY_WEBGL && !UNITY_EDITOR
            lastWebState = 1;
            LMWS_Connect(ConnectedUrl);
#else
            cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;
            string url = ConnectedUrl;
            _ = Task.Run(() => RunNativeLoopAsync(url, token), token);
#endif
        }

        private void CloseSocket()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            LMWS_Close();
            lastWebState = 0;
#else
            if (cts != null)
            {
                try { cts.Cancel(); } catch { }
                cts.Dispose();
                cts = null;
            }
            if (socket != null)
            {
                try { socket.Abort(); socket.Dispose(); } catch { }
                socket = null;
            }
#endif
        }

#if !(UNITY_WEBGL && !UNITY_EDITOR)
        private async Task RunNativeLoopAsync(string url, CancellationToken token)
        {
            var ws = new ClientWebSocket();
            ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
            socket = ws;
            try
            {
                using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    connectCts.CancelAfter(TimeSpan.FromSeconds(6));
                    await ws.ConnectAsync(new Uri(url), connectCts.Token);
                }
                connectionEvents.Enqueue(true);

                var buffer = new byte[16384];
                using var ms = new MemoryStream();
                while (!token.IsCancellationRequested && ws.State == WebSocketState.Open)
                {
                    ms.SetLength(0);
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                        if (result.MessageType == WebSocketMessageType.Close)
                            break;
                        ms.Write(buffer, 0, result.Count);
                    } while (!result.EndOfMessage);

                    if (result.MessageType == WebSocketMessageType.Close)
                        break;

                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        incomingText.Enqueue(Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length));
                    }
                    else if (result.MessageType == WebSocketMessageType.Binary)
                    {
                        // Keep recent telemetry frames with burst headroom without unbounded latency.
                        while (incomingBinary.Count >= 24 && incomingBinary.TryDequeue(out _)) { }
                        incomingBinary.Enqueue(ms.ToArray());
                    }
                }
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    Debug.LogWarning($"[LocalMatchClient] Socket closed: {ex.Message}");
            }
            finally
            {
                if (socket == ws)
                    socket = null;
                try { ws.Dispose(); } catch { }
                // Closed on purpose (a new room, a reconnect) is not a lost connection: reported late, it
                // scheduled a reconnect that killed the next socket while it was still opening.
                if (!token.IsCancellationRequested)
                    connectionEvents.Enqueue(false);
            }
        }

        private async Task SendNativeAsync(byte[] payload, WebSocketMessageType kind)
        {
            ClientWebSocket ws = socket;
            CancellationTokenSource localCts = cts;
            if (ws == null || localCts == null || ws.State != WebSocketState.Open)
                return;
            bool picture = kind == WebSocketMessageType.Binary;
            if (picture && Volatile.Read(ref queuedFrames) >= MaxQueuedFrames)
                return;
            if (picture)
                Interlocked.Increment(ref queuedFrames);
            // ConfigureAwait(false) throughout: resumed on Unity's main thread, each send held the lock for
            // a frame or two of the game, and at a low frame rate they were queued faster than they went.
            await sendLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (ws.State == WebSocketState.Open && !localCts.IsCancellationRequested)
                    await ws.SendAsync(new ArraySegment<byte>(payload), kind, true, localCts.Token).ConfigureAwait(false);
            }
            catch
            {
                // Receive loop handles disconnect & reconnect.
            }
            finally
            {
                if (picture)
                    Interlocked.Decrement(ref queuedFrames);
                sendLock.Release();
            }
        }
#endif
    }
}
