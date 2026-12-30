import { Chess } from 'chess.js';

const value = { p: 100, n: 320, b: 330, r: 500, q: 900, k: 0 };
function evaluate(game, perspective) {
  if (game.isCheckmate()) return game.turn() === perspective ? -100000 : 100000;
  if (game.isDraw()) return 0;
  let score = 0;
  for (const row of game.board()) for (const p of row) if (p) {
    const file = p.square.charCodeAt(0) - 97, rank = Number(p.square[1]) - 1;
    const center = 3.5 - (Math.abs(file - 3.5) + Math.abs(rank - 3.5)) / 2;
    const advance = p.type === 'p' ? (p.color === 'w' ? rank : 7 - rank) * 5 : 0;
    const positional = p.type === 'k' ? 0 : center * (p.type === 'n' ? 12 : 5) + advance;
    score += (p.color === perspective ? 1 : -1) * (value[p.type] + positional);
  }
  return score;
}
function search(game, depth, alpha, beta, side, deadline) {
  if (!depth || game.isGameOver() || performance.now() >= deadline) return evaluate(game, side);
  const maximize = game.turn() === side;
  let best = maximize ? -Infinity : Infinity;
  const moves = game.moves({ verbose: true }).sort((a,b) => (b.captured ? value[b.captured] : 0) - (a.captured ? value[a.captured] : 0));
  for (const move of moves) {
    game.move(move); const score = search(game, depth - 1, alpha, beta, side, deadline); game.undo();
    best = maximize ? Math.max(best, score) : Math.min(best, score);
    if (maximize) alpha = Math.max(alpha, best); else beta = Math.min(beta, best);
    if (beta <= alpha || performance.now() >= deadline) break;
  }
  return best;
}
self.onmessage = ({ data }) => {
  const game = new Chess();
  for (const m of data.moves) game.move(m);
  const side = game.turn(), legal = game.moves({ verbose: true });
  if (!legal.length) { self.postMessage(null); return; }
  const budget = { easy: 150, medium: 600, hard: 1800 }[data.level] || 600;
  const maxDepth = { easy: 1, medium: 2, hard: 4 }[data.level] || 2;
  const deadline = performance.now() + budget;
  let best = legal[Math.floor(Math.random() * legal.length)];
  for (let depth = 1; depth <= maxDepth; depth++) {
    let score = -Infinity, candidate = best, complete = true;
    for (const move of legal) {
      game.move(move); const result = search(game, depth - 1, -Infinity, Infinity, side, deadline); game.undo();
      if (result > score) { score = result; candidate = move; }
      if (performance.now() >= deadline) { complete = false; break; }
    }
    if (!complete) break;
    best = candidate;
  }
  self.postMessage({ from: best.from, to: best.to, promotion: best.promotion || 'q' });
};
