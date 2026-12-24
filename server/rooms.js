'use strict';

const { randomUUID } = require('crypto');

const DEFAULT_GRACE_MS = 10 * 60 * 1000; // 10 minutes: survives Quest sleep during headset swap

const MAX_MESSAGE_BYTES = 64 * 1024;
const MAX_CACHED_BYTES = 8 * 1024; // real snapshots are about 1 KB
const STALE_PEER_MS = 35 * 1000; // clients ping every 15 s
const LIMITS = {
  create: { max: 20, windowMs: 10 * 60 * 1000 },
  badJoin: { max: 30, windowMs: 60 * 1000 },
};

// Somebody watching gets a copy of these and of the live pictures, and can send nothing. The rest stays
// between the players: swap_roles carries their claims on the room.
const MAX_WATCHERS = 8;
const WATCHED = new Set([
  'match_state', 'ball_started', 'ball_result', 'ball_report', 'batter_ready', 'bowler_selected', 'field_update',
  'update_config', 'appeal', 'review_show', 'review_end', 'hello', 'ai_bowling',
]);

// Counts per client address, so one client cannot fill the code space or walk through it.
function overLimit(counters, kind, ip) {
  const now = Date.now();
  const key = `${kind}:${ip}`;
  let entry = counters.get(key);
  if (!entry || entry.resetAt <= now) {
    if (counters.size > 10000) counters.clear();
    entry = { count: 0, resetAt: now + LIMITS[kind].windowMs };
    counters.set(key, entry);
  }
  entry.count += 1;
  return entry.count > LIMITS[kind].max;
}

function cacheable(value) {
  return JSON.stringify(value).length <= MAX_CACHED_BYTES;
}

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

// At home everyone's address is a private one: 192.168.x.x and the like.
function isHome(ip) {
  const a = String(ip || '').replace(/^::ffff:/, '');
  return /^(127\.|10\.|192\.168\.|169\.254\.|172\.(1[6-9]|2\d|3[01])\.)/.test(a) || a === '::1' || /^f[cde]/i.test(a);
}

class RoomManager {
  constructor(options = {}) {
    this.graceMs = options.graceMs ?? DEFAULT_GRACE_MS;
    this.staleMs = options.staleMs ?? STALE_PEER_MS;
    this.counters = new Map();
    this.addresses = new WeakMap();
    this.lastSeen = new WeakMap();
    this.rooms = new Map();
    this.socketMeta = new WeakMap();
  }

  get size() {
    return this.rooms.size;
  }

  register(ws, ip) {
    this.addresses.set(ws, ip);
  }

  // `host`: a headset playing on its own, to be watched. It holds the batter's place, and nobody bowls.
  createRoom(ws, config, host = false) {
    if (overLimit(this.counters, 'create', this.addresses.get(ws))) {
      safeSendJson(ws, { type: 'error', reason: 'Too many rooms. Try again in a few minutes.' });
      return null;
    }
    this.detachSocket(ws, true); // a socket holds one room: its old one is not left behind
    const code = randomCode(this.rooms);
    if (!code) {
      safeSendJson(ws, { type: 'error', reason: 'Server full: no room codes available.' });
      return null;
    }
    const room = {
      code,
      createdAt: Date.now(),
      config: config && cacheable(config) ? config : {},
      matchState: null,
      lastField: null,
      lastBowler: null,
      peers: { web: host ? null : ws, vr: host ? ws : null },
      tokens: { web: host ? null : randomUUID(), vr: host ? randomUUID() : null },
      host,
      home: isHome(this.addresses.get(ws)),
      watchers: new Set(),
      cleanupTimer: null,
    };
    this.rooms.set(code, room);
    this.lastSeen.set(ws, Date.now());
    this.socketMeta.set(ws, { code, role: host ? 'vr' : 'web' });
    safeSendJson(ws, {
      type: 'room_created',
      code,
      token: host ? room.tokens.vr : room.tokens.web,
      config: room.config,
      vrConnected: false,
    });
    return room;
  }

