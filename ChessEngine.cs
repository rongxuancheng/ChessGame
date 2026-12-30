namespace ChessGame;

internal enum Side
{
    White,
    Black
}

internal enum PieceType
{
    None,
    Pawn,
    Knight,
    Bishop,
    Rook,
    Queen,
    King
}

internal readonly record struct Piece(Side Side, PieceType Type)
{
    public bool IsEmpty => Type == PieceType.None;
}

internal readonly record struct Square(int Row, int Column)
{
    public bool IsOnBoard => Row is >= 0 and < 8 && Column is >= 0 and < 8;

    public static Square Parse(string algebraic)
    {
        int file = char.ToLowerInvariant(algebraic[0]) - 'a';
        int rank = algebraic[1] - '1';
        return new Square(7 - rank, file);
    }

    public override string ToString() => $"{(char)('a' + Column)}{8 - Row}";
}

internal readonly record struct ChessMove(Square From, Square To, PieceType Promotion = PieceType.None)
{
    public override string ToString() => $"{From}–{To}";
}

internal enum GameResult
{
    Ongoing,
    WhiteWinsByCheckmate,
    BlackWinsByCheckmate,
    Stalemate,
    DrawByRepetition,
    DrawByFiftyMoveRule,
    DrawByInsufficientMaterial
}

internal sealed class ChessEngine
{
    private readonly Piece[,] _board = new Piece[8, 8];
    private readonly Stack<PositionSnapshot> _undo = new();
    private readonly List<string> _positionHistory = [];
    private Square? _enPassantTarget;
    private bool _whiteKingSide = true;
    private bool _whiteQueenSide = true;
    private bool _blackKingSide = true;
    private bool _blackQueenSide = true;

    public Side SideToMove { get; private set; } = Side.White;
    public int HalfmoveClock { get; private set; }
    public IReadOnlyList<string> PositionHistory => _positionHistory;
    public int UndoCount => _undo.Count;

    public ChessEngine() => Reset();

    public Piece GetPiece(Square square) => _board[square.Row, square.Column];

    public void Reset()
    {
        Array.Clear(_board);
        _undo.Clear();
        _positionHistory.Clear();
        _enPassantTarget = null;
        _whiteKingSide = _whiteQueenSide = _blackKingSide = _blackQueenSide = true;
        SideToMove = Side.White;
        HalfmoveClock = 0;

        PieceType[] backRank =
        [
            PieceType.Rook, PieceType.Knight, PieceType.Bishop, PieceType.Queen,
            PieceType.King, PieceType.Bishop, PieceType.Knight, PieceType.Rook
        ];

        for (int column = 0; column < 8; column++)
        {
            _board[0, column] = new Piece(Side.Black, backRank[column]);
            _board[1, column] = new Piece(Side.Black, PieceType.Pawn);
            _board[6, column] = new Piece(Side.White, PieceType.Pawn);
            _board[7, column] = new Piece(Side.White, backRank[column]);
        }

        _positionHistory.Add(CreatePositionKey());
    }

    public List<ChessMove> GetLegalMoves(Square? from = null)
    {
        List<ChessMove> legalMoves = [];
        for (int row = 0; row < 8; row++)
        {
            for (int column = 0; column < 8; column++)
            {
                Square start = new(row, column);
                Piece piece = _board[row, column];
                if (piece.IsEmpty || piece.Side != SideToMove || (from.HasValue && from.Value != start))
                    continue;

                foreach (ChessMove move in GetPseudoLegalMoves(start, piece))
                {
                    PositionSnapshot before = CaptureSnapshot();
                    ApplyMove(move);
                    bool leavesKingInCheck = IsInCheck(piece.Side);
                    RestoreSnapshot(before);
                    if (!leavesKingInCheck)
                        legalMoves.Add(move);
                }
            }
        }
        return legalMoves;
    }

    public bool IsInCheck(Side side)
    {
        Square? king = FindKing(side);
        return king.HasValue && IsSquareAttacked(king.Value, Opposite(side));
    }

    public bool IsCheckmate()
        => IsInCheck(SideToMove) && GetLegalMoves().Count == 0;

