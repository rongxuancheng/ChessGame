import { DurableObject } from "cloudflare:workers";
import { Chess } from "chess.js";

interface Env {
  ROOMS: DurableObjectNamespace<ChessRoom>;
  ASSETS: Fetcher;
}
type Seat = "white" | "black";
type RoomState = { players: Partial<Record<Seat, string>>; moves: string[]; fen: string; status: "waiting" | "playing" | "finished" };

const fresh = (): RoomState => ({ players: {}, moves: [], fen: new Chess().fen(), status: "waiting" });
const validRoom = (value: string) => /^[A-HJ-NP-Z2-9]{6}$/.test(value);

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);
    if (url.pathname === "/ws") {
      const room = (url.searchParams.get("room") ?? "").toUpperCase();
      if (!validRoom(room)) return new Response("Invalid room code", { status: 400 });
      return env.ROOMS.get(env.ROOMS.idFromName(room)).fetch(request);
    }
    return env.ASSETS.fetch(request);
  }
};

export class ChessRoom extends DurableObject<Env> {
  private state: RoomState = fresh();
  private ready: Promise<void>;

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    this.ready = ctx.blockConcurrencyWhile(async () => {
      this.state = (await ctx.storage.get<RoomState>("room")) ?? fresh();
      ctx.getWebSockets().forEach((ws) => {
        const attachment = ws.deserializeAttachment() as { seat: Seat; token: string } | null;
        if (attachment) ws.serializeAttachment(attachment);
      });
    });
  }

  async fetch(request: Request): Promise<Response> {
    await this.ready;
    if (request.headers.get("Upgrade") !== "websocket") return new Response("WebSocket required", { status: 426 });
    const pair = new WebSocketPair();
    const [client, server] = Object.values(pair);
    const token = crypto.randomUUID();
    const seat: Seat = !this.state.players.white ? "white" : !this.state.players.black ? "black" : "white";
    // A reconnect token may reclaim a seat; new third players are spectators.
    const requestedToken = new URL(request.url).searchParams.get("token");
    const prior = requestedToken && Object.entries(this.state.players).find(([, t]) => t === requestedToken)?.[0] as Seat | undefined;
    const occupied = new Set(this.ctx.getWebSockets().map(ws => (ws.deserializeAttachment() as { seat: Seat })?.seat));
    const assigned: Seat | "spectator" = prior ?? (!occupied.has(seat) && !this.state.players[seat] ? seat : !occupied.has("white") && !this.state.players.white ? "white" : !occupied.has("black") && !this.state.players.black ? "black" : "spectator");
    const assignedToken = prior ? requestedToken! : token;
    if (assigned !== "spectator") this.state.players[assigned] = assignedToken;
    server.serializeAttachment({ seat: assigned, token: assignedToken });
    this.ctx.acceptWebSocket(server);
    await this.save();
    server.send(JSON.stringify({ type: "welcome", seat: assigned, token: assignedToken, state: this.publicState() }));
    this.broadcast({ type: "state", state: this.publicState() });
    return new Response(null, { status: 101, webSocket: client });
  }

  async webSocketMessage(ws: WebSocket, message: string | ArrayBuffer): Promise<void> {
    await this.ready;
    if (typeof message !== "string" || message.length > 1024) return;
    const player = ws.deserializeAttachment() as { seat: Seat | "spectator"; token: string } | null;
    if (!player || player.seat === "spectator") return;
    let data: { type?: string; from?: string; to?: string; promotion?: string };
    try { data = JSON.parse(message); } catch { return; }
    if (data.type !== "move" || !/^[a-h][1-8]$/.test(data.from ?? "") || !/^[a-h][1-8]$/.test(data.to ?? "")) return;
    if (this.state.status === "finished") return;
    const turn: Seat = this.state.moves.length % 2 === 0 ? "white" : "black";
    if (player.seat !== turn) { ws.send(JSON.stringify({ type: "error", message: "现在不是你的回合" })); return; }
    if (data.promotion && !["q", "r", "b", "n"].includes(data.promotion)) return;
    const game = new Chess(this.state.fen);
    try {
      const played = game.move({ from: data.from!, to: data.to!, promotion: data.promotion ?? "q" });
      if (!played) return;
    } catch {
      ws.send(JSON.stringify({ type: "error", message: "这步棋不合法" }));
      return;
    }
    this.state.moves.push(`${played.from}${played.to}${played.promotion ?? ""}`);
    this.state.fen = game.fen();
    this.state.status = "playing";
    if (game.isGameOver()) this.state.status = "finished";
    await this.save();
    this.broadcast({ type: "state", state: this.publicState() });
  }

  async webSocketClose(ws: WebSocket): Promise<void> {
    const player = ws.deserializeAttachment() as { seat: Seat; token: string } | null;
    if (player && this.state.players[player.seat] === player.token) {
      // Keep seat reservation for reconnection; clients retain their token locally.
      this.broadcast({ type: "presence", seat: player.seat, connected: false });
    }
  }

  private async save() { await this.ctx.storage.put("room", this.state); }
  private publicState() {
    return { moves: this.state.moves, fen: this.state.fen, status: this.state.status,
      players: { white: Boolean(this.state.players.white), black: Boolean(this.state.players.black) } };
  }
  private broadcast(value: unknown) {
    const payload = JSON.stringify(value);
    for (const ws of this.ctx.getWebSockets()) try { ws.send(payload); } catch { /* disconnected socket */ }
  }
}
