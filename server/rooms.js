'use strict';

const DEFAULT_GRACE_MS = 10 * 60 * 1000; // 10 minutes: survives Quest sleep during headset swap

function randomCode(existing) {
  for (let i = 0; i < 100; i++) {
    const code = String(Math.floor(1000 + Math.random() * 9000));
    if (!existing.has(code)) return code;
  }
  for (let n = 1000; n <= 9999; n++) {
    const code = String(n);
    if (!existing.has(code)) return code;
  }
  return null;
}

function safeSendJson(ws, payload) {
  if (!ws || ws.readyState !== 1) return false;
  try {
    ws.send(JSON.stringify(payload));
    return true;
  } catch (_) {
    return false;
  }
}

function safeSendBinary(ws, data) {
  if (!ws || ws.readyState !== 1) return false;
  // Drop telemetry frames if socket is backed up rather than building latency.
  if (ws.bufferedAmount > 65536) return false;
  try {
    ws.send(data, { binary: true });
    return true;
  } catch (_) {
    return false;
  }
}

class RoomManager {
  constructor(options = {}) {
    this.graceMs = options.graceMs ?? DEFAULT_GRACE_MS;
    this.rooms = new Map();
    this.socketMeta = new WeakMap();
  }

  get size() {
    return this.rooms.size;
  }

  createRoom(ws, config) {
    this.detachSocket(ws);
    const code = randomCode(this.rooms);
    if (!code) {
      safeSendJson(ws, { type: 'error', reason: 'Server full: no room codes available.' });
      return null;
    }
    const room = {
      code,
      createdAt: Date.now(),
      config: config || {},
      matchState: null,
      lastField: null,
      lastBowler: null,
      peers: { web: ws, vr: null },
      cleanupTimer: null,
    };
    this.rooms.set(code, room);
    this.socketMeta.set(ws, { code, role: 'web' });
    safeSendJson(ws, {
      type: 'room_created',
      code,
      config: room.config,
      vrConnected: false,
    });
    return room;
  }

  joinRoom(ws, code, role) {
    const normalized = String(code || '').trim();
    const targetRole = role === 'web' ? 'web' : 'vr';
    const room = this.rooms.get(normalized);
    if (!room) {
      safeSendJson(ws, { type: 'error', reason: `Room ${normalized} not found.` });
      return null;
    }

    this.detachSocket(ws);
    if (room.cleanupTimer) {
      clearTimeout(room.cleanupTimer);
      room.cleanupTimer = null;
    }

    const previous = room.peers[targetRole];
    if (previous && previous !== ws && previous.readyState === 1) {
      safeSendJson(previous, { type: 'replaced', reason: 'Another client reconnected to this slot.' });
      try { previous.close(4001, 'Replaced by reconnect'); } catch (_) {}
    }

    room.peers[targetRole] = ws;
    this.socketMeta.set(ws, { code: normalized, role: targetRole });

    const otherRole = targetRole === 'web' ? 'vr' : 'web';
    const otherPeer = room.peers[otherRole];
    const otherConnected = !!(otherPeer && otherPeer.readyState === 1);

    safeSendJson(ws, {
      type: 'room_joined',
      code: normalized,
      role: targetRole,
      config: room.config,
      matchState: room.matchState,
      lastField: room.lastField,
      lastBowler: room.lastBowler,
      peerConnected: otherConnected,
    });

    if (otherConnected) {
      safeSendJson(otherPeer, {
        type: 'peer_status',
        role: targetRole,
        connected: true,
      });
    }
    return room;
  }

  handleMessage(ws, rawData, isBinary) {
    const meta = this.socketMeta.get(ws);

    // Fast path: raw binary telemetry forwarded straight to the opposite peer without parsing.
    if (isBinary) {
      if (!meta) return;
      const room = this.rooms.get(meta.code);
      if (!room) return;
      const other = room.peers[meta.role === 'web' ? 'vr' : 'web'];
      safeSendBinary(other, rawData);
      return;
    }

    let msg;
    try {
      msg = JSON.parse(rawData.toString('utf8'));
    } catch (_) {
      safeSendJson(ws, { type: 'error', reason: 'Invalid JSON payload.' });
      return;
    }
    if (!msg || typeof msg.type !== 'string') return;

    switch (msg.type) {
      case 'ping':
        safeSendJson(ws, { type: 'pong', t: msg.t ?? Date.now() });
        return;
      case 'create_room':
        this.createRoom(ws, msg.config);
        return;
      case 'join_room':
        this.joinRoom(ws, msg.code, msg.role || 'vr');
        return;
      case 'leave_room':
        this.detachSocket(ws, true);
        return;
      default:
        break;
    }

    if (!meta) {
      safeSendJson(ws, { type: 'error', reason: 'Not in a room.' });
      return;
    }
    const room = this.rooms.get(meta.code);
    if (!room) return;

    // Cache key snapshots so a reconnecting headset or browser restores seamlessly.
    if (msg.type === 'update_config' && msg.config) {
      room.config = msg.config;
    } else if (msg.type === 'match_state' && msg.state) {
      room.matchState = msg.state;
    } else if (msg.type === 'field_update') {
      room.lastField = msg;
    } else if (msg.type === 'bowler_selected') {
      room.lastBowler = msg;
    }

    const other = room.peers[meta.role === 'web' ? 'vr' : 'web'];
    safeSendJson(other, msg);
  }

  handleClose(ws) {
    this.detachSocket(ws, false);
  }

  detachSocket(ws, explicitLeave = false) {
    const meta = this.socketMeta.get(ws);
    if (!meta) return;
    this.socketMeta.delete(ws);

    const room = this.rooms.get(meta.code);
    if (!room) return;
    if (room.peers[meta.role] === ws) {
      room.peers[meta.role] = null;
    }

    const otherRole = meta.role === 'web' ? 'vr' : 'web';
    const otherPeer = room.peers[otherRole];
    if (otherPeer && otherPeer.readyState === 1) {
      safeSendJson(otherPeer, {
        type: 'peer_status',
        role: meta.role,
        connected: false,
        left: explicitLeave,
      });
    }

    const bothGone = !room.peers.web && !room.peers.vr;
    if (bothGone) {
      if (room.cleanupTimer) clearTimeout(room.cleanupTimer);
      if (explicitLeave) {
        this.rooms.delete(room.code);
      } else {
        room.cleanupTimer = setTimeout(() => {
          const current = this.rooms.get(room.code);
          if (current && !current.peers.web && !current.peers.vr) {
            this.rooms.delete(room.code);
          }
        }, this.graceMs);
        if (room.cleanupTimer.unref) room.cleanupTimer.unref();
      }
    }
  }

  dispose() {
    for (const room of this.rooms.values()) {
      if (room.cleanupTimer) clearTimeout(room.cleanupTimer);
    }
    this.rooms.clear();
  }
}

module.exports = { RoomManager };
