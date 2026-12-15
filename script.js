const pieces = [
  ['♜','♞','♝','♛','♚','♝','♞','♜'],
  ['♟','♟','♟','♟','','♟','♟','♟'],
  ['','','','','♟','','',''],
  ['','','','♘','','','',''],
  ['','','','','','','',''],
  ['','','','','','','',''],
  ['♙','♙','♙','♙','♙','♙','♙','♙'],
  ['♖','♘','♗','♕','♔','♗','♘','♖']
];
const board = document.querySelector('#board');
pieces.forEach((row, y) => row.forEach((piece, x) => {
  const square = document.createElement('div');
  square.className = `square ${(x + y) % 2 ? 'dark' : 'light'}`;
  if (piece) {
    const mark = document.createElement('span');
    mark.className = y < 2 ? 'piece-black' : 'piece-white';
    mark.textContent = piece;
    square.append(mark);
  }
  board.append(square);
}));
document.querySelector('#year').textContent = new Date().getFullYear();
