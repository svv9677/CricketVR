import { DurableObject } from 'cloudflare:workers';
import { ASSET_MANIFEST } from './asset-manifest.js';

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
  } catch {
    return false;
  }
}

function safeSendBinary(ws, data) {
  if (!ws || ws.readyState !== 1) return false;
  try {
    ws.send(data);
    return true;
  } catch {
    return false;
  }
}

function parseJsonOrNull(str) {
  if (!str) return null;
  try {
    return JSON.parse(str);
  } catch {
    return null;
  }
}

export class RelayHub extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    this.rooms = new Map();
    this.counters = new Map();

    this.ctx.blockConcurrencyWhile(async () => {
      this.ctx.storage.sql.exec(`
        CREATE TABLE IF NOT EXISTS rooms (
          code TEXT PRIMARY KEY,
          created_at INTEGER NOT NULL,
          config TEXT NOT NULL,
          match_state TEXT,
          last_field TEXT,
          last_bowler TEXT,
          expires_at INTEGER
        );
      `);

      try {
        this.ctx.storage.sql.exec('ALTER TABLE rooms ADD COLUMN tokens TEXT');
      } catch {
        // Already there.
      }
      try {
        this.ctx.storage.sql.exec('ALTER TABLE rooms ADD COLUMN host INTEGER');
      } catch {
        // Already there.
      }

      const now = Date.now();
      const rows = this.ctx.storage.sql.exec('SELECT * FROM rooms').toArray();
      for (const row of rows) {
        if (row.expires_at !== null && row.expires_at <= now) {
          this.ctx.storage.sql.exec('DELETE FROM rooms WHERE code = ?', row.code);
          continue;
        }
        this.rooms.set(row.code, {
          code: row.code,
          createdAt: row.created_at,
          config: parseJsonOrNull(row.config) || {},
          matchState: parseJsonOrNull(row.match_state),
          lastField: parseJsonOrNull(row.last_field),
          lastBowler: parseJsonOrNull(row.last_bowler),
          expiresAt: row.expires_at,
          peers: { web: null, vr: null },
          tokens: parseJsonOrNull(row.tokens) || { web: null, vr: null },
          host: !!row.host,
          watchers: new Set(),
        });
      }

      // Re-link any surviving hibernated WebSockets to their rooms.
      for (const ws of this.ctx.getWebSockets()) {
        const meta = this.getMeta(ws);
        if (!meta || !meta.code || !meta.role) continue;
        const room = this.rooms.get(meta.code);
        if (room && (meta.role === 'web' || meta.role === 'vr')) {
          room.peers[meta.role] = ws;
        } else if (room && meta.role === 'watch') {
          room.watchers.add(ws);
        }
      }
    });
  }

  getMeta(ws) {
    try {
      return ws.deserializeAttachment() || null;
    } catch {
      return null;
    }
  }

  setMeta(ws, meta) {
    try {
      ws.serializeAttachment(meta);
    } catch {
      // Ignore if socket already closed.
    }
  }

  persistRoom(room) {
    this.ctx.storage.sql.exec(
      `INSERT OR REPLACE INTO rooms (code, created_at, config, match_state, last_field, last_bowler, expires_at, tokens, host)
       VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)`,
      room.code,
      room.createdAt,
      JSON.stringify(room.config || {}),
      room.matchState ? JSON.stringify(room.matchState) : null,
      room.lastField ? JSON.stringify(room.lastField) : null,
      room.lastBowler ? JSON.stringify(room.lastBowler) : null,
      room.expiresAt ?? null,
      JSON.stringify(room.tokens),
      room.host ? 1 : 0
    );
  }

  deleteRoom(code) {
    const room = this.rooms.get(code);
    if (room) {
      this.tellWatchers(room, { type: 'room_closed' });
      for (const w of room.watchers) this.setMeta(w, { ...this.getMeta(w), code: null, role: null });
      room.watchers.clear();
    }
    this.rooms.delete(code);
    this.ctx.storage.sql.exec('DELETE FROM rooms WHERE code = ?', code);
  }

  async scheduleNextAlarm() {
    let earliest = null;
    for (const room of this.rooms.values()) {
      if (room.expiresAt !== null && (earliest === null || room.expiresAt < earliest)) {
        earliest = room.expiresAt;
      }
    }
    if (earliest !== null) {
      await this.ctx.storage.setAlarm(earliest);
    }
  }

  async alarm() {
    const now = Date.now();
    for (const [code, room] of Array.from(this.rooms.entries())) {
      const webLive = room.peers.web && room.peers.web.readyState === 1;
      const vrLive = room.peers.vr && room.peers.vr.readyState === 1;
      if (!webLive && !vrLive && room.expiresAt !== null && room.expiresAt <= now) {
        this.deleteRoom(code);
      }
    }
    await this.scheduleNextAlarm();
  }

  async fetch(request) {
    const url = new URL(request.url);
    if (url.pathname === '/health') {
      return new Response(
        JSON.stringify({ ok: true, rooms: this.rooms.size, runtime: 'cloudflare-durable-object' }),
        {
          status: 200,
          headers: {
            'Content-Type': 'application/json',
            'Access-Control-Allow-Origin': '*',
          },
        }
      );
    }

    if ((request.headers.get('Upgrade') || '').toLowerCase() !== 'websocket') {
      return new Response('Expected WebSocket upgrade', { status: 426 });
    }

    const pair = new WebSocketPair();
    const [client, server] = Object.values(pair);
    this.ctx.acceptWebSocket(server);
    const ip = request.headers.get('CF-Connecting-IP') || 'local';
    this.setMeta(server, { code: null, role: null, ip, seenAt: Date.now() });

    return new Response(null, { status: 101, webSocket: client });
  }

  tellWatchers(room, payload) {
    for (const w of room.watchers) safeSendJson(w, payload);
  }

  // Its own message, not a role in join_room: a relay from before this would take any role it does not
  // know for the batter, and put the watcher in his place.
  watchRoom(ws, code) {
    const normalized = String(code || '').trim();
    const ip = this.getMeta(ws)?.ip;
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
    if (this.getMeta(ws)?.code !== normalized || !room.watchers.has(ws)) this.detachSocket(ws, true);
    room.watchers.add(ws);
    this.setMeta(ws, { ...this.getMeta(ws), code: normalized, role: 'watch', seenAt: Date.now() });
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

  // `host`: a headset playing on its own, to be watched. It holds the batter's place, and nobody bowls.
  createRoom(ws, config, host = false) {
    if (overLimit(this.counters, 'create', this.getMeta(ws)?.ip)) {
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
      expiresAt: null,
      peers: { web: host ? null : ws, vr: host ? ws : null },
      tokens: { web: host ? null : crypto.randomUUID(), vr: host ? crypto.randomUUID() : null },
      host,
      watchers: new Set(),
    };
    this.rooms.set(code, room);
    this.setMeta(ws, { ...this.getMeta(ws), code, role: host ? 'vr' : 'web' });
    this.persistRoom(room);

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
    const ip = this.getMeta(ws)?.ip;
    const room = this.rooms.get(normalized);
    const holder = room?.peers[targetRole];
    const owner = !!token && token === room?.tokens[targetRole];
    const held = (!!room?.host && !owner) || !!holder && holder !== ws && holder.readyState === 1 &&
      Date.now() - (this.getMeta(holder)?.seenAt ?? 0) < STALE_PEER_MS;
    const blocked = this.counters.get(`badJoin:${ip}`);
    const locked = !owner && blocked && blocked.count > LIMITS.badJoin.max && blocked.resetAt > Date.now();
    if (!room || (held && !owner) || locked) {
      const reason = overLimit(this.counters, 'badJoin', ip)
        ? 'Too many attempts. Try again in a minute.'
        : room ? `Room ${normalized} already has a player there.` : `Room ${normalized} not found.`;
      safeSendJson(ws, { type: 'error', reason });
      return null;
    }

    this.detachSocket(ws, this.getMeta(ws)?.code !== normalized);
    if (!owner) room.tokens[targetRole] = crypto.randomUUID();
    room.expiresAt = null;

    const previous = room.peers[targetRole];
    if (previous && previous !== ws && previous.readyState === 1) {
      safeSendJson(previous, { type: 'replaced', reason: 'Another client reconnected to this slot.' });
      try {
        previous.close(4001, 'Replaced by reconnect');
      } catch {}
    }

    room.peers[targetRole] = ws;
    this.setMeta(ws, { ...this.getMeta(ws), code: normalized, role: targetRole, seenAt: Date.now() });
    this.persistRoom(room);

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

  detachSocket(ws, explicitLeave = false) {
    const meta = this.getMeta(ws);
    if (!meta || !meta.code || !meta.role) return;
    this.setMeta(ws, { ...meta, code: null, role: null });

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
      if (explicitLeave) {
        this.deleteRoom(room.code);
      } else {
        room.expiresAt = Date.now() + DEFAULT_GRACE_MS;
        this.persistRoom(room);
        this.scheduleNextAlarm().catch(() => {});
      }
    }
  }

  async webSocketMessage(ws, message) {
    if ((typeof message === 'string' ? message.length : message.byteLength) > MAX_MESSAGE_BYTES) {
      ws.close(1009, 'Message too large');
      return;
    }
    const meta = this.getMeta(ws);
    // Written at most every 5 s: the telemetry stream would otherwise rewrite it 30 times a second.
    if (meta && Date.now() - (meta.seenAt ?? 0) > 5000) this.setMeta(ws, { ...meta, seenAt: Date.now() });

    // Fast path: raw binary telemetry forwarded straight to the opposite peer without parsing or SQLite I/O.
    if (typeof message !== 'string') {
      if (!meta || !meta.code || !meta.role) return;
      const room = this.rooms.get(meta.code);
      if (!room || meta.role === 'watch') return;
      const other = room.peers[meta.role === 'web' ? 'vr' : 'web'];
      safeSendBinary(other, message);
      if (meta.role === 'vr') for (const w of room.watchers) safeSendBinary(w, message);
      return;
    }

    let msg;
    try {
      msg = JSON.parse(message);
    } catch {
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
        // Only a relay at home can tell who is on the same network (server/rooms.js): here it takes the code.
        safeSendJson(ws, { type: 'matches', matches: [] });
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

    if (!meta || !meta.code || !meta.role) {
      safeSendJson(ws, { type: 'error', reason: 'Not in a room.' });
      return;
    }
    const room = this.rooms.get(meta.code);
    if (!room || meta.role === 'watch') return;

    // Persist key snapshots so a reconnecting headset or browser restores seamlessly after sleep.
    let dirty = false;
    if (msg.type === 'update_config' && msg.config && cacheable(msg.config)) {
      room.config = msg.config;
      dirty = true;
    } else if (msg.type === 'match_state' && msg.state && cacheable(msg.state)) {
      room.matchState = msg.state;
      dirty = true;
    } else if (msg.type === 'field_update' && msg.field && cacheable(msg.field)) {
      room.lastField = msg.field; // the client reads lastField as the field itself, not the envelope
      dirty = true;
    } else if (msg.type === 'bowler_selected' && cacheable(msg)) {
      room.lastBowler = msg;
      dirty = true;
    }
    if (dirty) {
      this.persistRoom(room);
    }

    const other = room.peers[meta.role === 'web' ? 'vr' : 'web'];
    safeSendJson(other, msg);
    if (WATCHED.has(msg.type)) this.tellWatchers(room, msg);
  }

  async webSocketClose(ws) {
    this.detachSocket(ws, false);
  }

  async webSocketError(ws) {
    this.detachSocket(ws, false);
  }
}

async function serveManifestAsset(request, env, url, entry) {
  const headers = new Headers({
    'Content-Type': entry.contentType,
    'Content-Length': String(entry.totalBytes),
    'Cache-Control': 'public, max-age=31536000, immutable',
    'Access-Control-Allow-Origin': '*',
  });
  if (entry.contentEncoding) {
    headers.set('Content-Encoding', entry.contentEncoding);
  }

  if (request.method === 'HEAD') {
    return new Response(null, { status: 200, headers });
  }

  if (entry.parts.length === 1) {
    const partUrl = new URL(entry.parts[0], url.origin);
    const partRes = await env.ASSETS.fetch(new Request(partUrl, { method: 'GET' }));
    if (!partRes.ok) {
      return new Response('Asset chunk missing', { status: 500 });
    }
    return new Response(partRes.body, {
      status: 200,
      headers,
      encodeBody: 'manual',
    });
  }

  // Stream multiple <=20 MiB chunks back-to-back as one continuous response with low memory usage.
  let partIndex = 0;
  let reader = null;
  const stream = new ReadableStream({
    async pull(controller) {
      while (true) {
        if (!reader) {
          if (partIndex >= entry.parts.length) {
            controller.close();
            return;
          }
          const partUrl = new URL(entry.parts[partIndex++], url.origin);
          const partRes = await env.ASSETS.fetch(new Request(partUrl, { method: 'GET' }));
          if (!partRes.ok || !partRes.body) {
            controller.error(new Error(`Missing asset chunk ${partUrl.pathname}: ${partRes.status}`));
            return;
          }
          reader = partRes.body.getReader();
        }
        const { done, value } = await reader.read();
        if (done) {
          reader = null;
          continue;
        }
        controller.enqueue(value);
        return;
      }
    },
    async cancel() {
      if (reader) {
        try {
          await reader.cancel();
        } catch {}
        reader = null;
      }
    },
  });

  return new Response(stream, {
    status: 200,
    headers,
    encodeBody: 'manual',
  });
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);

    // 1. WebSocket relay connections (same origin, e.g. wss://<worker>.workers.dev/)
    if ((request.headers.get('Upgrade') || '').toLowerCase() === 'websocket') {
      const stub = env.RELAY.get(env.RELAY.idFromName('global-relay'));
      return stub.fetch(request);
    }

    // 2. Health endpoint
    if (url.pathname === '/health') {
      const stub = env.RELAY.get(env.RELAY.idFromName('global-relay'));
      return stub.fetch(request);
    }

    // 3. Pre-compressed (.br/.gz) and chunked (>20 MiB) Unity WebGL Build assets
    const entry = ASSET_MANIFEST[url.pathname];
    if (entry) {
      return serveManifestAsset(request, env, url, entry);
    }

    // 4. All other static files (index.html, public.loader.js, TemplateData/*)
    const assetRes = await env.ASSETS.fetch(request);
    if (url.pathname === '/' || url.pathname === '/index.html') {
      const headers = new Headers(assetRes.headers);
      headers.set('Cache-Control', 'no-cache');
      return new Response(assetRes.body, {
        status: assetRes.status,
        statusText: assetRes.statusText,
        headers,
      });
    }
    return assetRes;
  },
};
