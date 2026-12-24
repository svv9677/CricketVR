'use strict';

const assert = require('assert');
const WebSocket = require('ws');
const { createRelayServer } = require('./index');

function connect(url) {
  return new Promise((resolve, reject) => {
    const ws = new WebSocket(url);
    const queue = [];
    const waiters = [];
    ws.on('message', (data, isBinary) => {
      const item = isBinary ? { binary: true, data } : { binary: false, json: JSON.parse(data.toString('utf8')) };
      if (waiters.length > 0) waiters.shift()(item);
      else queue.push(item);
    });
    ws.nextMessage = (timeoutMs = 2000) => {
      if (queue.length > 0) return Promise.resolve(queue.shift());
      return new Promise((res, rej) => {
        const timer = setTimeout(() => rej(new Error('Timed out waiting for WS message')), timeoutMs);
        waiters.push((item) => { clearTimeout(timer); res(item); });
      });
    };
    ws.on('open', () => resolve(ws));
    ws.on('error', reject);
  });
}

async function askOnce(url, payload) {
  const ws = await connect(url);
  ws.send(JSON.stringify(payload));
  return { ws, reply: (await ws.nextMessage()).json };
}

const ask = askOnce;
const pause = (ms) => new Promise((res) => setTimeout(res, ms));

// Watching: a copy of the match, no say in it, and no place taken. Used by the worker's test too.
async function watchCases(url, atHome) {
  const opened = [];
  const ask = async (...a) => { const r = await askOnce(...a); opened.push(r.ws); return r; };
  const create = { type: 'create_room', config: { player1: 'Tarun', player2: 'Alex' } };
  const { ws: web, reply: made } = await ask(url, create);
  const code = made.code;
  const early = await ask(url, { type: 'watch_room', code });
  assert.strictEqual(early.reply.type, 'room_joined');
  assert.strictEqual(early.reply.role, 'watch');
  assert.strictEqual(early.reply.token, undefined, 'no claim on a place');
  assert.strictEqual(early.reply.config.player1, 'Tarun');
  assert.strictEqual(early.reply.peerConnected, false);

  // The batter's place is still free, and the watcher hears him come in.
  const { ws: vr, reply: joined } = await ask(url, { type: 'join_room', code, role: 'vr' });
  assert.strictEqual(joined.type, 'room_joined');
  assert.strictEqual((await web.nextMessage()).json.type, 'peer_status');
  assert.strictEqual((await early.ws.nextMessage()).json.connected, true);

  // Pictures and the score reach both; the players' claims on the room do not.
  const picture = Buffer.from([1, 2, 3, 4]);
  vr.send(picture, { binary: true });
  assert.deepStrictEqual((await web.nextMessage()).data, picture);
  assert.deepStrictEqual((await early.ws.nextMessage()).data, picture);
  vr.send(JSON.stringify({ type: 'swap_roles', reason: joined.token }));
  assert.strictEqual((await web.nextMessage()).json.type, 'swap_roles');
  const state = { runs: 12 };
  vr.send(JSON.stringify({ type: 'match_state', state }));
  assert.deepStrictEqual((await web.nextMessage()).json.state, state);
  assert.deepStrictEqual((await early.ws.nextMessage()).json, { type: 'match_state', state }, 'swap_roles was not passed on');

  // Nothing a watcher sends gets to a player, or changes the match for the next to look in.
  early.ws.send(JSON.stringify({ type: 'match_state', state: { runs: 999 } }));
  early.ws.send(picture, { binary: true });
  early.ws.send(JSON.stringify({ type: 'ping', t: 5 }));
  assert.strictEqual((await early.ws.nextMessage()).json.type, 'pong');
  const late = await ask(url, { type: 'watch_room', code });
  assert.deepStrictEqual(late.reply.matchState, state);
  web.send(JSON.stringify({ type: 'field_update', field: { xs: [1], zs: [2] } }));
  assert.strictEqual((await vr.nextMessage()).json.type, 'field_update', 'the first thing the batter has had');
  assert.strictEqual((await late.ws.nextMessage()).json.type, 'field_update');

  // Going to look at another match, and a code that is none.
  assert.strictEqual((await ask(url, { type: 'watch_room', code: '0000' })).reply.type, 'error');

  // The players leave: the watchers are told, and the room does not live on for them.
  late.ws.close();
  web.send(JSON.stringify({ type: 'leave_room' }));
  vr.send(JSON.stringify({ type: 'leave_room' }));
  let last;
  do last = (await early.ws.nextMessage()).json; while (last.type !== 'room_closed');
  assert.strictEqual((await ask(url, { type: 'watch_room', code })).reply.type, 'error');

  // A headset playing on its own: watched the same way, and nobody can come in to bowl or to bat.
  const host = await ask(url, { type: 'host_room', config: { player1: 'CSK', player2: 'MI', solo: true } });
  assert.strictEqual(host.reply.type, 'room_created');
  for (const role of ['web', 'vr']) {
    assert.strictEqual((await ask(url, { type: 'join_room', code: host.reply.code, role })).reply.type, 'error');
  }
  const fan = await ask(url, { type: 'watch_room', code: host.reply.code });
  assert.strictEqual(fan.reply.peerConnected, true);
  host.ws.send(picture, { binary: true });
  assert.deepStrictEqual((await fan.ws.nextMessage()).data, picture);
  const { reply: list } = await ask(url, { type: 'list_matches' });
  assert.strictEqual(list.type, 'matches');
  assert.deepStrictEqual(list.matches.filter((m) => m.code === host.reply.code),
    atHome ? [{ code: host.reply.code, label: 'CSK v MI' }] : []);
  // Its Wi-Fi drops and it comes back with its claim.
  host.ws.close();
  assert.strictEqual((await fan.ws.nextMessage()).json.connected, false);
  const back = await ask(url, { type: 'join_room', code: host.reply.code, role: 'vr', token: host.reply.token });
  assert.strictEqual(back.reply.type, 'room_joined');
  assert.strictEqual((await fan.ws.nextMessage()).json.connected, true);

  // So many and no more.
  for (let i = 0; i < 7; i++) assert.strictEqual((await ask(url, { type: 'watch_room', code: host.reply.code })).reply.type, 'room_joined');
  assert.match((await ask(url, { type: 'watch_room', code: host.reply.code })).reply.reason, /as many watching/);
  back.ws.send(JSON.stringify({ type: 'leave_room' }));
  await pause(100);
  for (const ws of opened) ws.close();
}

