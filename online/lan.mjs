import { preview } from 'vite';
import { WebSocketServer, WebSocket } from 'ws';
import { networkInterfaces } from 'node:os';
import { randomUUID } from 'node:crypto';
import { act, expire, freshGame, startGame } from './src/room.mjs';

const server = await preview({ configFile: false, build: { outDir: '../web' },
  preview: { host: '0.0.0.0', port: 4173, strictPort: true } });
const wss = new WebSocketServer({ noServer: true });
const rooms = new Map();
const send = (socket, value) => { if (socket.readyState === WebSocket.OPEN) socket.send(JSON.stringify(value)); };
const publicState = room => ({ ...room.game, serverNow: Date.now(),
  players: { white: !!room.players.white, black: !!room.players.black },
  online: { white: [...room.sockets].some(s => s.seat === 'white'), black: [...room.sockets].some(s => s.seat === 'black') } });
const broadcast = room => { for (const socket of room.sockets) send(socket, { type: 'state', state: publicState(room) }); };

server.httpServer.on('upgrade', (request, socket, head) => {
  const url = new URL(request.url, 'http://localhost');
  if (url.pathname !== '/ws') return; // Vite handles its own connections.
  const code = (url.searchParams.get('room') || '').toUpperCase();
  if (!/^[A-HJ-NP-Z2-9]{6}$/.test(code)) { socket.destroy(); return; }
  wss.handleUpgrade(request, socket, head, ws => {
    let room = rooms.get(code);
    const intent = url.searchParams.get('intent');
    if ((intent === 'join' && !room) || (intent === 'create' && room)) {
      send(ws, { type: 'fatal', message: room ? '房间码已使用，请重新创建' : '找不到这个棋室' });
      ws.close(1000, 'Room unavailable'); return;
    }
    if (!room) { room = { game: freshGame(), players: {}, sockets: new Set(), touched: Date.now() }; rooms.set(code, room); }
    const requested = url.searchParams.get('token');
    const prior = Object.keys(room.players).find(side => room.players[side] === requested);
    const seat = prior || (!room.players.white ? 'white' : !room.players.black ? 'black' : 'spectator');
    const token = prior ? requested : randomUUID();
    if (seat !== 'spectator') {
      for (const old of room.sockets) if (old.seat === seat) { room.sockets.delete(old); old.close(1000, 'Reconnected'); }
      room.players[seat] = token;
    }
    ws.seat = seat; room.sockets.add(ws); room.touched = Date.now();
    if (room.players.white && room.players.black) startGame(room.game);
    expire(room.game);
    send(ws, { type: 'welcome', seat, token, state: publicState(room) }); broadcast(room);
    ws.on('message', raw => {
      if (seat === 'spectator' || !room.sockets.has(ws) || raw.length > 1024) return;
      let data; try { data = JSON.parse(raw.toString()); } catch { return; }
      if (!data || typeof data !== 'object') return;
      const before = room.game.revision;
      const error = act(room.game, seat, data);
      room.touched = Date.now();
      if (before !== room.game.revision) broadcast(room);
      if (error) send(ws, { type: 'error', message: error });
    });
    ws.on('close', () => { room.sockets.delete(ws); room.touched = Date.now(); broadcast(room); });
  });
});
setInterval(() => {
  for (const [code, room] of rooms) {
    if (expire(room.game)) broadcast(room);
    if (!room.sockets.size && Date.now() - room.touched > 3600000) rooms.delete(code);
  }
}, 1000).unref();
console.log('局域网棋室已启动。请让同一网络的玩家打开以下地址：');
for (const entries of Object.values(networkInterfaces())) for (const entry of entries || [])
  if (entry.family === 'IPv4' && !entry.internal) console.log(`  http://${entry.address}:4173`);
console.log('本机：http://localhost:4173');
