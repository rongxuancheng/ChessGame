export type Side = 'white' | 'black';
export type GameState = { moves: string[]; fen: string; status: 'waiting' | 'playing' | 'finished'; revision: number; reason: string; drawOffer: Side | null; remaining: Record<Side, number>; turnStarted: number | null };
export function freshGame(): GameState;
export function sideToMove(game: import('chess.js').Chess): Side;
export function other(side: Side): Side;
export function replay(moves: string[]): import('chess.js').Chess;
export function startGame(state: GameState, now?: number): boolean;
export function expire(state: GameState, now?: number): boolean;
export function act(state: GameState, side: Side, data: { type?: string; from?: string; to?: string; promotion?: string; revision?: number }, now?: number): string;