// vr2 holds the headset slot and `created` the laptop's when this runs.
async function abuseCases(url, created, quietMs = 400) {
  const join = { type: 'join_room', code: created.code, role: 'web' };

  // A code alone does not take a slot someone is using.
  const stranger = await ask(url, join);
  assert.strictEqual(stranger.reply.type, 'error');
  assert.strictEqual(stranger.reply.matchState, undefined);

  // The token does, and so does the code once the holder has gone quiet.
  const owner = await ask(url, { ...join, token: created.token });
  assert.strictEqual(owner.reply.type, 'room_joined');
  await pause(quietMs);
  const later = await ask(url, join);
  assert.strictEqual(later.reply.type, 'room_joined');
  assert.notStrictEqual(later.reply.token, created.token);

  // One socket holds one room however often it creates.
  const rooms = async () => (await (await fetch(url.replace('ws', 'http') + '/health')).json()).rooms;
  const before = await rooms();
  const hoarder = await ask(url, { type: 'create_room' });
  for (let i = 0; i < 5; i++) {
    hoarder.ws.send(JSON.stringify({ type: 'create_room' }));
    await hoarder.ws.nextMessage();
  }
  assert.strictEqual(await rooms(), before + 1);

  // Creating and guessing are both rate limited.
  let reply = hoarder.reply;
  for (let i = 0; i < 20 && reply.type !== 'error'; i++) {
    hoarder.ws.send(JSON.stringify({ type: 'create_room' }));
    reply = (await hoarder.ws.nextMessage()).json;
  }
  assert.match(reply.reason, /Too many rooms/);
  for (let i = 0; i < 31; i++) {
    hoarder.ws.send(JSON.stringify({ type: 'join_room', code: '0000' }));
    reply = (await hoarder.ws.nextMessage()).json;
  }
  assert.match(reply.reason, /Too many attempts/);

  for (const c of [stranger, owner, later, hoarder]) c.ws.close();
}

