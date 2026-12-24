'use strict';

const assert = require('assert');
const crypto = require('crypto');
const fs = require('fs');
const path = require('path');
const http = require('http');
const https = require('https');
const WebSocket = require('ws');
const { abuseCases, watchCases } = require('../server/test');

const BASE_URL = process.env.TEST_BASE_URL || 'http://127.0.0.1:8787';
const WS_URL = BASE_URL.replace(/^http/, 'ws');

function fetchRaw(urlStr) {
  return new Promise((resolve, reject) => {
    const mod = urlStr.startsWith('https') ? https : http;
    const req = mod.get(urlStr, { headers: { 'Accept-Encoding': 'br, gzip' } }, (res) => {
      const hash = crypto.createHash('sha256');
      let byteLength = 0;
      res.on('data', (chunk) => {
        hash.update(chunk);
        byteLength += chunk.length;
      });
      res.on('end', () => {
        resolve({
          status: res.statusCode,
          headers: res.headers,
          byteLength,
          sha256: hash.digest('hex'),
        });
      });
    });
    req.on('error', reject);
  });
}

function sha256File(filePath) {
  const hash = crypto.createHash('sha256');
  const data = fs.readFileSync(filePath);
  hash.update(data);
  return { byteLength: data.length, sha256: hash.digest('hex') };
}

function connect(url) {
  return new Promise((resolve, reject) => {
    const ws = new WebSocket(url);
    const queue = [];
    const waiters = [];
    ws.on('message', (data, isBinary) => {
      const item = isBinary
        ? { binary: true, data }
        : { binary: false, json: JSON.parse(data.toString('utf8')) };
      if (waiters.length > 0) waiters.shift()(item);
      else queue.push(item);
    });
    ws.nextMessage = (timeoutMs = 5000) => {
      if (queue.length > 0) return Promise.resolve(queue.shift());
      return new Promise((res, rej) => {
        const timer = setTimeout(() => rej(new Error('Timed out waiting for WS message')), timeoutMs);
        waiters.push((item) => {
          clearTimeout(timer);
          res(item);
        });
      });
    };
    ws.on('open', () => resolve(ws));
    ws.on('error', reject);
  });
}

async function run() {
  // 1. Health check
  const health = await fetchRaw(`${BASE_URL}/health`);
  assert.strictEqual(health.status, 200);
  console.log('✓ /health returned 200');

  // 2. Index HTML
  const idx = await fetchRaw(`${BASE_URL}/`);
  assert.strictEqual(idx.status, 200);
  assert.match(idx.headers['content-type'] || '', /text\/html/);
  console.log('✓ / serves index.html');

  // 3. Exact byte-for-byte integrity of chunked public.data.br + Brotli headers
  const srcPublic = path.resolve(__dirname, '../server/public');
  for (const rel of ['Build/public.data.br', 'Build/public.wasm.br', 'Build/public.framework.js.br']) {
    const expected = sha256File(path.join(srcPublic, rel));
    const got = await fetchRaw(`${BASE_URL}/${rel}`);
    assert.strictEqual(got.status, 200, `${rel} status`);
    assert.strictEqual(got.headers['content-encoding'], 'br', `${rel} Content-Encoding`);
    assert.strictEqual(got.byteLength, expected.byteLength, `${rel} byteLength`);
    assert.strictEqual(got.sha256, expected.sha256, `${rel} sha256 mismatch`);
    console.log(`✓ /${rel} exact byte match (${(got.byteLength / (1024 * 1024)).toFixed(2)} MB, Content-Encoding: br, Content-Type: ${got.headers['content-type']})`);
  }

  // 4. WebSocket relay protocol parity (create, bad code, join, JSON, binary telemetry, disconnect + reconnect)
  const web = await connect(WS_URL);
  const cfg = { player1: 'Tarun', player2: 'Alex', overs: 5, wickets: 5 };
  web.send(JSON.stringify({ type: 'create_room', config: cfg }));
  const created = (await web.nextMessage()).json;
  assert.strictEqual(created.type, 'room_created');
  assert.match(created.code, /^\d{4}$/);

  const badVr = await connect(WS_URL);
  badVr.send(JSON.stringify({ type: 'join_room', code: '0000', role: 'vr' }));
  const err = (await badVr.nextMessage()).json;
  assert.strictEqual(err.type, 'error');
  badVr.close();

  const vr = await connect(WS_URL);
  vr.send(JSON.stringify({ type: 'join_room', code: created.code, role: 'vr' }));
  const joined = (await vr.nextMessage()).json;
  assert.strictEqual(joined.type, 'room_joined');
  assert.strictEqual(joined.config.player1, 'Tarun');
  assert.strictEqual(joined.peerConnected, true);

  const webNotified = (await web.nextMessage()).json;
  assert.strictEqual(webNotified.type, 'peer_status');
  assert.strictEqual(webNotified.role, 'vr');
  assert.strictEqual(webNotified.connected, true);

  const field = { presetName: 'Standard', xs: [1, 2, 3], zs: [4, 5, 6] };
  const fieldMsg = { type: 'field_update', field };
  web.send(JSON.stringify(fieldMsg));
  const vrField = (await vr.nextMessage()).json;
  assert.deepStrictEqual(vrField, fieldMsg);

  const sampleBytes = Buffer.from([0x4c, 0x02, 0x10, 0x20, 0x30, 0x40]);
  vr.send(sampleBytes, { binary: true });
  const webTelemetry = await web.nextMessage();
  assert.strictEqual(webTelemetry.binary, true);
  assert.deepStrictEqual(webTelemetry.data, sampleBytes);

  const state = { innings: 2, target: 42, runs: 10, wickets: 1 };
  vr.send(JSON.stringify({ type: 'match_state', state }));
  await web.nextMessage();
  vr.close();
  const disconnected = (await web.nextMessage()).json;
  assert.strictEqual(disconnected.type, 'peer_status');
  assert.strictEqual(disconnected.connected, false);

  const vr2 = await connect(WS_URL);
  vr2.send(JSON.stringify({ type: 'join_room', code: created.code, role: 'vr' }));
  const rejoined = (await vr2.nextMessage()).json;
  assert.strictEqual(rejoined.type, 'room_joined');
  assert.deepStrictEqual(rejoined.matchState, state);
  assert.deepStrictEqual(rejoined.lastField, field);

  // The worker's quiet limit is fixed at 35 s.
  await watchCases(WS_URL, false);
  await abuseCases(WS_URL, created, 36000);

  web.send(JSON.stringify({ type: 'leave_room' }));
  vr2.send(JSON.stringify({ type: 'leave_room' }));
  web.close();
  vr2.close();
  console.log('✓ ALL CLOUDFLARE WORKER + DURABLE OBJECT RELAY TESTS PASSED');
}

run().catch((err) => {
  console.error(err);
  process.exit(1);
});
