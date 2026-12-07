mergeInto(LibraryManager.library, {
  $LMWS: {
    socket: null,
    state: 0, // 0=closed, 1=connecting, 2=open
    textQueue: [],
    binQueue: [],
    binArrivedAt: [],   // performance.now() for each entry in binQueue
    lastBinAgeMs: 0,
    lastError: "",
    encoder: typeof TextEncoder !== "undefined" ? new TextEncoder() : null
  },

  LMWS_Connect__deps: ['$LMWS'],
  LMWS_Connect: function(urlPtr) {
    var url = UTF8ToString(urlPtr);
    if (LMWS.socket) {
      try { LMWS.socket.close(); } catch (e) {}
      LMWS.socket = null;
    }
    LMWS.textQueue = [];
    LMWS.binQueue = [];
    LMWS.binArrivedAt = [];
    LMWS.lastError = "";
    LMWS.state = 1;
    try {
      var ws = new WebSocket(url);
      ws.binaryType = "arraybuffer";
      ws.onopen = function() {
        if (LMWS.socket === ws) LMWS.state = 2;
      };
      ws.onmessage = function(ev) {
        if (LMWS.socket !== ws) return;
        if (typeof ev.data === "string") {
          LMWS.textQueue.push(ev.data);
        } else if (ev.data instanceof ArrayBuffer) {
          // Allow enough headroom for TCP bursts into WebLiveStage's jitter buffer without unbounded growth.
          if (LMWS.binQueue.length >= 24) { LMWS.binQueue.shift(); LMWS.binArrivedAt.shift(); }
          LMWS.binQueue.push(new Uint8Array(ev.data));
          LMWS.binArrivedAt.push(performance.now());
        }
      };
      ws.onerror = function() {
        if (LMWS.socket === ws) LMWS.lastError = "WebSocket error";
      };
      ws.onclose = function() {
        if (LMWS.socket === ws) {
          LMWS.state = 0;
          LMWS.socket = null;
        }
      };
      LMWS.socket = ws;
    } catch (e) {
      LMWS.state = 0;
      LMWS.lastError = String(e);
    }
  },

  LMWS_Close__deps: ['$LMWS'],
  LMWS_Close: function() {
    if (LMWS.socket) {
      try { LMWS.socket.close(); } catch (e) {}
      LMWS.socket = null;
    }
    LMWS.state = 0;
  },

  LMWS_GetState__deps: ['$LMWS'],
  LMWS_GetState: function() {
    return LMWS.state;
  },

  LMWS_SendText__deps: ['$LMWS'],
  LMWS_SendText: function(textPtr) {
    if (!LMWS.socket || LMWS.socket.readyState !== 1) return 0;
    try {
      LMWS.socket.send(UTF8ToString(textPtr));
      return 1;
    } catch (e) {
      return 0;
    }
  },

  LMWS_SendBinary__deps: ['$LMWS'],
  LMWS_SendBinary: function(dataPtr, length) {
    if (!LMWS.socket || LMWS.socket.readyState !== 1 || length <= 0) return 0;
    try {
      var view = new Uint8Array(HEAPU8.buffer, dataPtr, length);
      LMWS.socket.send(view.slice());
      return 1;
    } catch (e) {
      return 0;
    }
  },

  LMWS_PopText__deps: ['$LMWS'],
  LMWS_PopText: function(outPtr, maxLen) {
    if (LMWS.textQueue.length === 0) return 0;
    var str = LMWS.textQueue.shift();
    var written = stringToUTF8(str, outPtr, maxLen);
    return written;
  },

  LMWS_PopBinary__deps: ['$LMWS'],
  LMWS_PopBinary: function(outPtr, maxLen) {
    if (LMWS.binQueue.length === 0) return 0;
    var arr = LMWS.binQueue.shift();
    LMWS.lastBinAgeMs = performance.now() - LMWS.binArrivedAt.shift();
    var len = Math.min(arr.length, maxLen);
    HEAPU8.set(arr.subarray(0, len), outPtr);
    return len;
  },

  // How long the message last returned by LMWS_PopBinary waited in the queue, in whole
  // milliseconds. Lets the playback clock time packets by when they arrived, not when a frame
  // got round to reading them.
  LMWS_LastBinaryAgeMs__deps: ['$LMWS'],
  LMWS_LastBinaryAgeMs: function() {
    return Math.max(0, Math.round(LMWS.lastBinAgeMs)) | 0;
  }
});
