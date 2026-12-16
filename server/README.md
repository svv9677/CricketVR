# CricketVR Local Match Relay Server

Lightweight Node.js WebSocket relay connecting the **Unity WebGL Bowler** client and **Meta Quest VR Batter** client via a 4-digit room code. Also serves the built Unity WebGL bundle if placed in `server/public/`.

## Local Development

```bash
cd server
npm install
npm test
npm start
```

The server listens on `ws://localhost:8080` (health check at `http://localhost:8080/health`).

## Cloud Deployment (Render / Fly.io / Railway)

- **Render:** Point a new Web Service at `server/` (or import `server/render.yaml`).
- **Fly.io / Railway:** Deploy `server/` with `npm start` listening on `process.env.PORT`.
- Optional: copy the built Unity WebGL output into `server/public/` to host the browser client and WebSocket relay on the same origin (supports `.br` and `.gz` compressed Unity builds automatically).