  joinRoom(ws, code, role, token) {
    const normalized = String(code || '').trim();
    const targetRole = role === 'web' ? 'web' : 'vr';
    const ip = this.addresses.get(ws);
    const room = this.rooms.get(normalized);
    const holder = room?.peers[targetRole];
    const owner = !!token && token === room?.tokens[targetRole];
    const held = (!!room?.host && !owner) || !!holder && holder !== ws && holder.readyState === 1 &&
      Date.now() - (this.lastSeen.get(holder) ?? 0) < this.staleMs;
    if (!room || (held && !owner)) {
      const reason = overLimit(this.counters, 'badJoin', ip)
        ? 'Too many attempts. Try again in a minute.'
        : room ? `Room ${normalized} already has a player there.` : `Room ${normalized} not found.`;
      safeSendJson(ws, { type: 'error', reason });
      return null;
    }
    // Guessing stops here too: an address over its limit cannot join even with a right code.
    if (!owner && (this.counters.get(`badJoin:${ip}`)?.count ?? 0) > LIMITS.badJoin.max &&
        this.counters.get(`badJoin:${ip}`).resetAt > Date.now()) {
      safeSendJson(ws, { type: 'error', reason: 'Too many attempts. Try again in a minute.' });
      return null;
    }

    this.detachSocket(ws, this.socketMeta.get(ws)?.code !== normalized);
    if (!owner) room.tokens[targetRole] = randomUUID();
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
    this.lastSeen.set(ws, Date.now());
    this.socketMeta.set(ws, { code: normalized, role: targetRole });

    const otherRole = targetRole === 'web' ? 'vr' : 'web';
    const otherPeer = room.peers[otherRole];
    const otherConnected = !!(otherPeer && otherPeer.readyState === 1);

    safeSendJson(ws, {
      type: 'room_joined',
      code: normalized,
      token: room.tokens[targetRole],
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
    this.tellWatchers(room, { type: 'peer_status', role: targetRole, connected: true });
    return room;
  }

  // Its own message, not a role in join_room: a relay from before this would take any role it does not
  // know for the batter, and put the watcher in his place.
  watchRoom(ws, code) {
    const normalized = String(code || '').trim();
    const ip = this.addresses.get(ws);
    const room = this.rooms.get(normalized);
    const blocked = this.counters.get(`badJoin:${ip}`);
    const locked = !!blocked && blocked.count > LIMITS.badJoin.max && blocked.resetAt > Date.now();
    if (!room || locked) {
      const reason = locked || overLimit(this.counters, 'badJoin', ip)
        ? 'Too many attempts. Try again in a minute.' : `Room ${normalized} not found.`;
      safeSendJson(ws, { type: 'error', reason });
      return null;
    }
    if (!room.watchers.has(ws) && room.watchers.size >= MAX_WATCHERS) {
      safeSendJson(ws, { type: 'error', reason: 'That match has as many watching as it can take.' });
      return null;
    }
    if (this.socketMeta.get(ws)?.code !== normalized || !room.watchers.has(ws)) this.detachSocket(ws, true);
    room.watchers.add(ws);
    this.socketMeta.set(ws, { code: normalized, role: 'watch' });
    safeSendJson(ws, {
      type: 'room_joined',
      code: normalized,
      role: 'watch',
      config: room.config,
      matchState: room.matchState,
      lastField: room.lastField,
      lastBowler: room.lastBowler,
      peerConnected: room.peers.vr?.readyState === 1,
    });
    return room;
  }

  // The matches on now, for somebody on the same home network as the players: no code to type.
  listMatches(ws) {
    const matches = [];
    if (isHome(this.addresses.get(ws)) && !process.env.RENDER) {
      for (const room of this.rooms.values()) {
        if (room.home && room.peers.vr) {
          matches.push({ code: room.code, label: `${room.config.player1 || 'Player 1'} v ${room.config.player2 || 'Player 2'}`.slice(0, 60) });
        }
      }
    }
    safeSendJson(ws, { type: 'matches', matches: matches.slice(0, 4) });
  }

  tellWatchers(room, payload) {
    for (const w of room.watchers) safeSendJson(w, payload);
  }

  closeRoom(room) {
    if (room.cleanupTimer) clearTimeout(room.cleanupTimer);
    this.tellWatchers(room, { type: 'room_closed' });
    for (const w of room.watchers) this.socketMeta.delete(w);
    room.watchers.clear();
    this.rooms.delete(room.code);
  }

  handleMessage(ws, rawData, isBinary) {
    const meta = this.socketMeta.get(ws);
    this.lastSeen.set(ws, Date.now());

    // Fast path: raw binary telemetry forwarded straight to the opposite peer without parsing.
    if (isBinary) {
      if (!meta) return;
      const room = this.rooms.get(meta.code);
      if (!room || meta.role === 'watch') return;
      const other = room.peers[meta.role === 'web' ? 'vr' : 'web'];
      safeSendBinary(other, rawData);
      if (meta.role === 'vr') for (const w of room.watchers) safeSendBinary(w, rawData);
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
      case 'host_room':
        this.createRoom(ws, msg.config, true);
        return;
      case 'watch_room':
        this.watchRoom(ws, msg.code);
        return;
      case 'list_matches':
        this.listMatches(ws);
        return;
      case 'join_room':
        this.joinRoom(ws, msg.code, msg.role || 'vr', msg.token);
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
    if (!room || meta.role === 'watch') return;

    // Cache key snapshots so a reconnecting headset or browser restores seamlessly.
    if (msg.type === 'update_config' && msg.config && cacheable(msg.config)) {
      room.config = msg.config;
    } else if (msg.type === 'match_state' && msg.state && cacheable(msg.state)) {
      room.matchState = msg.state;
    } else if (msg.type === 'field_update' && msg.field && cacheable(msg.field)) {
      room.lastField = msg.field; // the client reads lastField as the field itself, not the envelope
    } else if (msg.type === 'bowler_selected' && cacheable(msg)) {
      room.lastBowler = msg;
    }

    const other = room.peers[meta.role === 'web' ? 'vr' : 'web'];
    safeSendJson(other, msg);
    if (WATCHED.has(msg.type)) this.tellWatchers(room, msg);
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
    if (meta.role === 'watch') {
      room.watchers.delete(ws);
      return;
    }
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

    this.tellWatchers(room, { type: 'peer_status', role: meta.role, connected: false, left: explicitLeave });

    const bothGone = !room.peers.web && !room.peers.vr;
    if (bothGone) {
      if (room.cleanupTimer) clearTimeout(room.cleanupTimer);
      if (explicitLeave) {
        this.closeRoom(room);
      } else {
        room.cleanupTimer = setTimeout(() => {
          const current = this.rooms.get(room.code);
          if (current === room && !current.peers.web && !current.peers.vr) {
            this.closeRoom(room);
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
