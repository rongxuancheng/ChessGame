import { Chess } from "chess.js";
import "./style.css";

const $ = (selector) => document.querySelector(selector);
const lobby = $("#lobby");
const gameView = $("#game");
const boardElement = $("#board");
const alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
const chess = new Chess();
const glyphs = { w: { k: "♔", q: "♕", r: "♖", b: "♗", n: "♘", p: "♙" }, b: { k: "♚", q: "♛", r: "♜", b: "♝", n: "♞", p: "♟" } };
let room = "";
let seat = "spectator";
let socket;
let selected = "";
let legal = [];
let flipped = false;
let boardRotationAnimating = false;
let online = false;
let retryTimer;
let toastTimer;

function roomFromUrl() { return new URL(location.href).searchParams.get("room")?.toUpperCase() ?? ""; }
function makeRoom() { return Array.from({ length: 6 }, () => alphabet[Math.floor(Math.random() * alphabet.length)]).join(""); }
function savedToken() { return localStorage.getItem(`chess-room:${room}`) ?? ""; }
function setToken(token) { if (token) localStorage.setItem(`chess-room:${room}`, token); }
function showToast(message) {
  const toast = $("#toast"); toast.textContent = message; toast.classList.add("visible");
  clearTimeout(toastTimer); toastTimer = setTimeout(() => toast.classList.remove("visible"), 2400);
}
function setLobbyError(message) { $("#lobby-error").textContent = message; }
function connect(roomCode, displayName) {
  room = roomCode.toUpperCase();
  if (!/^[A-HJ-NP-Z2-9]{6}$/.test(room)) { setLobbyError("请输入有效的 6 位房间码。"); return; }
  sessionStorage.setItem("chess-name", displayName.trim() || "玩家");
  history.replaceState({}, "", `/?room=${room}`);
  lobby.classList.add("hidden"); gameView.classList.remove("hidden");
  $("#room-code").textContent = room;
  $("#self-name").textContent = sessionStorage.getItem("chess-name");
  $("#invite-note").textContent = `邀请链接已准备好 · ${room}`;
  renderBoard();
  const scheme = location.protocol === "https:" ? "wss:" : "ws:";
  const query = new URLSearchParams({ room });
  const token = savedToken(); if (token) query.set("token", token);
  socket = new WebSocket(`${scheme}//${location.host}/ws?${query}`);
  socket.addEventListener("open", () => { online = true; $("#game-status").textContent = "已连接，等待对手"; });
  socket.addEventListener("message", (event) => onServerMessage(JSON.parse(event.data)));
  socket.addEventListener("close", () => {
    online = false;
    if (!gameView.classList.contains("hidden")) {
      $("#game-status").textContent = "连接中断，正在重连…";
      clearTimeout(retryTimer); retryTimer = setTimeout(() => connect(room, sessionStorage.getItem("chess-name") || "玩家"), 1600);
    }
  });
  socket.addEventListener("error", () => { $("#game-status").textContent = "连接失败，正在重试…"; });
}
function onServerMessage(message) {
  if (message.type === "welcome") {
    seat = message.seat;
    setToken(message.token);
    $("#self-name").textContent = `${sessionStorage.getItem("chess-name")} · ${seat === "white" ? "白方" : seat === "black" ? "黑方" : "观战"}`;
    if (seat === "spectator") showToast("房间已满，你以观战身份加入。");
    onState(message.state);
  } else if (message.type === "state") onState(message.state);
  else if (message.type === "presence") {
    if (message.seat !== seat) $("#opponent-state").textContent = message.connected ? "在线" : "暂时离线，等待重连";
  } else if (message.type === "error") showToast(message.message);
}
function onState(state) {
  try { chess.load(state.fen); } catch { showToast("收到无法识别的棋局状态。"); return; }
  selected = ""; legal = [];
  const opponentSeat = seat === "white" ? "black" : "white";
  const opponentJoined = Boolean(state.players?.[opponentSeat]);
  $("#opponent-name").textContent = opponentJoined ? (opponentSeat === "white" ? "白方玩家" : "黑方玩家") : "等待对手";
  $("#opponent-state").textContent = opponentJoined ? "已加入棋室" : "分享房间码邀请对手";
  const myTurn = (chess.turn() === "w" && seat === "white") || (chess.turn() === "b" && seat === "black");
  $("#game-status").textContent = state.status === "finished" ? (chess.isCheckmate() ? "将死 · 对局结束" : "对局结束") : opponentJoined ? (myTurn ? "轮到你走棋" : "等待对方走棋") : "等待对手加入";
  $("#turn-status").textContent = chess.turn() === "w" ? "白方行棋" : "黑方行棋";
  $("#self-state").textContent = seat === "spectator" ? "观战中" : myTurn ? "轮到你" : "等待对手";
  $("#self-turn").classList.toggle("active", myTurn && opponentJoined);
  $("#opponent-turn").classList.toggle("active", !myTurn && opponentJoined);
  $("#status-indicator").classList.toggle("live", online);
  renderBoard(); renderMoves(state.moves ?? []);
}
function renderBoard(force = false) {
  if (boardRotationAnimating && !force) return;
  boardElement.replaceChildren();
  const ranks = flipped ? [1, 2, 3, 4, 5, 6, 7, 8] : [8, 7, 6, 5, 4, 3, 2, 1];
  const files = flipped ? "hgfedcba" : "abcdefgh";
  const board = chess.board();
  for (let displayRow = 0; displayRow < 8; displayRow++) for (let displayColumn = 0; displayColumn < 8; displayColumn++) {
    const rank = ranks[displayRow], file = files[displayColumn], square = `${file}${rank}`;
    const rowIndex = 8 - rank, colIndex = file.charCodeAt(0) - 97;
    const piece = board[rowIndex][colIndex];
    const button = document.createElement("button");
    button.className = `square ${(displayRow + displayColumn) % 2 ? "dark" : "light"}`;
    button.setAttribute("role", "gridcell"); button.setAttribute("aria-label", `${square}${piece ? ` ${piece.color === "w" ? "白" : "黑"}${piece.type}` : ""}`);
    if (selected === square) button.classList.add("selected");
    if (legal.some((move) => move.to === square)) button.classList.add(piece ? "capture-target" : "move-target");
    if (piece) { const span = document.createElement("span"); span.className = `piece ${piece.color === "w" ? "white-piece" : "black-piece"}`; span.textContent = glyphs[piece.color][piece.type]; button.append(span); }
    if (displayColumn === 0) { const label = document.createElement("span"); label.className = "coordinate rank"; label.textContent = rank; button.append(label); }
    if (displayRow === 7) { const label = document.createElement("span"); label.className = "coordinate file"; label.textContent = file; button.append(label); }
    button.addEventListener("click", () => onSquareClick(square)); boardElement.append(button);
  }
}
function onSquareClick(square) {
  if (!online || !socket || socket.readyState !== WebSocket.OPEN || seat === "spectator") return;
  const expected = seat === "white" ? "w" : "b";
  if (chess.turn() !== expected) return;
  const chosen = legal.find((move) => move.to === square);
  if (selected && chosen) {
    const promotions = legal.filter((move) => move.from === selected && move.to === square && move.promotion);
    let promotion;
    if (promotions.length) { const choice = (prompt("升变棋子：输入 q（后）、r（车）、b（象）或 n（马）", "q") || "q").toLowerCase(); promotion = ["q", "r", "b", "n"].includes(choice) ? choice : "q"; }
    socket.send(JSON.stringify({ type: "move", from: selected, to: square, ...(promotion ? { promotion } : {}) }));
    selected = ""; legal = []; renderBoard(); return;
  }
  const piece = chess.get(square);
  if (piece?.color === expected) { selected = square; legal = chess.moves({ square, verbose: true }); }
  else { selected = ""; legal = []; }
  renderBoard();
}
function renderMoves(moves) {
  const container = $("#move-list");
  $("#move-count").textContent = `${moves.length} 步`;
  if (!moves.length) { container.innerHTML = '<div class="empty-moves">棋局开始后，走棋记录会显示在这里。</div>'; return; }
  container.replaceChildren();
  for (let i = 0; i < moves.length; i += 2) {
    const row = document.createElement("div"); row.className = "move-row";
    const number = document.createElement("span"); number.className = "move-number"; number.textContent = `${Math.floor(i / 2) + 1}.`;
    const white = document.createElement("span"); white.textContent = moves[i].slice(0, 4);
    const black = document.createElement("span"); black.textContent = moves[i + 1]?.slice(0, 4) ?? "";
    row.append(number, white, black); container.append(row);
  }
  container.scrollTop = container.scrollHeight;
}