    public GameResult GetResult()
    {
        List<ChessMove> moves = GetLegalMoves();
        if (moves.Count == 0)
            return IsInCheck(SideToMove)
                ? SideToMove == Side.White ? GameResult.BlackWinsByCheckmate : GameResult.WhiteWinsByCheckmate
                : GameResult.Stalemate;
        if (IsInsufficientMaterial())
            return GameResult.DrawByInsufficientMaterial;
        if (HalfmoveClock >= 100)
            return GameResult.DrawByFiftyMoveRule;
        if (_positionHistory.Count(key => key == _positionHistory[^1]) >= 3)
            return GameResult.DrawByRepetition;
        return GameResult.Ongoing;
    }

    public void Play(ChessMove move)
    {
        if (!GetLegalMoves(move.From).Contains(move))
            throw new InvalidOperationException("这是不合法的走法。");
        _undo.Push(CaptureSnapshot());
        ApplyMove(move);
        _positionHistory.Add(CreatePositionKey());
    }

    public bool Undo()
    {
        if (_undo.Count == 0)
            return false;
        RestoreSnapshot(_undo.Pop());
        _positionHistory.RemoveAt(_positionHistory.Count - 1);
        return true;
    }

    public string GetMoveNotation(ChessMove move)
    {
        Piece piece = GetPiece(move.From);
        string symbol = piece.Type switch
        {
            PieceType.Knight => "N",
            PieceType.Bishop => "B",
            PieceType.Rook => "R",
            PieceType.Queen => "Q",
            PieceType.King => "K",
            _ => ""
        };
        if (piece.Type == PieceType.King && Math.Abs(move.To.Column - move.From.Column) == 2)
            return move.To.Column > move.From.Column ? "O-O" : "O-O-O";
        bool capture = !_board[move.To.Row, move.To.Column].IsEmpty ||
                       (piece.Type == PieceType.Pawn && move.From.Column != move.To.Column);
        string pawnPrefix = piece.Type == PieceType.Pawn && capture ? ((char)('a' + move.From.Column)).ToString() : "";
        string promotion = move.Promotion == PieceType.None ? "" : $"={PieceLetter(move.Promotion)}";
        string disambiguation = "";
        if (piece.Type != PieceType.Pawn)
        {
            List<ChessMove> alternatives = GetLegalMoves().Where(m => m.To == move.To && m.From != move.From &&
                GetPiece(m.From) == piece).ToList();
            if (alternatives.Count > 0)
            {
                bool sameFile = alternatives.Any(m => m.From.Column == move.From.Column);
                bool sameRank = alternatives.Any(m => m.From.Row == move.From.Row);
                disambiguation = !sameFile ? ((char)('a' + move.From.Column)).ToString()
                    : !sameRank ? (8 - move.From.Row).ToString() : move.From.ToString();
            }
        }
        return $"{symbol}{disambiguation}{pawnPrefix}{(capture ? "x" : "")}{move.To}{promotion}";
    }

    private static string PieceLetter(PieceType type) => type switch
    {
        PieceType.Knight => "N",
        PieceType.Bishop => "B",
        PieceType.Rook => "R",
        PieceType.Queen => "Q",
        PieceType.King => "K",
        _ => ""
    };

    private List<ChessMove> GetPseudoLegalMoves(Square from, Piece piece)
    {
        List<ChessMove> moves = [];
        switch (piece.Type)
        {
            case PieceType.Pawn:
                AddPawnMoves(moves, from, piece.Side);
                break;
            case PieceType.Knight:
                foreach ((int dr, int dc) in new[] { (-2, -1), (-2, 1), (-1, -2), (-1, 2), (1, -2), (1, 2), (2, -1), (2, 1) })
                    AddIfAvailable(moves, from, new Square(from.Row + dr, from.Column + dc), piece.Side);
                break;
            case PieceType.Bishop:
                AddSlidingMoves(moves, from, piece.Side, [(-1, -1), (-1, 1), (1, -1), (1, 1)]);
                break;
            case PieceType.Rook:
                AddSlidingMoves(moves, from, piece.Side, [(-1, 0), (1, 0), (0, -1), (0, 1)]);
                break;
            case PieceType.Queen:
                AddSlidingMoves(moves, from, piece.Side, [(-1, -1), (-1, 1), (1, -1), (1, 1), (-1, 0), (1, 0), (0, -1), (0, 1)]);
                break;
            case PieceType.King:
                for (int dr = -1; dr <= 1; dr++)
                    for (int dc = -1; dc <= 1; dc++)
                        if (dr != 0 || dc != 0)
                            AddIfAvailable(moves, from, new Square(from.Row + dr, from.Column + dc), piece.Side);
                AddCastlingMoves(moves, from, piece.Side);
                break;
        }
        return moves;
    }

