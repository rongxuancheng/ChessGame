import { Chess } from 'chess.js';

export const freshGame = () => ({ moves: [], fen: new Chess().fen(), status: 'waiting', revision: 0,
  reason: '', drawOffer: null, remaining: { white: 600000, black: 600000 }, turnStarted: null });
export const sideToMove = game => game.turn() === 'w' ? 'white' : 'black';
export const other = side => side === 'white' ? 'black' : 'white';

// Replay coordinates so repetition and castling history survive a restart.
export function replay(moves) {
  const game = new Chess();
  for (const move of moves) game.move({ from: move.slice(0, 2), to: move.slice(2, 4), promotion: move[4] || 'q' });
  return game;
}

export function startGame(state, now = Date.now()) {
  if (state.status !== 'waiting') return false;
  state.status = 'playing'; state.turnStarted = now; state.revision++; return true;
}

export function expire(state, now = Date.now()) {
  if (state.status !== 'playing' || state.turnStarted === null) return false;
  const side = state.moves.length % 2 ? 'black' : 'white';
  if (now - state.turnStarted < state.remaining[side]) return false;
  state.remaining[side] = 0; state.status = 'finished'; state.reason = `timeout:${side}`;
  state.turnStarted = null; state.drawOffer = null; state.revision++; return true;
}

export function act(state, side, data, now = Date.now()) {
  if (expire(state, now)) return '';
  if (state.status !== 'playing') return '对局尚未开始或已结束';
  if (data.type === 'resign') {
    state.status = 'finished'; state.reason = `resign:${side}`; state.turnStarted = null;
    state.drawOffer = null; state.revision++; return '';
  }
  if (data.type === 'draw-offer') { state.drawOffer = side; state.revision++; return ''; }
  if (data.type === 'draw-decline' || data.type === 'draw-accept') {
    if (!state.drawOffer || state.drawOffer === side) return '没有可处理的和棋请求';
    if (data.type === 'draw-accept') { state.status = 'finished'; state.reason = 'agreement'; state.turnStarted = null; }
    state.drawOffer = null; state.revision++; return '';
  }
  if (data.type !== 'move' || !/^[a-h][1-8]$/.test(data.from ?? '') || !/^[a-h][1-8]$/.test(data.to ?? '') ||
      (data.promotion && !['q','r','b','n'].includes(data.promotion))) return '无效的操作';
  if (data.revision !== undefined && data.revision !== state.revision) return '局面已更新，请重新选择';
  const game = replay(state.moves);
  if (sideToMove(game) !== side) return '现在不是你的回合';
  let played;
  try { played = game.move({ from: data.from, to: data.to, promotion: data.promotion || 'q' }); }
  catch { return '这步棋不合法'; }
  if (state.turnStarted !== null) state.remaining[side] = Math.max(0, state.remaining[side] - (now - state.turnStarted));
  state.moves.push(`${played.from}${played.to}${played.promotion || ''}`); state.fen = game.fen();
  state.turnStarted = now; state.drawOffer = null; state.revision++;
  if (game.isGameOver()) {
    state.status = 'finished'; state.turnStarted = null;
    state.reason = game.isCheckmate() ? `mate:${sideToMove(game)}` : game.isStalemate() ? 'stalemate' :
      game.isThreefoldRepetition() ? 'repetition' : game.isInsufficientMaterial() ? 'material' : 'fifty';
  }
  return '';
}
