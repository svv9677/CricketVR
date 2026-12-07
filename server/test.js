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

async function run() {
  const { server } = createRelayServer({ graceMs: 5000 });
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
    const fieldMsg = { type: 'field_update', points: [{ x: 12, z: 18 }] };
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
    assert.deepStrictEqual(rejoined.lastField, fieldMsg);

    web.close();
    vr2.close();
    console.log('ALL RELAY TESTS PASSED');
  } finally {
    server.close();
  }
}

run().catch((err) => {
  console.error(err);
  process.exit(1);
});
