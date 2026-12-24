'use strict';

const http = require('http');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { WebSocketServer } = require('ws');
const { RoomManager } = require('./rooms');

const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'application/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.wasm': 'application/wasm',
  '.data': 'application/octet-stream',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.svg': 'image/svg+xml',
  '.ico': 'image/x-icon',
};

function createRelayServer(options = {}) {
  const publicDir = options.publicDir || path.join(__dirname, 'public');
  const manager = new RoomManager({ graceMs: options.graceMs, staleMs: options.staleMs });

  const server = http.createServer((req, res) => {
    const urlPath = (req.url || '/').split('?')[0];
    if (urlPath === '/health') {
      res.writeHead(200, {
        'Content-Type': 'application/json',
        'Access-Control-Allow-Origin': '*',
      });
      res.end(JSON.stringify({ ok: true, rooms: manager.size, uptimeSec: Math.floor(process.uptime()) }));
      return;
    }

    // Optional static hosting for the compiled Unity WebGL build in server/public/
    if (fs.existsSync(publicDir)) {
      const rel = urlPath === '/' ? 'index.html' : urlPath.replace(/^\/+/, '');
      const filePath = path.normalize(path.join(publicDir, rel));
      if (filePath.startsWith(publicDir) && fs.existsSync(filePath) && fs.statSync(filePath).isFile()) {
        const headers = { 'Access-Control-Allow-Origin': '*' };
        let baseName = filePath;
        if (filePath.endsWith('.br')) {
          headers['Content-Encoding'] = 'br';
          baseName = filePath.slice(0, -3);
        } else if (filePath.endsWith('.gz')) {
          headers['Content-Encoding'] = 'gzip';
          baseName = filePath.slice(0, -3);
        }
        headers['Content-Type'] = MIME[path.extname(baseName).toLowerCase()] || 'application/octet-stream';
        res.writeHead(200, headers);
        fs.createReadStream(filePath).pipe(res);
        return;
      }
    }

    res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8' });
    res.end('CricketVR Local Match Relay is running. Connect via WebSocket or place WebGL build in server/public/.\n');
  });

  const wss = new WebSocketServer({ server, maxPayload: 64 * 1024 });

  // Heartbeat keeps cloud proxies (Render, Fly.io, Railway) from dropping idle connections.
  const heartbeat = setInterval(() => {
    for (const ws of wss.clients) {
      if (ws.isAlive === false) {
        ws.terminate();
        continue;
      }
      ws.isAlive = false;
      ws.ping();
    }
  }, 25000);
  if (heartbeat.unref) heartbeat.unref();

  wss.on('connection', (ws, req) => {
    ws.isAlive = true;
    // Behind Render's proxy the socket address is the proxy's, the client's is in the header.
    const forwarded = process.env.RENDER && req.headers['x-forwarded-for'];
    manager.register(ws, forwarded ? forwarded.split(',')[0].trim() : req.socket.remoteAddress);
    ws.on('pong', () => { ws.isAlive = true; });
    ws.on('message', (data, isBinary) => manager.handleMessage(ws, data, isBinary));
    ws.on('close', () => manager.handleClose(ws));
    ws.on('error', () => manager.handleClose(ws));
  });

  wss.on('close', () => {
    clearInterval(heartbeat);
    manager.dispose();
  });

  return { server, wss, manager };
}

if (require.main === module) {
  const port = Number(process.env.PORT || 9090);
  const { server } = createRelayServer();
  server.listen(port, '0.0.0.0', () => {
    console.log(`[CricketVR Relay] Listening on http://0.0.0.0:${port}`);
    // What to type into a laptop on the same network, to bowl or to watch.
    for (const list of Object.values(os.networkInterfaces())) {
      for (const a of list) {
        if (a.family === 'IPv4' && !a.internal) console.log(`  On this network: http://${a.address}:${port}`);
      }
    }
  });
}

module.exports = { createRelayServer };
