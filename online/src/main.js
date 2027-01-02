import { Chess } from 'chess.js';
import { replay } from './room.mjs';
import { calculateMove } from './ai-engine.js';
import './style.css';

const $ = s => document.querySelector(s);
const nativeShell = window.CHESS_NATIVE === true || location.protocol === 'capacitor:' || location.hostname === 'localhost' && location.port === '';
if (nativeShell) {
  $('#server-wrap').classList.remove('hidden');
  $('#server-url').value = localStorage.getItem('studio-server') || '';
}
function serverOrigin() {
  if (window.CHESS_PAGES_SERVER && mode === 'cloud') return window.CHESS_PAGES_SERVER;
  if (!nativeShell) return location.origin;
  try {
    const url = new URL($('#server-url').value.trim());
    if (!['https:', 'http:'].includes(url.protocol)) return null;
    localStorage.setItem('studio-server', url.origin);
    return url.origin;
  } catch { return null; }
}
const glyph = { w: { k:'♔', q:'♕', r:'♖', b:'♗', n:'♘', p:'♙' }, b: { k:'♚', q:'♛', r:'♜', b:'♝', n:'♞', p:'♟' } };
const names = { ai:'人机对战', local:'双人同屏', cloud:'云端联机', lan:'局域网' };
const alphabet = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
let mode = 'ai', game = new Chess(), active = false, flipped = false, selected = '', legal = [];
let human = 'w', level = 'medium', worker, socket, retry, room = '', seat = 'spectator', state, pending = false;
let review = null, ended = '', localOffer = '', serverOffset = 0, connection = false, generation = 0, toastTimer;
let motion = localStorage.getItem('studio-motion') !== 'off';
function applyMotion() {
  document.documentElement.classList.toggle('no-motion', !motion);
  $('#motion-toggle').textContent = motion ? '✦ 动效开启' : '动效关闭';
  $('#motion-toggle').setAttribute('aria-pressed', String(motion));
}
applyMotion();
$('#motion-toggle').onclick = () => { motion = !motion; localStorage.setItem('studio-motion', motion ? 'on' : 'off'); applyMotion(); };
function toast(text) {
  $('#toast').textContent = text; $('#toast').classList.add('visible');
  clearTimeout(toastTimer); toastTimer = setTimeout(() => $('#toast').classList.remove('visible'), 2500);
}
const isNetwork = () => mode === 'cloud' || mode === 'lan';
const validRoom = code => /^[A-HJ-NP-Z2-9]{6}$/.test(code);
function makeRoom() {
  const bytes = crypto.getRandomValues(new Uint32Array(6));
  return Array.from(bytes, n => alphabet[n % alphabet.length]).join('');
}
function chooseMode(value) {
  mode = value;
  document.querySelectorAll('.mode').forEach(b => {
    b.classList.toggle('active', b.dataset.mode === mode); b.setAttribute('aria-pressed', String(b.dataset.mode === mode));
  });
  $('#local-settings').classList.toggle('hidden', isNetwork());
  $('#network-settings').classList.toggle('hidden', !isNetwork());
  $('#level-wrap').classList.toggle('hidden', mode !== 'ai');
  $('#side-wrap').classList.toggle('hidden', mode !== 'ai');
  $('#network-hint').textContent = mode === 'cloud' ? '通过当前站点的云端服务创建或加入棋室。' :
    '房主运行 npm run lan 后，所有玩家打开终端显示的局域网地址，再创建或加入棋室。';
  $('#form-error').textContent = '';
}
document.querySelectorAll('.mode').forEach(b => b.onclick = () => chooseMode(b.dataset.mode));
chooseMode('ai');
const mini = $('#mini-board');
const initial = new Chess().board();
initial.forEach((row, r) => row.forEach((p, c) => {
  const cell = document.createElement('span'); cell.className = 'mini-cell'; cell.textContent = p ? glyph[p.color][p.type] : ''; mini.append(cell);
}));
function resetTransient() {
  selected = ''; legal = []; review = null; ended = ''; localOffer = ''; pending = false;
}
function showGame() {
  active = true; $('#lobby').classList.add('hidden'); $('#game').classList.remove('hidden');
  $('#game-mode').textContent = names[mode].toUpperCase();
  $('#room-card').classList.toggle('hidden', !isNetwork()); $('#room-code').textContent = room;
  render();
}
function startLocal() {
  stopAI(); resetTransient(); game = new Chess(); state = null;
  level = $('#level').value; human = $('#side').value;
  if (human === 'random') human = Math.random() < .5 ? 'w' : 'b';
  flipped = mode === 'ai' && human === 'b'; showGame(); scheduleAI();
}
$('#start-local').onclick = startLocal;
$('#room-input').oninput = e => { e.target.value = e.target.value.toUpperCase().replace(/[^A-HJ-NP-Z2-9]/g, ''); };
$('#create-room').onclick = () => connect(makeRoom(), 'create');
$('#join-room').onclick = () => {
  const code = $('#room-input').value.trim();
  if (!validRoom(code)) { $('#form-error').textContent = '请输入有效的 6 位房间码。'; return; }
  connect(code, 'join');
};
let initialIntent = '';
function connect(code, intent) {
  if (!serverOrigin()) { $('#form-error').textContent = '请先填写完整的服务器地址。'; return; }
  stopAI(); resetTransient(); room = code; state = null; game = new Chess(); seat = 'spectator'; connection = false;
  initialIntent = intent; flipped = false; generation++; showGame(); openSocket(generation);
}
function openSocket(id) {
  if (!active || id !== generation) return;
  const origin = serverOrigin();
  const url = new URL('/ws', origin); url.protocol = url.protocol === 'https:' ? 'wss:' : 'ws:';
  url.searchParams.set('room', room);
  if (initialIntent) url.searchParams.set('intent', initialIntent);
  const key = `studio-seat:${origin}:${room}`;
  const token = sessionStorage.getItem(key); if (token) url.searchParams.set('token', token);
  const current = socket = new WebSocket(url);
  current.onopen = () => { if (id === generation) { connection = true; render(); } };
  current.onmessage = event => {
    if (id !== generation) return;
    let msg; try { msg = JSON.parse(event.data); } catch { return; }
    if (msg.type === 'welcome') {
      initialIntent = '';
      seat = msg.seat; if (seat !== 'spectator') sessionStorage.setItem(key, msg.token);
      flipped = seat === 'black'; sync(msg.state);
    } else if (msg.type === 'fatal') {
      active = false; generation++; clearTimeout(retry); current.close();
      $('#game').classList.add('hidden'); $('#lobby').classList.remove('hidden');
      $('#form-error').textContent = msg.message;
    } else if (msg.type === 'state') sync(msg.state);
    else if (msg.type === 'error') { pending = false; toast(msg.message); render(); }
  };
  current.onclose = event => {
    if (id !== generation || !active) return;
    connection = false; pending = false;
    if (event.reason === 'Reconnected') { toast('此座位已在另一连接中打开'); render(); return; }
    render(); clearTimeout(retry); retry = setTimeout(() => openSocket(id), 2000);
  };
  current.onerror = () => { /* close handles retry */ };
}
function sync(next) {
  if (!next || (state && next.revision < state.revision)) return;
  const before = state?.moves ?? [];
  state = next; serverOffset = (next.serverNow || Date.now()) - Date.now();
  try { game = replay(next.moves); } catch { toast('棋局记录无法读取'); return; }
  pending = false; selected = ''; legal = []; review = null;
  const last = next.moves.length > before.length ? next.moves.at(-1) : null;
  render(last);
}
function send(data) {
  if (!connection || socket?.readyState !== WebSocket.OPEN) { toast('连接已中断'); return false; }
  socket.send(JSON.stringify(data)); pending = true; return true;
}
function stopAI() { if (worker) { worker.terminate(); worker = null; } }
function scheduleAI() {
  stopAI();
  if (!active || mode !== 'ai' || ended || game.isGameOver() || game.turn() === human) return;
  const input = { moves: coordinates(), level };
  function finish(current, data) {
    if (worker !== current) return;
    stopAI();
    if (data && active && mode === 'ai' && !ended && game.turn() !== human) {
      try { const m = game.move(data); resetSelection(); render(m.from + m.to + (m.promotion || '')); }
      catch { toast('电脑走棋失败，请重新开始'); }
    }
  }
  function fallback() {
    stopAI();
    const timer = setTimeout(() => {
      try { finish(local, calculateMove(input)); }
      catch { stopAI(); toast('电脑计算失败，请重新开始'); render(); }
    }, 0);
    const local = worker = { terminate: () => clearTimeout(timer) };
  }
  try {
    const current = worker = new Worker(new URL('./ai-worker.js', import.meta.url), { type: 'module' });
    current.onmessage = ({ data }) => finish(current, data);
    current.onerror = () => { if (worker === current) fallback(); };
    current.postMessage(input);
  } catch { fallback(); }
  renderStatus();
}
function coordinates() { return game.history({ verbose: true }).map(m => m.from + m.to + (m.promotion || '')); }
function resetSelection() { selected = ''; legal = []; }
function canMove() {
  if (!active || review !== null || ended || game.isGameOver() || pending) return false;
  if (mode === 'ai') return game.turn() === human && !worker;
  if (isNetwork()) return connection && state?.status === 'playing' && seat !== 'spectator' && game.turn() === (seat === 'white' ? 'w' : 'b');
  return true;
}
async function promote(color) {
  const dialog = $('#promotion'), options = $('.promotion-options'); options.replaceChildren();
  return new Promise(resolve => {
    for (const type of ['q','r','b','n']) {
      const b = document.createElement('button'); b.className = 'secondary'; b.textContent = glyph[color][type]; b.setAttribute('aria-label', type);
      b.onclick = () => { dialog.close(); resolve(type); }; options.append(b);
    }
    dialog.oncancel = () => resolve(null); dialog.showModal();
  });
}
async function squareClick(square) {
  if (!canMove()) return;
  if (selected && legal.some(m => m.to === square)) {
    const options = legal.filter(m => m.to === square), from = selected;
    let promotion;
    if (options.some(m => m.promotion)) { promotion = await promote(game.turn()); if (!promotion || !canMove()) return; }
    const move = { from, to: square, ...(promotion ? { promotion } : {}) };
    resetSelection();
    if (isNetwork()) { send({ type: 'move', ...move, revision: state.revision }); render(); }
    else {
      try { const m = game.move(move); localOffer = ''; render(m.from + m.to + (m.promotion || '')); scheduleAI(); }
      catch { render(); }
    }
    return;
  }
  const piece = game.get(square);
  if (piece?.color === game.turn()) { selected = square; legal = game.moves({ square, verbose: true }); }
  else resetSelection();
  renderBoard();
}
function displayGame() {
  if (review === null) return game;
  return replay(coordinates().slice(0, review));
}
function renderBoard(last) {
  const board = $('#board'), shown = displayGame(); board.replaceChildren();
  const files = flipped ? 'hgfedcba' : 'abcdefgh', ranks = flipped ? '12345678' : '87654321';
  const previous = review === null ? coordinates().at(-1) : coordinates()[review - 1];
  for (let r = 0; r < 8; r++) for (let c = 0; c < 8; c++) {
    const square = files[c] + ranks[r], piece = shown.get(square), b = document.createElement('button');
    b.className = `square ${(r+c)%2 ? 'dark' : 'light'}`;
    b.setAttribute('role', 'gridcell'); b.setAttribute('aria-label', `${square} ${piece ? (piece.color === 'w' ? '白' : '黑') + piece.type : ''}`);
    if (previous && (previous.slice(0,2) === square || previous.slice(2,4) === square)) b.classList.add('last');
    if (review === null && selected === square) b.classList.add('selected');
    if (review === null && legal.some(m => m.to === square)) b.classList.add(piece ? 'capture' : 'target');
    if (piece) { const p = document.createElement('span'); p.className = `piece ${piece.color}`; p.textContent = glyph[piece.color][piece.type]; b.append(p); }
    if (!c) { const x = document.createElement('span'); x.className = 'coordinate rank'; x.textContent = ranks[r]; b.append(x); }
    if (r === 7) { const x = document.createElement('span'); x.className = 'coordinate file'; x.textContent = files[c]; b.append(x); }
    b.dataset.square = square; b.onclick = () => squareClick(square); board.append(b);
  }
  if (last && motion && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
    const from = board.querySelector(`[data-square="${last.slice(0,2)}"]`);
    const to = board.querySelector(`[data-square="${last.slice(2,4)}"] .piece`);
    if (from && to) {
      const a = from.getBoundingClientRect(), b = to.getBoundingClientRect();
      to.animate([{ transform: `translate(${a.left + a.width/2 - b.left - b.width/2}px,${a.top + a.height/2 - b.top - b.height/2}px) scale(1.08)` },
        { transform: 'translate(0,0) scale(1)' }], { duration: 210, easing: 'cubic-bezier(.2,.75,.25,1)' });
    }
  }
}
function resultText() {
  if (ended) return ended;
  if (state?.status === 'finished' && state.reason) {
    const [kind, side] = state.reason.split(':'); const color = side === 'white' ? '白方' : '黑方';
    return ({ mate: `${color}被将死`, resign: `${color}认输`, timeout: `${color}超时`, agreement: '双方同意和棋', stalemate: '逼和', repetition: '三次重复局面', material: '子力不足和棋', fifty: '五十回合和棋' })[kind] || '对局结束';
  }
  if (game.isCheckmate()) return `${game.turn() === 'w' ? '黑方' : '白方'}将死获胜`;
  if (game.isStalemate()) return '逼和';
  if (game.isThreefoldRepetition()) return '三次重复局面 · 和棋';
  if (game.isInsufficientMaterial()) return '子力不足 · 和棋';
  if (game.isDraw()) return '和棋';
  return '';
}
function renderStatus() {
  const result = resultText();
  $('#game-title').textContent = review !== null ? '复盘中' : result ? '对局结束' : '对局进行中';
  $('#game-status').textContent = review !== null ? `回看第 ${review} 步` : result || (isNetwork() && !connection ? '连接中断，正在重连…' :
    isNetwork() && state?.status === 'waiting' ? '等待另一位玩家加入' :
    isNetwork() && seat !== 'spectator' && state?.online && !state.online[seat === 'white' ? 'black' : 'white'] ? '对手暂时离线，等待重连' :
    worker ? '电脑正在思考…' : `${game.turn() === 'w' ? '白方' : '黑方'}行棋${game.isCheck() ? ' · 将军' : ''}`);
  const top = flipped ? 'w' : 'b', bottom = flipped ? 'b' : 'w';
  for (const [pos, color] of [['top', top], ['bottom', bottom]]) {
    const isHuman = mode === 'ai' ? color === human : isNetwork() ? color === (seat === 'white' ? 'w' : seat === 'black' ? 'b' : '') : false;
    const label = mode === 'ai' ? (isHuman ? '你' : '电脑') : isNetwork() && isHuman ? '你' : (color === 'w' ? '白方' : '黑方');
    $(`#${pos}-name`).textContent = label + (mode === 'ai' || isHuman ? ` · ${color === 'w' ? '白方' : '黑方'}` : '');
    $(`#${pos}-avatar`).textContent = glyph[color].p;
    $(`#${pos}-status`).textContent = result ? '对局结束' : game.turn() === color ? '行棋中' : '等待走棋';
  }
  const done = !!result || (isNetwork() && state?.status !== 'playing');
  $('#undo').disabled = isNetwork() || !game.history().length || review !== null;
  $('#draw').disabled = done || review !== null || (isNetwork() && seat === 'spectator') || mode === 'ai';
  $('#resign').disabled = done || review !== null || (isNetwork() && seat === 'spectator');
  $('#draw-request').classList.toggle('hidden', !(isNetwork() && state?.drawOffer && state.drawOffer !== seat && seat !== 'spectator'));
  updateClocks();
}
function updateClocks() {
  const now = Date.now() + serverOffset;
  for (const [pos, color] of [['top', flipped ? 'b' : 'w'], ['bottom', flipped ? 'w' : 'b']]) {
    const el = $(`#${pos}-clock`), side = color === 'w' ? 'white' : 'black';
    el.classList.toggle('active', !!(isNetwork() && state?.status === 'playing' && game.turn() === color));
    if (!isNetwork() || !state?.remaining) { el.textContent = ''; continue; }
    let ms = state.remaining[side];
    if (state.status === 'playing' && state.turnStarted !== null && game.turn() === color) ms -= now - state.turnStarted;
    const sec = Math.ceil(Math.max(0, ms)/1000); el.textContent = `${String(Math.floor(sec/60)).padStart(2,'0')}:${String(sec%60).padStart(2,'0')}`;
  }
}
setInterval(() => { if (active && isNetwork()) updateClocks(); }, 250);
function renderMoves() {
  const moves = game.history(), list = $('#move-list'); list.replaceChildren(); $('#move-count').textContent = `${moves.length} 步`;
  if (!moves.length) { const p = document.createElement('p'); p.className = 'subtle'; p.textContent = '走棋记录将在这里显示。'; list.append(p); }
  for (let i = 0; i < moves.length; i += 2) {
    const row = document.createElement('div'); row.className = 'move-row';
    const n = document.createElement('span'); n.className = 'move-number'; n.textContent = `${i/2+1}.`; row.append(n);
    for (let j = i; j < Math.min(i+2,moves.length); j++) {
      const b = document.createElement('button'); b.textContent = moves[j]; b.classList.toggle('current', review === j+1);
      b.onclick = () => { review = j+1; resetSelection(); render(); }; row.append(b);
    }
    list.append(row);
  }
  list.scrollTop = list.scrollHeight;
  $('#review-controls').classList.toggle('hidden', review === null);
}
function render(last) { if (!active) return; renderBoard(last); renderStatus(); renderMoves(); }
$('#flip').onclick = () => { flipped = !flipped; render(); };
$('#review-prev').onclick = () => { review = Math.max(0, (review ?? game.history().length)-1); render(); };
$('#review-next').onclick = () => { review = Math.min(game.history().length, (review ?? 0)+1); render(); };
$('#review-live').onclick = () => { review = null; render(); };
$('#undo').onclick = () => {
  if (isNetwork()) return; stopAI(); ended = ''; localOffer = ''; review = null; resetSelection();
  game.undo(); if (mode === 'ai' && game.turn() !== human && game.history().length) game.undo();
  render(); scheduleAI();
};
$('#draw').onclick = () => {
  if (isNetwork()) { if (send({ type:'draw-offer' })) render(); }
  else if (confirm('双方同意和棋吗？')) { ended = '双方同意和棋'; render(); }
};
$('#accept-draw').onclick = () => { if (send({ type:'draw-accept' })) render(); };
$('#decline-draw').onclick = () => { if (send({ type:'draw-decline' })) render(); };
$('#resign').onclick = () => {
  if (!confirm('确定认输？')) return;
  if (isNetwork()) { if (send({ type:'resign' })) render(); }
  else { stopAI(); const side = mode === 'ai' ? human : game.turn(); ended = `${side === 'w' ? '白方' : '黑方'}认输`; render(); }
};
$('#copy-button').onclick = async () => {
  const url = new URL('/', serverOrigin() || location.origin); url.searchParams.set('room', room); url.searchParams.set('mode', mode);
  try { await navigator.clipboard.writeText(url.href); toast('邀请链接已复制'); } catch { toast(`房间码：${room}`); }
};
$('#leave').onclick = () => {
  if (isNetwork() && state?.status === 'playing' && seat !== 'spectator' && !confirm('离开棋室？你可以使用此浏览器重新加入。')) return;
  active = false; generation++; stopAI(); clearTimeout(retry); socket?.close(); socket = null; state = null;
  $('#game').classList.add('hidden'); $('#lobby').classList.remove('hidden');
  history.replaceState({}, '', location.pathname);
};
const params = new URL(location.href).searchParams, invited = (params.get('room') || '').toUpperCase();
if (validRoom(invited)) { chooseMode(params.get('mode') === 'lan' ? 'lan' : 'cloud'); $('#room-input').value = invited; }
if (import.meta.env.PROD && 'serviceWorker' in navigator && window.isSecureContext) {
  window.addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => {}));
}
