import { DurableObject } from 'cloudflare:workers';
import { act, expire, freshGame, startGame, type GameState, type Side } from './room.mjs';

interface Env { ROOMS: DurableObjectNamespace<ChessRoom>; ASSETS: Fetcher }
type Seat = Side | 'spectator';
type Room = GameState & { players: Partial<Record<Side, string>> };
type Attachment = { seat: Seat; token: string };

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);
    if (url.pathname === '/ws') {
      const room = (url.searchParams.get('room') ?? '').toUpperCase();
      if (!/^[A-HJ-NP-Z2-9]{6}$/.test(room)) return new Response('Invalid room code', { status: 400 });
      return env.ROOMS.get(env.ROOMS.idFromName(room)).fetch(request);
    }
    return env.ASSETS.fetch(request);
  }
};

export class ChessRoom extends DurableObject<Env> {
  private room: Room = { ...freshGame(), players: {} };
  private ready: Promise<void>;
  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    this.ready = ctx.blockConcurrencyWhile(async () => {
      const saved = await ctx.storage.get<Room>('room');
      if (saved) {
        this.room = { ...freshGame(), ...saved };
        // Older rooms did not have a clock or a revision.
        if (saved.revision === undefined && saved.status === 'playing') this.room.turnStarted = Date.now();
      }
    });
  }
  async fetch(request: Request): Promise<Response> {
    await this.ready;
    if (request.headers.get('Upgrade')?.toLowerCase() !== 'websocket') return new Response('WebSocket required', { status: 426 });
    const [client, server] = Object.values(new WebSocketPair());
    const intent = new URL(request.url).searchParams.get('intent');
    const exists = !!this.room.players.white;
    if ((intent === 'join' && !exists) || (intent === 'create' && exists)) {
      server.accept();
      server.send(JSON.stringify({ type: 'fatal', message: exists ? '房间码已使用，请重新创建' : '找不到这个棋室' }));
      server.close(1000, 'Room unavailable');
      return new Response(null, { status: 101, webSocket: client });
    }
    const requested = new URL(request.url).searchParams.get('token');
    const prior = (Object.entries(this.room.players).find(([, token]) => token === requested)?.[0]) as Side | undefined;
    const seat: Seat = prior ?? (!this.room.players.white ? 'white' : !this.room.players.black ? 'black' : 'spectator');
    const token = prior ? requested! : crypto.randomUUID();
    if (seat !== 'spectator') {
      for (const socket of this.ctx.getWebSockets()) {
        if ((socket.deserializeAttachment() as Attachment | null)?.seat === seat) socket.close(1000, 'Reconnected');
      }
      this.room.players[seat] = token;
    }
    server.serializeAttachment({ seat, token });
    this.ctx.acceptWebSocket(server);
    if (this.room.players.white && this.room.players.black) startGame(this.room);
    expire(this.room);
    await this.save();
    server.send(JSON.stringify({ type: 'welcome', seat, token, state: this.publicState() }));
    this.broadcast();
    return new Response(null, { status: 101, webSocket: client });
  }
  async webSocketMessage(ws: WebSocket, message: string | ArrayBuffer): Promise<void> {
    await this.ready;
    const player = ws.deserializeAttachment() as Attachment | null;
    if (!player || player.seat === 'spectator' || this.room.players[player.seat] !== player.token || typeof message !== 'string' || message.length > 1024) return;
    let data;
    try { data = JSON.parse(message); } catch { return; }
    if (!data || typeof data !== 'object') return;
    const before = this.room.revision;
    const error = act(this.room, player.seat, data);
    if (this.room.revision !== before) { await this.save(); this.broadcast(); }
    if (error) ws.send(JSON.stringify({ type: 'error', message: error }));
  }
  async webSocketClose(): Promise<void> { await this.ready; this.broadcast(); }
  async alarm(): Promise<void> {
    await this.ready;
    if (expire(this.room)) { await this.save(); this.broadcast(); }
    else await this.schedule();
  }
  private async schedule() {
    if (this.room.status === 'playing' && this.room.turnStarted !== null) {
      const side = this.room.moves.length % 2 ? 'black' : 'white';
      await this.ctx.storage.setAlarm(this.room.turnStarted + this.room.remaining[side]);
    } else await this.ctx.storage.deleteAlarm();
  }
  private async save() { await this.ctx.storage.put('room', this.room); await this.schedule(); }
  private publicState() {
    const { players, ...game } = this.room;
    const online = new Set(this.ctx.getWebSockets().filter(ws => ws.readyState === 1)
      .map(ws => (ws.deserializeAttachment() as Attachment | null)?.seat));
    return { ...game, serverNow: Date.now(), players: { white: !!players.white, black: !!players.black },
      online: { white: online.has('white'), black: online.has('black') } };
  }
  private broadcast() {
    const payload = JSON.stringify({ type: 'state', state: this.publicState() });
    for (const ws of this.ctx.getWebSockets()) try { ws.send(payload); } catch { /* closed */ }
  }
}