    private void AddPawnMoves(List<ChessMove> moves, Square from, Side side)
    {
        int direction = side == Side.White ? -1 : 1;
        int startRow = side == Side.White ? 6 : 1;
        int promotionRow = side == Side.White ? 0 : 7;
        Square one = new(from.Row + direction, from.Column);
        if (one.IsOnBoard && _board[one.Row, one.Column].IsEmpty)
        {
            AddPawnMoveOrPromotion(moves, from, one, promotionRow);
            Square two = new(from.Row + 2 * direction, from.Column);
            if (from.Row == startRow && _board[two.Row, two.Column].IsEmpty)
                moves.Add(new ChessMove(from, two));
        }

        for (int dc = -1; dc <= 1; dc += 2)
        {
            Square target = new(from.Row + direction, from.Column + dc);
            if (!target.IsOnBoard)
                continue;
            Piece victim = _board[target.Row, target.Column];
            if (!victim.IsEmpty && victim.Side != side && victim.Type != PieceType.King)
                AddPawnMoveOrPromotion(moves, from, target, promotionRow);
            else if (_enPassantTarget == target)
                moves.Add(new ChessMove(from, target));
        }
    }

    private static void AddPawnMoveOrPromotion(List<ChessMove> moves, Square from, Square to, int promotionRow)
    {
        if (to.Row != promotionRow)
        {
            moves.Add(new ChessMove(from, to));
            return;
        }
        moves.AddRange(new[] { PieceType.Queen, PieceType.Rook, PieceType.Bishop, PieceType.Knight }
            .Select(type => new ChessMove(from, to, type)));
    }

    private void AddSlidingMoves(List<ChessMove> moves, Square from, Side side, (int Row, int Column)[] directions)
    {
        foreach ((int dr, int dc) in directions)
        {
            Square target = new(from.Row + dr, from.Column + dc);
            while (target.IsOnBoard)
            {
                Piece targetPiece = _board[target.Row, target.Column];
                if (targetPiece.IsEmpty)
                    moves.Add(new ChessMove(from, target));
                else
                {
                    if (targetPiece.Side != side && targetPiece.Type != PieceType.King)
                        moves.Add(new ChessMove(from, target));
                    break;
                }
                target = new Square(target.Row + dr, target.Column + dc);
            }
        }
    }

    private void AddIfAvailable(List<ChessMove> moves, Square from, Square to, Side side)
    {
        if (!to.IsOnBoard)
            return;
        Piece target = _board[to.Row, to.Column];
        if (target.IsEmpty || (target.Side != side && target.Type != PieceType.King))
            moves.Add(new ChessMove(from, to));
    }

    private void AddCastlingMoves(List<ChessMove> moves, Square from, Side side)
    {
        int homeRow = side == Side.White ? 7 : 0;
        if (from != new Square(homeRow, 4) || IsInCheck(side))
            return;

        bool kingSide = side == Side.White ? _whiteKingSide : _blackKingSide;
        bool queenSide = side == Side.White ? _whiteQueenSide : _blackQueenSide;
        Side opponent = Opposite(side);
        if (kingSide && _board[homeRow, 7] == new Piece(side, PieceType.Rook) &&
            _board[homeRow, 5].IsEmpty && _board[homeRow, 6].IsEmpty &&
            !IsSquareAttacked(new Square(homeRow, 5), opponent) && !IsSquareAttacked(new Square(homeRow, 6), opponent))
            moves.Add(new ChessMove(from, new Square(homeRow, 6)));
        if (queenSide && _board[homeRow, 0] == new Piece(side, PieceType.Rook) &&
            _board[homeRow, 1].IsEmpty && _board[homeRow, 2].IsEmpty && _board[homeRow, 3].IsEmpty &&
            !IsSquareAttacked(new Square(homeRow, 3), opponent) && !IsSquareAttacked(new Square(homeRow, 2), opponent))
            moves.Add(new ChessMove(from, new Square(homeRow, 2)));
    }