document.querySelectorAll(".tab").forEach((tab) => tab.addEventListener("click", () => {
  document.querySelectorAll(".tab").forEach((item) => item.classList.toggle("active", item === tab));
  $("#create-pane").classList.toggle("hidden", tab.dataset.tab !== "create");
  $("#join-pane").classList.toggle("hidden", tab.dataset.tab !== "join");
}));
$("#create-button").addEventListener("click", () => { setLobbyError(""); connect(makeRoom(), $("#create-name").value); });
$("#join-button").addEventListener("click", () => { setLobbyError(""); connect($("#room-input").value.trim(), $("#join-name").value); });
$("#room-input").addEventListener("input", (event) => { event.target.value = event.target.value.toUpperCase().replace(/[^A-HJ-NP-Z2-9]/g, ""); });
$("#copy-button").addEventListener("click", async () => {
  const url = `${location.origin}/?room=${room}`;
  try { await navigator.clipboard.writeText(url); showToast("邀请链接已复制。"); } catch { showToast(`房间码：${room}`); }
});
$("#flip-button").addEventListener("click", () => {
  if (boardRotationAnimating) return;
  flipped = !flipped;
  if (matchMedia("(prefers-reduced-motion: reduce)").matches) { renderBoard(); return; }
  boardRotationAnimating = true;
  boardElement.classList.add("is-rotating");
});
boardElement.addEventListener("animationend", (event) => {
  if (event.animationName !== "board-rotate") return;
  renderBoard(true);
  boardRotationAnimating = false;
  boardElement.classList.remove("is-rotating");
});
$("#leave-button").addEventListener("click", () => { clearTimeout(retryTimer); socket?.close(); gameView.classList.add("hidden"); lobby.classList.remove("hidden"); history.replaceState({}, "", "/"); });
const invitedRoom = roomFromUrl();
if (invitedRoom) { $("[data-tab=join]").click(); $("#room-input").value = invitedRoom; }
