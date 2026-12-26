// The match highlights as a video file (MatchReel, WebMatchHighlights): records the game's canvas while
// the reel plays, then hands the file to the browser to download or share. Nothing is uploaded.
mergeInto(LibraryManager.library, {
  $LMREEL: { recorder: null, chunks: [], blob: null, type: "", take: 0 },

  LMREEL_Supported: function() {
    return typeof MediaRecorder !== "undefined" && Module.canvas && Module.canvas.captureStream ? 1 : 0;
  },

  LMREEL_Start__deps: ['$LMREEL'],
  LMREEL_Start: function(fps) {
    try {
      LMREEL.blob = null;
      LMREEL.chunks = [];
      var take = ++LMREEL.take;
      var types = ["video/mp4;codecs=avc1.42E01E", "video/mp4", "video/webm;codecs=vp9", "video/webm;codecs=vp8", "video/webm"];
      var type = "";
      for (var i = 0; i < types.length && !type; i++)
        if (MediaRecorder.isTypeSupported(types[i])) type = types[i];
      var stream = Module.canvas.captureStream(fps);
      var options = { videoBitsPerSecond: 8000000 };
      if (type) options.mimeType = type;
      var rec = new MediaRecorder(stream, options);
      rec.ondataavailable = function(e) {
        if (take === LMREEL.take && e.data && e.data.size) LMREEL.chunks.push(e.data);
      };
      rec.onstop = function() {
        stream.getTracks().forEach(function(t) { t.stop(); });
        if (take !== LMREEL.take || !LMREEL.chunks.length) return;   // given up on, or another begun
        LMREEL.type = (rec.mimeType || type || "video/webm").split(";")[0];
        LMREEL.blob = new Blob(LMREEL.chunks, { type: LMREEL.type });
        LMREEL.chunks = [];
      };
      rec.start(1000);
      LMREEL.recorder = rec;
      return 1;
    } catch (e) {
      console.warn("[LocalMatchReel] cannot record: " + e);
      LMREEL.recorder = null;
      return 0;
    }
  },

  // keep 0: thrown away (the reel was stopped part way).
  LMREEL_Stop__deps: ['$LMREEL'],
  LMREEL_Stop: function(keep) {
    if (!keep) LMREEL.take++;
    var rec = LMREEL.recorder;
    LMREEL.recorder = null;
    if (rec && rec.state !== "inactive") rec.stop();
  },

  LMREEL_Ready__deps: ['$LMREEL'],
  LMREEL_Ready: function() { return LMREEL.blob ? 1 : 0; },

  $LMREEL_Save: function(name) {
    var a = document.createElement("a");
    var url = URL.createObjectURL(LMREEL.blob);
    a.href = url;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(function() { URL.revokeObjectURL(url); }, 60000);
  },

  // Whether this browser can hand a video to other apps (only on https or localhost).
  LMREEL_CanShare__deps: ['$LMREEL'],
  LMREEL_CanShare: function() {
    try {
      return LMREEL.blob && navigator.canShare &&
        navigator.canShare({ files: [new File([LMREEL.blob], "highlights", { type: LMREEL.type })] }) ? 1 : 0;
    } catch (e) { return 0; }
  },

  LMREEL_Give__deps: ['$LMREEL', '$LMREEL_Save'],
  LMREEL_Give: function(namePtr, titlePtr, share) {
    if (!LMREEL.blob) return;
    var name = UTF8ToString(namePtr) + (LMREEL.type.indexOf("mp4") >= 0 ? ".mp4" : ".webm");
    var title = UTF8ToString(titlePtr);
    if (!share) { LMREEL_Save(name); return; }
    navigator.share({ files: [new File([LMREEL.blob], name, { type: LMREEL.type })], title: title })
      .catch(function(e) {
        // Closed by the user: nothing. Refused by the browser: the file, instead.
        if (!e || e.name !== "AbortError") LMREEL_Save(name);
      });
  }
});