    private void ApplyMove(ChessMove move)
    {
        Piece movingPiece = _board[move.From.Row, move.From.Column];
        Piece capturedPiece = _board[move.To.Row, move.To.Column];
        bool isEnPassant = movingPiece.Type == PieceType.Pawn && move.From.Column != move.To.Column && capturedPiece.IsEmpty;
        if (isEnPassant)
        {
            int capturedRow = move.To.Row + (movingPiece.Side == Side.White ? 1 : -1);
            capturedPiece = _board[capturedRow, move.To.Column];
            _board[capturedRow, move.To.Column] = default;
        }

        if (movingPiece.Type == PieceType.King)
        {
            if (movingPiece.Side == Side.White)
                _whiteKingSide = _whiteQueenSide = false;
            else
                _blackKingSide = _blackQueenSide = false;

            if (Math.Abs(move.To.Column - move.From.Column) == 2)
            {
                bool kingSide = move.To.Column > move.From.Column;
                int rookFrom = kingSide ? 7 : 0;
                int rookTo = kingSide ? 5 : 3;
                _board[move.From.Row, rookTo] = _board[move.From.Row, rookFrom];
                _board[move.From.Row, rookFrom] = default;
            }
        }

        UpdateCastlingRightsForRookMove(movingPiece, move.From);
        if (!capturedPiece.IsEmpty)
            UpdateCastlingRightsForRookCapture(capturedPiece, move.To);

        _board[move.From.Row, move.From.Column] = default;
        _board[move.To.Row, move.To.Column] = move.Promotion == PieceType.None
            ? movingPiece
            : new Piece(movingPiece.Side, move.Promotion);

        _enPassantTarget = movingPiece.Type == PieceType.Pawn && Math.Abs(move.To.Row - move.From.Row) == 2
            ? new Square((move.From.Row + move.To.Row) / 2, move.From.Column)
            : null;
        HalfmoveClock = movingPiece.Type == PieceType.Pawn || !capturedPiece.IsEmpty ? 0 : HalfmoveClock + 1;
        SideToMove = Opposite(SideToMove);
    }

    private void UpdateCastlingRightsForRookMove(Piece piece, Square from)
    {
        if (piece.Type != PieceType.Rook)
            return;
        if (from == new Square(7, 0)) _whiteQueenSide = false;
        if (from == new Square(7, 7)) _whiteKingSide = false;
        if (from == new Square(0, 0)) _blackQueenSide = false;
        if (from == new Square(0, 7)) _blackKingSide = false;
    }

    private void UpdateCastlingRightsForRookCapture(Piece piece, Square square)
    {
        if (piece.Type != PieceType.Rook)
            return;
        if (square == new Square(7, 0)) _whiteQueenSide = false;
        if (square == new Square(7, 7)) _whiteKingSide = false;
        if (square == new Square(0, 0)) _blackQueenSide = false;
        if (square == new Square(0, 7)) _blackKingSide = false;
    }

    private bool IsSquareAttacked(Square square, Side bySide)
    {
        int pawnSourceRow = square.Row + (bySide == Side.White ? 1 : -1);
        foreach (int dc in new[] { -1, 1 })
        {
            int column = square.Column + dc;
            if (pawnSourceRow is >= 0 and < 8 && column is >= 0 and < 8 &&
                _board[pawnSourceRow, column] == new Piece(bySide, PieceType.Pawn))
                return true;
        }

        foreach ((int dr, int dc) in new[] { (-2, -1), (-2, 1), (-1, -2), (-1, 2), (1, -2), (1, 2), (2, -1), (2, 1) })
        {
            int row = square.Row + dr;
            int column = square.Column + dc;
            if (row is >= 0 and < 8 && column is >= 0 and < 8 &&
                _board[row, column] == new Piece(bySide, PieceType.Knight))
                return true;
        }

        for (int dr = -1; dr <= 1; dr++)
        {
            for (int dc = -1; dc <= 1; dc++)
            {
                if (dr == 0 && dc == 0)
                    continue;
                int row = square.Row + dr;
                int column = square.Column + dc;
                if (row is >= 0 and < 8 && column is >= 0 and < 8 &&
                    _board[row, column] == new Piece(bySide, PieceType.King))
                    return true;
            }
        }

        foreach ((int dr, int dc, bool diagonal) in new[]
        {
            (-1, -1, true), (-1, 1, true), (1, -1, true), (1, 1, true),
            (-1, 0, false), (1, 0, false), (0, -1, false), (0, 1, false)
        })
        {
            int row = square.Row + dr;
            int column = square.Column + dc;
            while (row is >= 0 and < 8 && column is >= 0 and < 8)
            {
                Piece piece = _board[row, column];
                if (!piece.IsEmpty)
                {
                    if (piece.Side == bySide &&
                        (piece.Type == PieceType.Queen ||
                         (diagonal && piece.Type == PieceType.Bishop) ||
                         (!diagonal && piece.Type == PieceType.Rook)))
                        return true;
                    break;
                }
                row += dr;
                column += dc;
            }
        }
        return false;
    }