async function run() {
  const { server } = createRelayServer({ graceMs: 5000, staleMs: 300 });
  await new Promise((res) => server.listen(0, '127.0.0.1', res));
  const port = server.address().port;
  const url = `ws://127.0.0.1:${port}`;

  try {
    // 1. Web creates a room
    const web = await connect(url);
    const cfg = { player1: 'Tarun', player2: 'Alex', overs: 5, wickets: 5 };
    web.send(JSON.stringify({ type: 'create_room', config: cfg }));
    const created = (await web.nextMessage()).json;
    assert.strictEqual(created.type, 'room_created');
    assert.match(created.code, /^\d{4}$/);

    // 2. VR joins with wrong code -> error
    const badVr = await connect(url);
    badVr.send(JSON.stringify({ type: 'join_room', code: '0000', role: 'vr' }));
    const err = (await badVr.nextMessage()).json;
    assert.strictEqual(err.type, 'error');
    badVr.close();

    // 3. VR joins real room
    const vr = await connect(url);
    vr.send(JSON.stringify({ type: 'join_room', code: created.code, role: 'vr' }));
    const joined = (await vr.nextMessage()).json;
    assert.strictEqual(joined.type, 'room_joined');
    assert.strictEqual(joined.config.player1, 'Tarun');
    assert.strictEqual(joined.peerConnected, true);

    const webNotified = (await web.nextMessage()).json;
    assert.strictEqual(webNotified.type, 'peer_status');
    assert.strictEqual(webNotified.role, 'vr');
    assert.strictEqual(webNotified.connected, true);

    // 4. Web sends field update and match state; VR receives it
    const field = { presetName: 'Standard', xs: [1, 2, 3], zs: [4, 5, 6] };
    const fieldMsg = { type: 'field_update', field };
    web.send(JSON.stringify(fieldMsg));
    const vrField = (await vr.nextMessage()).json;
    assert.deepStrictEqual(vrField, fieldMsg);

    // 5. VR streams raw binary telemetry -> Web receives exact bytes
    const sampleBytes = Buffer.from([0x54, 0x01, 0x10, 0x20, 0x30, 0x40]);
    vr.send(sampleBytes, { binary: true });
    const webTelemetry = await web.nextMessage();
    assert.strictEqual(webTelemetry.binary, true);
    assert.deepStrictEqual(webTelemetry.data, sampleBytes);

    // 6. VR caches match_state then disconnects (simulating Quest headset swap sleep)
    const state = { innings: 2, target: 42, runs: 10, wickets: 1 };
    vr.send(JSON.stringify({ type: 'match_state', state }));
    await web.nextMessage();
    vr.close();
    const disconnected = (await web.nextMessage()).json;
    assert.strictEqual(disconnected.type, 'peer_status');
    assert.strictEqual(disconnected.connected, false);

    // 7. VR reconnects to same room code and gets cached config, field, and matchState
    const vr2 = await connect(url);
    vr2.send(JSON.stringify({ type: 'join_room', code: created.code, role: 'vr' }));
    const rejoined = (await vr2.nextMessage()).json;
    assert.strictEqual(rejoined.type, 'room_joined');
    assert.deepStrictEqual(rejoined.matchState, state);
    assert.deepStrictEqual(rejoined.lastField, field);

    await watchCases(url, true);
    await abuseCases(url, created);

    web.close();
    vr2.close();
    console.log('ALL RELAY TESTS PASSED');
  } finally {
    server.close();
  }
}

module.exports = { abuseCases, watchCases, connect };

if (require.main === module) {
  run().catch((err) => {
    console.error(err);
    process.exit(1);
  });
}