    private Square? FindKing(Side side)
    {
        for (int row = 0; row < 8; row++)
            for (int column = 0; column < 8; column++)
                if (_board[row, column] == new Piece(side, PieceType.King))
                    return new Square(row, column);
        return null;
    }

    private bool IsInsufficientMaterial()
    {
        List<(Piece Piece, Square Square)> remaining = [];
        for (int row = 0; row < 8; row++)
            for (int column = 0; column < 8; column++)
            {
                Piece piece = _board[row, column];
                if (!piece.IsEmpty && piece.Type != PieceType.King)
                    remaining.Add((piece, new Square(row, column)));
            }

        if (remaining.Count == 0)
            return true;
        if (remaining.Count == 1 && remaining[0].Piece.Type is PieceType.Bishop or PieceType.Knight)
            return true;
        return remaining.All(x => x.Piece.Type == PieceType.Bishop) &&
               remaining.Select(x => (x.Square.Row + x.Square.Column) % 2).Distinct().Count() == 1;
    }

    private string CreatePositionKey()
    {
        System.Text.StringBuilder key = new(80);
        for (int row = 0; row < 8; row++)
            for (int column = 0; column < 8; column++)
            {
                Piece piece = _board[row, column];
                key.Append(piece.IsEmpty ? '.' : PieceLetterForKey(piece));
            }
        key.Append(SideToMove == Side.White ? 'w' : 'b');
        key.Append(_whiteKingSide ? 'K' : '-').Append(_whiteQueenSide ? 'Q' : '-');
        key.Append(_blackKingSide ? 'k' : '-').Append(_blackQueenSide ? 'q' : '-');
        Square? legalEnPassant = null;
        if (_enPassantTarget is Square target)
        {
            int pawnRow = target.Row + (SideToMove == Side.White ? 1 : -1);
            for (int dc = -1; dc <= 1; dc += 2)
            {
                Square from = new(pawnRow, target.Column + dc);
                if (from.IsOnBoard && GetPiece(from) == new Piece(SideToMove, PieceType.Pawn) &&
                    GetLegalMoves(from).Any(m => m.To == target))
                {
                    legalEnPassant = target;
                    break;
                }
            }
        }
        key.Append(legalEnPassant.HasValue ? legalEnPassant.Value.ToString() : "-");
        return key.ToString();
    }

    private static char PieceLetterForKey(Piece piece)
    {
        char letter = piece.Type switch
        {
            PieceType.Pawn => 'p',
            PieceType.Knight => 'n',
            PieceType.Bishop => 'b',
            PieceType.Rook => 'r',
            PieceType.Queen => 'q',
            PieceType.King => 'k',
            _ => '.'
        };
        return piece.Side == Side.White ? char.ToUpperInvariant(letter) : letter;
    }

    private PositionSnapshot CaptureSnapshot() => new(
        (Piece[,])_board.Clone(), SideToMove, HalfmoveClock, _enPassantTarget,
        _whiteKingSide, _whiteQueenSide, _blackKingSide, _blackQueenSide);

    private void RestoreSnapshot(PositionSnapshot state)
    {
        Array.Copy(state.Board, _board, state.Board.Length);
        SideToMove = state.SideToMove;
        HalfmoveClock = state.HalfmoveClock;
        _enPassantTarget = state.EnPassantTarget;
        _whiteKingSide = state.WhiteKingSide;
        _whiteQueenSide = state.WhiteQueenSide;
        _blackKingSide = state.BlackKingSide;
        _blackQueenSide = state.BlackQueenSide;
    }

    private static Side Opposite(Side side) => side == Side.White ? Side.Black : Side.White;

    private sealed record PositionSnapshot(
        Piece[,] Board,
        Side SideToMove,
        int HalfmoveClock,
        Square? EnPassantTarget,
        bool WhiteKingSide,
        bool WhiteQueenSide,
        bool BlackKingSide,
        bool BlackQueenSide);
}
