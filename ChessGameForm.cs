using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json;

namespace ChessGame;

internal sealed class ChessGameForm : Form
{
    private static readonly Color WindowColor = Color.FromArgb(24, 31, 38);
    private static readonly Color PanelColor = Color.FromArgb(34, 43, 51);
    private static readonly Color TextColor = Color.FromArgb(241, 239, 230);
    private static readonly Color MutedColor = Color.FromArgb(163, 174, 177);
    private static readonly Color LightSquare = Color.FromArgb(235, 228, 207);
    private static readonly Color DarkSquare = Color.FromArgb(104, 139, 119);
    private static readonly Color SelectedSquare = Color.FromArgb(224, 182, 83);
    private static readonly Color TargetSquare = Color.FromArgb(162, 190, 137);

    private readonly ChessEngine _engine = new();
    private readonly ChessSquareButton[,] _squares = new ChessSquareButton[8, 8];
    private readonly List<PlayedMove> _playedMoves = [];
    private readonly Label _turnLabel = new();
    private readonly Label _statusLabel = new();
    private readonly Label _sideBadge = new();
    private readonly Label _moveCountLabel = new();
    private readonly Label _titleLabel = new();
    private readonly Label _subtitleLabel = new();
    private readonly Label _historyTitleLabel = new();
    private readonly Label _whiteClockTitle = new();
    private readonly Label _blackClockTitle = new();
    private readonly Label _whiteClockLabel = new();
    private readonly Label _blackClockLabel = new();
    private readonly Label _reviewPositionLabel = new();
    private readonly Label _timeControlHint = new();
    private readonly Label _timeControlLabel = new();
    private readonly Label _footerLabel = new();
    private readonly ListBox _moveList = new();
    private readonly Button _newGameButton = new();
    private readonly Button _undoButton = new();
    private readonly Button _flipButton = new();
    private readonly Button _onlineButton = new();
    private readonly Button _sidebarToggleButton = new();
    private readonly CheckBox _autoFlipCheckBox = new();
    private readonly Button _resignButton = new();
    private readonly Button _reviewButton = new();
    private readonly Button _reviewStartButton = new();
    private readonly Button _reviewPreviousButton = new();
    private readonly Button _reviewNextButton = new();
    private readonly Button _reviewEndButton = new();
    private readonly ComboBox _languageSelector = new();
    private readonly ComboBox _timeControlSelector = new();
    private readonly TrackBar _reviewSeek = new();
    private readonly System.Windows.Forms.Timer _clockTimer = new() { Interval = 100 };
    private readonly System.Windows.Forms.Timer _captureAnimationTimer = new() { Interval = 24 };
    private readonly System.Windows.Forms.Timer _boardRotationTimer = new() { Interval = 16 };
    private readonly Stopwatch _turnClock = new();
    private readonly Stopwatch _boardRotationClock = new();
    private readonly ToolTip _toolTip = new();
    private TableLayoutPanel? _rootLayout;
    private Panel? _boardHost;
    private AspectBoard? _boardSurface;
    private TableLayoutPanel? _sidePanel;
    private Panel? _whiteClockCard;
    private Panel? _blackClockCard;
    private OnlineChessClient? _onlineClient;
    private Square? _selectedSquare;
    private HashSet<Square> _legalTargets = [];
    private ChessMove? _lastMove;
    private ChessMove? _lastOpponentMove;
    private Square? _animatedCaptureSquare;
    private Piece _animatedCapturePiece;
    private TimeSpan _captureAnimationElapsed;
    private Side? _onlineSeat;
    private string _onlineRoomCode = "";
    private int _onlineExpectedMoveCount;
    private ChessMove? _pendingOnlineMove;
    private bool _isFlipped;
    private bool _sidePanelCollapsed;
    private bool _onlineMode;
    private bool _onlineConnected;
    private bool _onlinePendingMove;
    private bool _onlineFinished;
    private bool _onlineOpponentJoined;
    private bool _onlineStateReady;
    private string? _onlineStatusNotice;
    private Side? _resignedSide;
    private Side? _timeoutWinner;
    private bool _timeoutOccurred;
    private bool _timeoutIsDraw;
    private bool _isEnglish;
    private bool _isReviewing;
    private bool _syncingReviewControls;
    private ChessEngine? _reviewEngine;
    private int _reviewPly;
    private int _incrementSeconds;
    private TimeSpan _whiteRemaining;
    private TimeSpan _blackRemaining;
    private TimeSpan _turnStartWhiteRemaining;
    private TimeSpan _turnStartBlackRemaining;
    private TimeControlPreset _activeTimeControl = new("10+0", 10, 0);

    public ChessGameForm()
    {
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1020, 740);
        Size = new Size(1240, 850);
        BackColor = WindowColor;
        ForeColor = TextColor;
        Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular, GraphicsUnit.Point);

        _autoFlipCheckBox.Checked = ChessGamePreferences.AutoFlip;
        BuildLayout();
        _clockTimer.Tick += (_, _) => TickClock();
        _captureAnimationTimer.Tick += (_, _) => TickCaptureAnimation();
        _boardRotationTimer.Tick += (_, _) => TickBoardRotationAnimation();
        FormClosed += async (_, _) =>
        {
            _clockTimer.Stop();
            _captureAnimationTimer.Stop();
            _boardRotationTimer.Stop();
            _boardRotationClock.Stop();
            _boardSurface?.EndRotationAnimation();
            _boardRotationTimer.Dispose();
            _turnClock.Stop();
            if (_onlineClient is not null)
                await _onlineClient.DisposeAsync();
        };
        _timeControlSelector.SelectedIndex = 1;
        ApplyLanguage();
        StartNewGame();
    }

    private string T(string key) => UiLocalization.Get(key, _isEnglish);

    private void ApplyLanguage()
    {
        Text = T("WindowTitle");
        _titleLabel.Text = T("Title");
        _subtitleLabel.Text = _onlineMode ? GetOnlineRoomSubtitle() : T("Subtitle");
        _timeControlLabel.Text = T("TimeControl");
        _historyTitleLabel.Text = T("History");
        _newGameButton.Text = T("NewGame");
        _undoButton.Text = T("Undo");
        _flipButton.Text = T("FlipBoard");
        _onlineButton.Text = T(_onlineMode ? "LeaveOnline" : "Online");
        _sidebarToggleButton.Text = T(_sidePanelCollapsed ? "ExpandSidebar" : "CollapseSidebar");
        _autoFlipCheckBox.Text = T("AutoFlip");
        _resignButton.Text = T("Resign");
        _reviewButton.Text = T(_isReviewing ? "ExitReview" : "Review");
        _whiteClockTitle.Text = T("White");
        _blackClockTitle.Text = T("Black");
        _footerLabel.Text = T("Hint");
        _toolTip.SetToolTip(_languageSelector, T("Language"));
        _toolTip.SetToolTip(_timeControlSelector, T("NextGame"));
        _toolTip.SetToolTip(_autoFlipCheckBox, T("AutoFlip"));
        _reviewStartButton.AccessibleName = T("ReviewStart");
        _reviewPreviousButton.AccessibleName = T("ReviewPrevious");
        _reviewNextButton.AccessibleName = T("ReviewNext");
        _reviewEndButton.AccessibleName = T("ReviewEnd");
        _toolTip.SetToolTip(_reviewStartButton, T("ReviewStart"));
        _toolTip.SetToolTip(_reviewPreviousButton, T("ReviewPrevious"));
        _toolTip.SetToolTip(_reviewNextButton, T("ReviewNext"));
        _toolTip.SetToolTip(_reviewEndButton, T("ReviewEnd"));
        UpdateTimeControlHint();
        RefreshGame();
    }

    private void UpdateTimeControlHint()
    {
        string preset = _timeControlSelector.SelectedItem is TimeControlPreset selected
            ? selected.Label
            : _activeTimeControl.Label;
        _timeControlHint.Text = $"{preset} · {T("NextGame")}";
    }

    private Panel CreateClockCard(Label title, Label clock, bool isWhite)
    {
        Panel card = new()
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(39, 48, 55),
            Margin = new Padding(isWhite ? 0 : 4, 0, isWhite ? 4 : 0, 0),
            Padding = new Padding(10, 8, 8, 6)
        };
        title.AutoSize = true;
        title.ForeColor = MutedColor;
        title.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
        title.Location = new Point(10, 7);
        clock.AutoSize = true;
        clock.ForeColor = TextColor;
        clock.Font = new Font("Consolas", 18F, FontStyle.Bold);
        clock.Location = new Point(9, 29);
        card.Controls.Add(title);
        card.Controls.Add(clock);
        if (isWhite) _whiteClockCard = card; else _blackClockCard = card;
        return card;
    }

    private static void ConfigureHeaderButton(Button button, Color backColor)
    {
        button.Width = 118;
        button.Height = 34;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = backColor;
        button.ForeColor = TextColor;
        button.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
        button.Cursor = Cursors.Hand;
        button.UseVisualStyleBackColor = false;
        button.Anchor = AnchorStyles.Top | AnchorStyles.Right;
    }

    private void LayoutHeaderActions(Control header)
    {
        int right = header.ClientSize.Width;
        _languageSelector.Location = new Point(right - _languageSelector.Width, 18);
        _autoFlipCheckBox.Location = new Point(right - _languageSelector.Width - _autoFlipCheckBox.Width - 10, 19);
        _sidebarToggleButton.Location = new Point(_autoFlipCheckBox.Left - _sidebarToggleButton.Width - 8, 18);
        _onlineButton.Location = new Point(_sidebarToggleButton.Left - _onlineButton.Width - 8, 18);
    }

    private void ToggleSidebar()
    {
        if (_rootLayout is null || _sidePanel is null || _boardHost is null)
            return;

        _sidePanelCollapsed = !_sidePanelCollapsed;
        _sidePanel.Visible = !_sidePanelCollapsed;
        _rootLayout.ColumnStyles[0].SizeType = SizeType.Percent;
        _rootLayout.ColumnStyles[0].Width = _sidePanelCollapsed ? 100 : 68;
        _rootLayout.ColumnStyles[1].SizeType = _sidePanelCollapsed ? SizeType.Absolute : SizeType.Percent;
        _rootLayout.ColumnStyles[1].Width = _sidePanelCollapsed ? 0 : 32;
        _boardHost.Padding = _sidePanelCollapsed ? Padding.Empty : new Padding(0, 0, 26, 0);
        _sidebarToggleButton.Text = T(_sidePanelCollapsed ? "ExpandSidebar" : "CollapseSidebar");
        _rootLayout.PerformLayout();
    }

    private void ConfigureReplayButton(Button button, string glyph, string key)
    {
        button.Text = glyph;
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(0);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = Color.FromArgb(48, 59, 67);
        button.ForeColor = TextColor;
        button.Font = new Font("Segoe UI Symbol", 9F, FontStyle.Bold);
        button.Cursor = Cursors.Hand;
        button.AccessibleName = T(key);
        _toolTip.SetToolTip(button, T(key));
    }

    private void BuildLayout()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            BackColor = WindowColor,
            Padding = new Padding(26, 20, 26, 20),
            ColumnCount = 2,
            RowCount = 2
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _rootLayout = root;
        Controls.Add(root);

        Panel header = new() { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 16) };
        _titleLabel.AutoSize = true;
        _titleLabel.Font = new Font("Microsoft YaHei UI", 23F, FontStyle.Bold);
        _titleLabel.ForeColor = TextColor;
        _titleLabel.Location = new Point(0, 0);
        _subtitleLabel.AutoSize = true;
        _subtitleLabel.Font = new Font("Microsoft YaHei UI", 10F);
        _subtitleLabel.ForeColor = MutedColor;
        _subtitleLabel.Location = new Point(3, 48);
        _languageSelector.DropDownStyle = ComboBoxStyle.DropDownList;
        _languageSelector.Items.AddRange(["简体中文", "English"]);
        _languageSelector.SelectedIndex = 0;
        _languageSelector.Width = 128;
        _languageSelector.Font = new Font("Microsoft YaHei UI", 9F);
        _languageSelector.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _languageSelector.SelectedIndexChanged += (_, _) =>
        {
            _isEnglish = _languageSelector.SelectedIndex == 1;
            ApplyLanguage();
        };
        ConfigureHeaderButton(_onlineButton, Color.FromArgb(190, 146, 73));
        _onlineButton.Click += (_, _) => { if (_onlineMode) LeaveOnlineMatch(); else OpenOnlineMatchDialog(); };
        ConfigureHeaderButton(_sidebarToggleButton, PanelColor);
        _sidebarToggleButton.Click += (_, _) => ToggleSidebar();
        _autoFlipCheckBox.AutoSize = false;
        _autoFlipCheckBox.Size = new Size(164, 32);
        _autoFlipCheckBox.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
        _autoFlipCheckBox.ForeColor = TextColor;
        _autoFlipCheckBox.BackColor = Color.Transparent;
        _autoFlipCheckBox.TextAlign = ContentAlignment.MiddleLeft;
        _autoFlipCheckBox.Cursor = Cursors.Hand;
        _autoFlipCheckBox.CheckedChanged += (_, _) =>
        {
            ChessGamePreferences.SaveAutoFlip(_autoFlipCheckBox.Checked);
            UpdateAutomaticOrientation();
            RefreshBoard();
        };
        header.Resize += (_, _) => LayoutHeaderActions(header);
        header.Controls.Add(_titleLabel);
        header.Controls.Add(_subtitleLabel);
        header.Controls.Add(_onlineButton);
        header.Controls.Add(_sidebarToggleButton);
        header.Controls.Add(_autoFlipCheckBox);
        header.Controls.Add(_languageSelector);
        LayoutHeaderActions(header);
        root.Controls.Add(header, 0, 0);
        root.SetColumnSpan(header, 2);

        Panel boardHost = new() { Dock = DockStyle.Fill, BackColor = WindowColor, Padding = new Padding(0, 0, 26, 0) };
        _boardHost = boardHost;
        AspectBoard board = new() { Dock = DockStyle.Fill, BackColor = WindowColor, Padding = new Padding(5) };
        _boardSurface = board;
        TableLayoutPanel boardGrid = new()
        {
            Dock = DockStyle.None,
            BackColor = Color.FromArgb(55, 45, 37),
            Padding = new Padding(1),
            Margin = new Padding(0),
            ColumnCount = 8,
            RowCount = 8,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.None
        };
        for (int i = 0; i < 8; i++)
        {
            boardGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12.5F));
            boardGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 12.5F));
        }
        for (int displayRow = 0; displayRow < 8; displayRow++)
        {
            for (int displayColumn = 0; displayColumn < 8; displayColumn++)
            {
                int buttonRow = displayRow;
                int buttonColumn = displayColumn;
                ChessSquareButton squareButton = new()
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = ((displayRow + displayColumn) % 2 == 0) ? LightSquare : DarkSquare,
                    UseVisualStyleBackColor = false,
                    TabStop = false,
                    Font = new Font("Segoe UI Symbol", 40F, FontStyle.Regular, GraphicsUnit.Point)
                };
                squareButton.FlatAppearance.BorderSize = 0;
                squareButton.Click += (_, _) => OnSquareClicked(GetActualSquare(buttonRow, buttonColumn));
                _squares[displayRow, displayColumn] = squareButton;
                boardGrid.Controls.Add(squareButton, displayColumn, displayRow);
            }
        }
        board.Controls.Add(boardGrid);
        boardHost.Controls.Add(board);
        root.Controls.Add(boardHost, 0, 1);

        TableLayoutPanel sidePanel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = WindowColor,
            Padding = new Padding(4, 0, 0, 0),
            ColumnCount = 1,
            RowCount = 7
        };
        _sidePanel = sidePanel;
        sidePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        sidePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        sidePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        sidePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        sidePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        sidePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.Controls.Add(sidePanel, 1, 1);

        Panel turnCard = new()
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Padding = new Padding(16, 12, 16, 8),
            Margin = new Padding(0, 0, 0, 8)
        };
        _turnLabel.AutoSize = true;
        _turnLabel.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
        _turnLabel.ForeColor = TextColor;
        _turnLabel.Location = new Point(16, 13);
        _statusLabel.AutoSize = true;
        _statusLabel.Font = new Font("Microsoft YaHei UI", 9.5F);
        _statusLabel.ForeColor = MutedColor;
        _statusLabel.Location = new Point(18, 50);
        _statusLabel.MaximumSize = new Size(200, 0);
        _sideBadge.AutoSize = true;
        _sideBadge.TextAlign = ContentAlignment.MiddleCenter;
        _sideBadge.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
        _sideBadge.Padding = new Padding(8, 5, 8, 5);
        _sideBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _sideBadge.Location = new Point(turnCard.Width - 70, 17);
        turnCard.Resize += (_, _) =>
        {
            _sideBadge.Location = new Point(turnCard.ClientSize.Width - _sideBadge.Width - 14, 16);
            _turnLabel.MaximumSize = new Size(Math.Max(120, turnCard.ClientSize.Width - _sideBadge.Width - 38), 0);
            _statusLabel.MaximumSize = new Size(Math.Max(140, turnCard.ClientSize.Width - 40), 0);
        };
        turnCard.Controls.Add(_turnLabel);
        turnCard.Controls.Add(_statusLabel);
        turnCard.Controls.Add(_sideBadge);
        sidePanel.Controls.Add(turnCard, 0, 0);

        TableLayoutPanel clockPanel = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = WindowColor,
            Margin = new Padding(0, 0, 0, 8)
        };
        clockPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        clockPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        Panel whiteClockCard = CreateClockCard(_whiteClockTitle, _whiteClockLabel, true);
        Panel blackClockCard = CreateClockCard(_blackClockTitle, _blackClockLabel, false);
        clockPanel.Controls.Add(whiteClockCard, 0, 0);
        clockPanel.Controls.Add(blackClockCard, 1, 0);
        sidePanel.Controls.Add(clockPanel, 0, 1);

        FlowLayoutPanel timeControlRow = new()
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = WindowColor,
            Margin = new Padding(0, 0, 0, 6)
        };
        _timeControlLabel.AutoSize = false;
        _timeControlLabel.Width = 50;
        _timeControlLabel.Height = 34;
        _timeControlLabel.TextAlign = ContentAlignment.MiddleLeft;
        _timeControlLabel.ForeColor = MutedColor;
        _timeControlLabel.Font = new Font("Microsoft YaHei UI", 9F);
        _timeControlSelector.DropDownStyle = ComboBoxStyle.DropDownList;
        _timeControlSelector.Width = 100;
        _timeControlSelector.Font = new Font("Microsoft YaHei UI", 9F);
        _timeControlSelector.Items.AddRange([
            new TimeControlPreset("5+0", 5, 0),
            new TimeControlPreset("10+0", 10, 0),
            new TimeControlPreset("10+5", 10, 5),
            new TimeControlPreset("15+10", 15, 10)
        ]);
        _timeControlSelector.SelectedIndexChanged += (_, _) => UpdateTimeControlHint();
        _timeControlHint.AutoSize = false;
        _timeControlHint.Width = 100;
        _timeControlHint.Height = 34;
        _timeControlHint.TextAlign = ContentAlignment.MiddleLeft;
        _timeControlHint.ForeColor = MutedColor;
        _timeControlHint.Font = new Font("Microsoft YaHei UI", 8.2F);
        timeControlRow.Controls.Add(_timeControlLabel);
        timeControlRow.Controls.Add(_timeControlSelector);
        timeControlRow.Controls.Add(_timeControlHint);
        sidePanel.Controls.Add(timeControlRow, 0, 2);

        FlowLayoutPanel primaryActions = new()
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = WindowColor,
            Margin = new Padding(0, 0, 0, 6)
        };
        StyleActionButton(_newGameButton, Color.FromArgb(190, 146, 73), TextColor);
        _newGameButton.Click += (_, _) => { if (_onlineMode) LeaveOnlineMatch(); else StartNewGame(); };
        StyleActionButton(_undoButton, PanelColor, TextColor);
        _undoButton.Click += (_, _) => UndoMove();
        primaryActions.Controls.Add(_newGameButton);
        primaryActions.Controls.Add(_undoButton);
        sidePanel.Controls.Add(primaryActions, 0, 3);

        FlowLayoutPanel secondaryActions = new()
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = WindowColor,
            Margin = new Padding(0, 0, 0, 8)
        };
        StyleActionButton(_flipButton, PanelColor, TextColor);
        _flipButton.Click += (_, _) =>
        {
            if (_autoFlipCheckBox.Checked)
                _autoFlipCheckBox.Checked = false;
            SetBoardOrientation(!_isFlipped);
        };
        StyleActionButton(_resignButton, PanelColor, Color.FromArgb(238, 148, 135));
        _resignButton.Click += (_, _) => Resign();
        secondaryActions.Controls.Add(_flipButton);
        secondaryActions.Controls.Add(_resignButton);
        sidePanel.Controls.Add(secondaryActions, 0, 4);

        Panel historyPanel = new() { Dock = DockStyle.Fill, BackColor = PanelColor, Padding = new Padding(14), Margin = new Padding(0, 0, 0, 8) };
        TableLayoutPanel historyLayout = new() { Dock = DockStyle.Fill, BackColor = PanelColor, ColumnCount = 1, RowCount = 3 };
        historyLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        historyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        historyLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        Panel historyHeader = new() { Dock = DockStyle.Fill, BackColor = PanelColor };
        _historyTitleLabel.AutoSize = true;
        _historyTitleLabel.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
        _historyTitleLabel.ForeColor = TextColor;
        _historyTitleLabel.Location = new Point(0, 2);
        _moveCountLabel.AutoSize = true;
        _moveCountLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _moveCountLabel.TextAlign = ContentAlignment.MiddleRight;
        _moveCountLabel.Font = new Font("Microsoft YaHei UI", 9F);
        _moveCountLabel.ForeColor = MutedColor;
        _reviewButton.Width = 92;
        _reviewButton.Height = 28;
        _reviewButton.FlatStyle = FlatStyle.Flat;
        _reviewButton.FlatAppearance.BorderSize = 0;
        _reviewButton.BackColor = Color.FromArgb(51, 66, 61);
        _reviewButton.ForeColor = Color.FromArgb(197, 217, 193);
        _reviewButton.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
        _reviewButton.Cursor = Cursors.Hand;
        _reviewButton.Click += (_, _) => SetReviewMode(!_isReviewing);
        historyHeader.Controls.Add(_historyTitleLabel);
        historyHeader.Controls.Add(_moveCountLabel);
        historyHeader.Controls.Add(_reviewButton);
        historyHeader.Resize += (_, _) =>
        {
            _reviewButton.Location = new Point(historyHeader.ClientSize.Width - _reviewButton.Width, 0);
            _moveCountLabel.Location = new Point(historyHeader.ClientSize.Width - _reviewButton.Width - _moveCountLabel.Width - 10, 5);
        };
        historyLayout.Controls.Add(historyHeader, 0, 0);

        _moveList.Dock = DockStyle.Fill;
        _moveList.BackColor = PanelColor;
        _moveList.ForeColor = TextColor;
        _moveList.BorderStyle = BorderStyle.None;
        _moveList.Font = new Font("Consolas", 11F);
        _moveList.IntegralHeight = false;
        _moveList.ItemHeight = 28;
        _moveList.DoubleClick += (_, _) =>
        {
            if (_moveList.SelectedIndex >= 0 && (!_onlineMode || _onlineFinished))
            {
                int ply = Math.Min(_playedMoves.Count, (_moveList.SelectedIndex + 1) * 2);
                if (_isReviewing) SetReviewPly(ply); else SetReviewMode(true, ply);
            }
        };
        historyLayout.Controls.Add(_moveList, 0, 1);

        TableLayoutPanel replayControls = new()
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Padding = new Padding(0, 3, 0, 0),
            ColumnCount = 6,
            RowCount = 1
        };
        for (int i = 0; i < 4; i++)
            replayControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 11));
        replayControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26));
        replayControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        replayControls.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        ConfigureReplayButton(_reviewStartButton, "|◀", "ReviewStart");
        _reviewStartButton.Click += (_, _) => SetReviewPly(0);
        ConfigureReplayButton(_reviewPreviousButton, "◀", "ReviewPrevious");
        _reviewPreviousButton.Click += (_, _) => SetReviewPly(_reviewPly - 1);
        ConfigureReplayButton(_reviewNextButton, "▶", "ReviewNext");
        _reviewNextButton.Click += (_, _) => SetReviewPly(_reviewPly + 1);
        ConfigureReplayButton(_reviewEndButton, "▶|", "ReviewEnd");
        _reviewEndButton.Click += (_, _) => SetReviewPly(_playedMoves.Count);
        _reviewSeek.Minimum = 0;
        _reviewSeek.Maximum = 1;
        _reviewSeek.TickStyle = TickStyle.None;
        _reviewSeek.AutoSize = false;
        _reviewSeek.Dock = DockStyle.Fill;
        _reviewSeek.Width = 120;
        _reviewSeek.Height = 34;
        _reviewSeek.ValueChanged += (_, _) =>
        {
            if (!_syncingReviewControls && _isReviewing)
                SetReviewPly(_reviewSeek.Value);
        };
        _reviewPositionLabel.AutoSize = false;
        _reviewPositionLabel.Width = 78;
        _reviewPositionLabel.Height = 32;
        _reviewPositionLabel.TextAlign = ContentAlignment.MiddleRight;
        _reviewPositionLabel.ForeColor = MutedColor;
        _reviewPositionLabel.Font = new Font("Microsoft YaHei UI", 8F);
        replayControls.Controls.Add(_reviewStartButton, 0, 0);
        replayControls.Controls.Add(_reviewPreviousButton, 1, 0);
        replayControls.Controls.Add(_reviewNextButton, 2, 0);
        replayControls.Controls.Add(_reviewEndButton, 3, 0);
        replayControls.Controls.Add(_reviewSeek, 4, 0);
        replayControls.Controls.Add(_reviewPositionLabel, 5, 0);
        historyLayout.Controls.Add(replayControls, 0, 2);
        historyPanel.Controls.Add(historyLayout);
        sidePanel.Controls.Add(historyPanel, 0, 5);

        _footerLabel.Dock = DockStyle.Fill;
        _footerLabel.TextAlign = ContentAlignment.MiddleLeft;
        _footerLabel.ForeColor = MutedColor;
        _footerLabel.Font = new Font("Microsoft YaHei UI", 8F);
        _footerLabel.BackColor = WindowColor;
        _footerLabel.Padding = new Padding(2, 0, 0, 0);
        sidePanel.Controls.Add(_footerLabel, 0, 6);
    }

    private Button CreateActionButton(string text, Color backColor, Color? foreColor = null)
    {
        Button button = new() { Text = text };
        StyleActionButton(button, backColor, foreColor ?? TextColor);
        return button;
    }

    private static void StyleActionButton(Button button, Color backColor, Color foreColor)
    {
        button.Width = 132;
        button.Height = 38;
        button.Margin = new Padding(0, 0, 10, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = backColor;
        button.ForeColor = foreColor;
        button.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
        button.Cursor = Cursors.Hand;
        button.UseVisualStyleBackColor = false;
    }

    private Square GetActualSquare(int displayRow, int displayColumn)
        => _isFlipped ? new Square(7 - displayRow, 7 - displayColumn) : new Square(displayRow, displayColumn);

    private void OpenOnlineMatchDialog()
    {
        using OnlineMatchDialog dialog = new(_isEnglish, ChessGamePreferences.ServerAddress);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        OnlineChessClient client;
        try
        {
            string roomCode = dialog.RoomCode;
            client = new OnlineChessClient(dialog.ServerAddress, roomCode, ChessGamePreferences.GetRoomToken(roomCode));
            ChessGamePreferences.SaveServerAddress(dialog.ServerAddress);
        }
        catch (ArgumentException)
        {
            MessageBox.Show(this, T("InvalidServerAddress"), T("OnlineDialogTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        StopClock();
        StopCaptureAnimation();
        _isReviewing = false;
        _reviewEngine = null;
        _reviewPly = 0;
        _engine.Reset();
        _playedMoves.Clear();
        _selectedSquare = null;
        _legalTargets.Clear();
        _lastMove = null;
        _lastOpponentMove = null;
        _resignedSide = null;
        _timeoutWinner = null;
        _timeoutOccurred = false;
        _timeoutIsDraw = false;
        _whiteRemaining = TimeSpan.Zero;
        _blackRemaining = TimeSpan.Zero;
        _onlineClient = client;
        _onlineMode = true;
        _onlineConnected = false;
        _onlineStateReady = false;
        _onlinePendingMove = false;
        _onlineFinished = false;
        _onlineOpponentJoined = false;
        _onlineSeat = null;
        _onlineExpectedMoveCount = 0;
        _pendingOnlineMove = null;
        _onlineStatusNotice = null;
        _onlineRoomCode = dialog.RoomCode;
        client.ConnectionChanged += (connected, error) => RunOnUi(() =>
        {
            if (!ReferenceEquals(_onlineClient, client))
                return;
            _onlineConnected = connected;
            if (connected)
                _onlineStatusNotice = null;
            else
            {
                _onlinePendingMove = false;
                _onlineStateReady = false;
            }
            if (!string.IsNullOrWhiteSpace(error))
                _onlineStatusNotice = T("OnlineDisconnected");
            RefreshGame();
        });
        client.MessageReceived += message => RunOnUi(() => ProcessOnlineMessage(client, message));
        _subtitleLabel.Text = GetOnlineRoomSubtitle();
        RefreshGame();
        client.Start();
    }

    private async void LeaveOnlineMatch()
    {
        OnlineChessClient? client = _onlineClient;
        _onlineClient = null;
        _onlineMode = false;
        _onlineConnected = false;
        _onlineStateReady = false;
        _onlineSeat = null;
        _onlinePendingMove = false;
        _onlineFinished = false;
        _onlineOpponentJoined = false;
        _onlineExpectedMoveCount = 0;
        _pendingOnlineMove = null;
        _onlineRoomCode = "";
        _onlineStatusNotice = null;
        StartNewGame();
        if (client is not null)
            await client.DisposeAsync();
    }

    private void ProcessOnlineMessage(OnlineChessClient client, string message)
    {
        if (!ReferenceEquals(_onlineClient, client))
            return;
        try
        {
            using JsonDocument document = JsonDocument.Parse(message);
            JsonElement root = document.RootElement;
            string? type = root.TryGetProperty("type", out JsonElement typeValue) ? typeValue.GetString() : null;
            if (type == "welcome")
            {
                _onlineSeat = root.TryGetProperty("seat", out JsonElement seatValue) ? (seatValue.GetString() switch
                {
                    "white" => Side.White,
                    "black" => Side.Black,
                    _ => null
                }) : null;
                if (root.TryGetProperty("token", out JsonElement tokenValue) && tokenValue.GetString() is string token)
                {
                    client.SetToken(token);
                    ChessGamePreferences.SaveRoomToken(_onlineRoomCode, token);
                }
                if (root.TryGetProperty("state", out JsonElement welcomeState))
                    LoadOnlineState(welcomeState);
            }
            else if (type == "state" && root.TryGetProperty("state", out JsonElement state))
            {
                LoadOnlineState(state);
            }
            else if (type == "error")
            {
                _onlinePendingMove = false;
                _pendingOnlineMove = null;
                _onlineExpectedMoveCount = 0;
                _onlineStatusNotice = T("OnlineMoveRejected");
                RefreshGame();
            }
            else if (type == "presence" && root.TryGetProperty("seat", out JsonElement presenceSeat) &&
                     presenceSeat.GetString() != (_onlineSeat == Side.White ? "white" : "black"))
            {
                RefreshGame();
            }
        }
        catch (JsonException)
        {
            _onlineStateReady = false;
            _onlineStatusNotice = T("OnlineSyncError");
            RefreshGame();
        }
        catch (InvalidOperationException)
        {
            _onlineStateReady = false;
            _onlineStatusNotice = T("OnlineSyncError");
            RefreshGame();
        }
    }

    private void LoadOnlineState(JsonElement state)
    {
        if (!state.TryGetProperty("moves", out JsonElement movesValue) || movesValue.ValueKind != JsonValueKind.Array)
            return;
        string[] encodedMoves = movesValue.EnumerateArray().Select(move => move.GetString() ?? "").ToArray();
        int oldMoveCount = _playedMoves.Count;
        _engine.Reset();
        _playedMoves.Clear();
        _lastMove = null;
        _lastOpponentMove = null;
        _selectedSquare = null;
        _legalTargets.Clear();
        Piece captureToAnimate = default;
        Square? captureSquare = null;

        for (int index = 0; index < encodedMoves.Length; index++)
        {
            if (!TryParseOnlineMove(encodedMoves[index], out ChessMove move))
                throw new InvalidOperationException("The server sent a malformed move.");
            Side movingSide = _engine.SideToMove;
            Piece capturedPiece = GetCapturedPiece(_engine, move);
            Square capturedSquare = GetCapturedSquare(_engine, move);
            string notation = _engine.GetMoveNotation(move);
            _engine.Play(move);
            GameResult result = _engine.GetResult();
            if (result == (movingSide == Side.White ? GameResult.WhiteWinsByCheckmate : GameResult.BlackWinsByCheckmate))
                notation += "#";
            else if (_engine.IsInCheck(_engine.SideToMove))
                notation += "+";
            _playedMoves.Add(new PlayedMove(move, movingSide, notation, TimeSpan.Zero, TimeSpan.Zero));
            _lastMove = move;
            if (_onlineSeat.HasValue && movingSide != _onlineSeat.Value)
                _lastOpponentMove = move;
            if (index == encodedMoves.Length - 1 && !capturedPiece.IsEmpty)
            {
                captureToAnimate = capturedPiece;
                captureSquare = capturedSquare;
            }
        }

        _onlineFinished = state.TryGetProperty("status", out JsonElement statusValue) && statusValue.GetString() == "finished";
        if (state.TryGetProperty("players", out JsonElement players) && _onlineSeat.HasValue)
        {
            string opponentKey = _onlineSeat == Side.White ? "black" : "white";
            _onlineOpponentJoined = players.TryGetProperty(opponentKey, out JsonElement joined) && joined.GetBoolean();
        }
        _onlineStateReady = true;
        _subtitleLabel.Text = GetOnlineRoomSubtitle();
        _onlineStatusNotice = null;
        if (_pendingOnlineMove.HasValue && encodedMoves.Length >= _onlineExpectedMoveCount)
        {
            _pendingOnlineMove = null;
            _onlineExpectedMoveCount = 0;
            _onlinePendingMove = false;
        }
        else if (_pendingOnlineMove.HasValue && _onlineConnected && !_onlinePendingMove)
        {
            _onlinePendingMove = true;
            _ = SendOnlineMoveAsync(_pendingOnlineMove.Value);
        }
        _reviewSeek.Maximum = Math.Max(1, _playedMoves.Count);
        _reviewSeek.Value = 0;
        RefreshGame();
        if (encodedMoves.Length > oldMoveCount && captureSquare.HasValue)
            StartCaptureAnimation(captureSquare.Value, captureToAnimate);
    }

    private async Task SendOnlineMoveAsync(ChessMove move)
    {
        OnlineChessClient? client = _onlineClient;
        if (client is null)
            return;
        try
        {
            await client.SendMoveAsync(move);
        }
        catch (Exception exception) when (exception is InvalidOperationException or WebSocketException)
        {
            RunOnUi(() =>
            {
                if (!ReferenceEquals(_onlineClient, client))
                    return;
                _onlinePendingMove = false;
                _onlineStatusNotice = T("OnlineDisconnected");
                RefreshGame();
            });
        }
    }

    private string GetOnlineRoomSubtitle()
    {
        string seat = _onlineSeat switch
        {
            Side.White => T("White"),
            Side.Black => T("Black"),
            _ => T("OnlineConnecting")
        };
        return string.Format(T("OnlineRoomSubtitle"), _onlineRoomCode, seat);
    }

    private void RunOnUi(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        try
        {
            if (InvokeRequired) BeginInvoke(action); else action();
        }
        catch (InvalidOperationException) { }
    }

    private static bool TryParseOnlineMove(string encoded, out ChessMove move)
    {
        move = default;
        if (encoded.Length is not (4 or 5) ||
            encoded[0] is < 'a' or > 'h' || encoded[1] is < '1' or > '8' ||
            encoded[2] is < 'a' or > 'h' || encoded[3] is < '1' or > '8')
            return false;
        PieceType promotion = encoded.Length == 5 ? char.ToLowerInvariant(encoded[4]) switch
        {
            'q' => PieceType.Queen,
            'r' => PieceType.Rook,
            'b' => PieceType.Bishop,
            'n' => PieceType.Knight,
            _ => PieceType.None
        } : PieceType.None;
        if (encoded.Length == 5 && promotion == PieceType.None)
            return false;
        move = new ChessMove(Square.Parse(encoded[..2]), Square.Parse(encoded[2..4]), promotion);
        return true;
    }

    private static Piece GetCapturedPiece(ChessEngine engine, ChessMove move)
    {
        Piece target = engine.GetPiece(move.To);
        if (!target.IsEmpty)
            return target;
        Piece moving = engine.GetPiece(move.From);
        if (moving.Type == PieceType.Pawn && move.From.Column != move.To.Column)
            return engine.GetPiece(new Square(move.From.Row, move.To.Column));
        return default;
    }

    private static Square GetCapturedSquare(ChessEngine engine, ChessMove move)
    {
        if (engine.GetPiece(move.To).IsEmpty && engine.GetPiece(move.From).Type == PieceType.Pawn && move.From.Column != move.To.Column)
            return new Square(move.From.Row, move.To.Column);
        return move.To;
    }

    private void UpdateAutomaticOrientation()
    {
        if (!_autoFlipCheckBox.Checked)
            return;
        ChessEngine engine = DisplayEngine;
        SetBoardOrientation(engine.SideToMove == Side.Black);
    }

    private void SetBoardOrientation(bool flipped)
    {
        if (_isFlipped == flipped)
            return;

        FinishBoardRotationAnimation();
        Bitmap? snapshot = _boardSurface?.CaptureBoardSnapshot();
        if (snapshot is not null)
            _boardSurface!.BeginRotationAnimation(snapshot);

        _isFlipped = flipped;
        RefreshBoard();

        if (snapshot is not null)
        {
            _boardRotationClock.Restart();
            _boardRotationTimer.Start();
        }
    }

    private void TickBoardRotationAnimation()
    {
        const double durationMilliseconds = 460;
        double progress = Math.Clamp(_boardRotationClock.Elapsed.TotalMilliseconds / durationMilliseconds, 0, 1);
        double easedProgress = progress < .5
            ? 4 * progress * progress * progress
            : 1 - Math.Pow(-2 * progress + 2, 3) / 2;
        _boardSurface?.SetRotationProgress((float)easedProgress);

        if (progress >= 1)
            FinishBoardRotationAnimation();
    }

    private void FinishBoardRotationAnimation()
    {
        if (!_boardRotationTimer.Enabled && _boardSurface?.IsRotationAnimating != true)
            return;

        _boardRotationTimer.Stop();
        _boardRotationClock.Stop();
        _boardSurface?.EndRotationAnimation();
    }

    private void StartCaptureAnimation(Square square, Piece capturedPiece)
    {
        _animatedCaptureSquare = square;
        _animatedCapturePiece = capturedPiece;
        _captureAnimationElapsed = TimeSpan.Zero;
        _captureAnimationTimer.Start();
        RefreshBoard();
    }

    private void StopCaptureAnimation()
    {
        _captureAnimationTimer.Stop();
        _animatedCaptureSquare = null;
        _animatedCapturePiece = default;
        _captureAnimationElapsed = TimeSpan.Zero;
    }

    private void TickCaptureAnimation()
    {
        _captureAnimationElapsed += TimeSpan.FromMilliseconds(_captureAnimationTimer.Interval);
        if (_captureAnimationElapsed.TotalMilliseconds >= 420)
        {
            _animatedCaptureSquare = null;
            _animatedCapturePiece = default;
            _captureAnimationTimer.Stop();
        }
        RefreshBoard();
    }

    private void OnSquareClicked(Square square)
    {
        if (_isReviewing || _resignedSide.HasValue || _timeoutOccurred || _onlineFinished ||
            (!_onlineMode && _engine.GetResult() != GameResult.Ongoing))
            return;
        if (_onlineMode && (!_onlineConnected || !_onlineSeat.HasValue || _onlineSeat != _engine.SideToMove || _onlinePendingMove))
            return;

        if (_selectedSquare.HasValue && _legalTargets.Contains(square))
        {
            Piece movingPiece = _engine.GetPiece(_selectedSquare.Value);
            PieceType promotion = PieceType.None;
            if (movingPiece.Type == PieceType.Pawn && square.Row is 0 or 7)
            {
                PieceType? choice = ChoosePromotion(movingPiece.Side);
                if (!choice.HasValue)
                    return;
                promotion = choice.Value;
            }

            ChessMove move = new(_selectedSquare.Value, square, promotion);
            Piece capturedPiece = GetCapturedPiece(_engine, move);
            Square capturedSquare = GetCapturedSquare(_engine, move);
            string notation = _engine.GetMoveNotation(move);
            Side movingSide = _engine.SideToMove;
            if (_onlineMode)
            {
                _onlinePendingMove = true;
                _onlineExpectedMoveCount = _playedMoves.Count + 1;
                _selectedSquare = null;
                _legalTargets.Clear();
                RefreshGame();
                _ = SendOnlineMoveAsync(move);
                return;
            }
            if (!SettleClockBeforeMove(movingSide))
                return;
            TimeSpan whiteBefore = _turnStartWhiteRemaining;
            TimeSpan blackBefore = _turnStartBlackRemaining;
            _engine.Play(move);
            GameResult result = _engine.GetResult();
            if (result == (movingSide == Side.White ? GameResult.WhiteWinsByCheckmate : GameResult.BlackWinsByCheckmate))
                notation += "#";
            else if (_engine.IsInCheck(_engine.SideToMove))
                notation += "+";
            _playedMoves.Add(new PlayedMove(move, movingSide, notation, whiteBefore, blackBefore));
            AddIncrement(movingSide);
            _lastMove = move;
            _selectedSquare = null;
            _legalTargets.Clear();
            if (result == GameResult.Ongoing)
                StartClockForCurrentTurn();
            else
                StopClock();
            RefreshGame();
            if (!capturedPiece.IsEmpty)
                StartCaptureAnimation(capturedSquare, capturedPiece);
            return;
        }

        Piece clickedPiece = _engine.GetPiece(square);
        if (!clickedPiece.IsEmpty && clickedPiece.Side == _engine.SideToMove)
        {
            _selectedSquare = square;
            _legalTargets = _engine.GetLegalMoves(square).Select(move => move.To).ToHashSet();
        }
        else
        {
            _selectedSquare = null;
            _legalTargets.Clear();
        }
        RefreshBoard();
    }

    private PieceType? ChoosePromotion(Side side)
    {
        using Form dialog = new()
        {
            Text = T("PromotionTitle"),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            BackColor = PanelColor,
            ForeColor = TextColor,
            ClientSize = new Size(380, 132),
            Font = Font
        };
        Label prompt = new()
        {
            Text = T("PromotionPrompt"),
            AutoSize = true,
            ForeColor = TextColor,
            Location = new Point(16, 13),
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold)
        };
        dialog.Controls.Add(prompt);
        FlowLayoutPanel choices = new()
        {
            Location = new Point(12, 45),
            Size = new Size(356, 72),
            WrapContents = false,
            BackColor = PanelColor
        };
        PieceType selected = PieceType.Queen;
        foreach (PieceType type in new[] { PieceType.Queen, PieceType.Rook, PieceType.Bishop, PieceType.Knight })
        {
            Button choice = new()
            {
                Text = Glyph(new Piece(side, type)),
                Width = 78,
                Height = 64,
                Margin = new Padding(3),
                Font = new Font("Segoe UI Symbol", 31F),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(48, 59, 67),
                ForeColor = side == Side.White ? Color.White : Color.FromArgb(20, 25, 30),
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand
            };
            choice.FlatAppearance.BorderSize = 0;
            choice.Click += (_, _) => { selected = type; dialog.DialogResult = DialogResult.OK; dialog.Close(); };
            choices.Controls.Add(choice);
        }
        dialog.Controls.Add(choices);
        return dialog.ShowDialog(this) == DialogResult.OK ? selected : null;
    }

    private void RefreshGame()
    {
        UpdateAutomaticOrientation();
        RefreshBoard();
        RefreshMoveList();
        ChessEngine shownEngine = DisplayEngine;
        GameResult result = shownEngine.GetResult();
        bool over = !_isReviewing && (_resignedSide.HasValue || _timeoutOccurred ||
            (_onlineMode ? _onlineFinished : result != GameResult.Ongoing));
        bool canReview = !_onlineMode || _onlineFinished;
        bool canPlay = !_isReviewing && !over && (!_onlineMode || (_onlineConnected && _onlineStateReady && _onlineSeat == _engine.SideToMove && !_onlinePendingMove));
        _undoButton.Enabled = !_onlineMode && !_isReviewing && (_engine.UndoCount > 0 || _resignedSide.HasValue || (_timeoutOccurred && _playedMoves.Count > 0));
        _resignButton.Enabled = !_onlineMode && !_isReviewing && !over;
        _reviewButton.Enabled = _isReviewing || (canReview && _playedMoves.Count > 0);
        _reviewButton.Text = T(_isReviewing ? "ExitReview" : "Review");
        _newGameButton.Text = T("NewGame");
        _newGameButton.Enabled = !_onlineMode;
        _onlineButton.Text = T(_onlineMode ? "LeaveOnline" : "Online");
        _timeControlSelector.Enabled = !_onlineMode;
        foreach (ChessSquareButton button in _squares)
            button.Enabled = canPlay;

        if (_isReviewing)
        {
            _turnLabel.Text = shownEngine.SideToMove == Side.White ? T("WhiteToMove") : T("BlackToMove");
            _statusLabel.Text = T("ReviewMode");
            _sideBadge.Text = T("Review");
            _sideBadge.BackColor = Color.FromArgb(51, 66, 61);
            _sideBadge.ForeColor = Color.FromArgb(197, 217, 193);
        }
        else if (_onlineMode && _onlineFinished)
        {
            _turnLabel.Text = T("GameOver");
            _statusLabel.Text = T("OnlineGameEnded");
            SetGameOverBadge();
        }
        else if (_resignedSide.HasValue)
        {
            Side winner = Opposite(_resignedSide.Value);
            _turnLabel.Text = winner == Side.White ? T("WhiteWins") : T("BlackWins");
            _statusLabel.Text = T("Resigned");
            SetGameOverBadge();
        }
        else if (_timeoutOccurred)
        {
            if (_timeoutIsDraw)
            {
                _turnLabel.Text = T("Draw");
                _statusLabel.Text = T("TimeoutDraw");
            }
            else
            {
                _turnLabel.Text = _timeoutWinner == Side.White ? T("WhiteWins") : T("BlackWins");
                _statusLabel.Text = _timeoutWinner == Side.White ? T("TimeoutBlack") : T("TimeoutWhite");
            }
            SetGameOverBadge();
        }
        else if (result == GameResult.Ongoing || _onlineMode)
        {
            _turnLabel.Text = shownEngine.SideToMove == Side.White ? T("WhiteToMove") : T("BlackToMove");
            _statusLabel.Text = _onlineMode ? GetOnlineStatusText() : shownEngine.IsInCheck(shownEngine.SideToMove) ? T("Check") : T("YourTurn");
            _sideBadge.Text = _onlineMode ? (_onlineSeat switch
            {
                Side.White => T("White"),
                Side.Black => T("Black"),
                _ => T("OnlineSpectating")
            }) : shownEngine.SideToMove == Side.White ? T("White") : T("Black");
            bool badgeWhite = (_onlineMode ? _onlineSeat : shownEngine.SideToMove) == Side.White;
            _sideBadge.BackColor = badgeWhite ? Color.FromArgb(221, 213, 194) : Color.FromArgb(58, 68, 75);
            _sideBadge.ForeColor = badgeWhite ? Color.FromArgb(50, 46, 40) : TextColor;
        }
        else
        {
            (string title, string detail) = GetResultText(result);
            _turnLabel.Text = title;
            _statusLabel.Text = detail;
            SetGameOverBadge();
        }

        UpdateReviewControls();
        UpdateClockDisplay();
    }

    private (string title, string detail) GetResultText(GameResult result) => result switch
    {
        GameResult.WhiteWinsByCheckmate => (T("WhiteWins"), T("CheckmateWhite")),
        GameResult.BlackWinsByCheckmate => (T("BlackWins"), T("CheckmateBlack")),
        GameResult.Stalemate => (T("Draw"), T("Stalemate")),
        GameResult.DrawByRepetition => (T("Draw"), T("DrawRepetition")),
        GameResult.DrawByFiftyMoveRule => (T("Draw"), T("DrawFiftyMove")),
        GameResult.DrawByInsufficientMaterial => (T("Draw"), T("DrawInsufficient")),
        _ => (T("GameOver"), "")
    };

    private string GetOnlineStatusText()
    {
        if (_onlineStatusNotice is not null)
            return _onlineStatusNotice;
        if (!_onlineConnected || !_onlineStateReady)
            return T("OnlineConnecting");
        if (!_onlineSeat.HasValue)
            return T("OnlineSpectating");
        if (_onlinePendingMove)
            return T("OnlineMovePending");
        if (!_onlineOpponentJoined)
            return T("OnlineWaitingForPlayer");
        return _onlineSeat == _engine.SideToMove ? T("OnlineYourTurn") : T("OnlineWaitingOpponent");
    }

    private void SetGameOverBadge()
    {
        _sideBadge.Text = T("GameOver");
        _sideBadge.BackColor = Color.FromArgb(87, 65, 54);
        _sideBadge.ForeColor = TextColor;
    }

    private void RefreshBoard()
    {
        ChessEngine shownEngine = DisplayEngine;
        for (int displayRow = 0; displayRow < 8; displayRow++)
        {
            for (int displayColumn = 0; displayColumn < 8; displayColumn++)
            {
                Square square = GetActualSquare(displayRow, displayColumn);
                ChessSquareButton button = _squares[displayRow, displayColumn];
                Piece piece = shownEngine.GetPiece(square);
                bool selected = _selectedSquare == square;
                bool isTarget = _legalTargets.Contains(square);
                bool last = _lastMove.HasValue && (_lastMove.Value.From == square || _lastMove.Value.To == square);
                bool opponentLast = _onlineMode && _lastOpponentMove.HasValue &&
                    (_lastOpponentMove.Value.From == square || _lastOpponentMove.Value.To == square);
                Color baseColor = ((displayRow + displayColumn) % 2 == 0) ? LightSquare : DarkSquare;
                button.BackColor = selected ? SelectedSquare : isTarget ? TargetSquare :
                    opponentLast ? Blend(baseColor, Color.FromArgb(102, 190, 181), .44F) :
                    last ? Blend(baseColor, Color.FromArgb(201, 191, 107), .34F) : baseColor;
                button.Glyph = piece.IsEmpty ? "" : Glyph(piece);
                button.PieceSide = piece.IsEmpty ? null : piece.Side;
                button.ShowTargetDot = isTarget && piece.IsEmpty;
                button.IsOpponentMoveMarker = opponentLast;
                button.CaptureGlyph = _animatedCaptureSquare == square ? Glyph(_animatedCapturePiece) : "";
                button.CaptureSide = _animatedCaptureSquare == square ? _animatedCapturePiece.Side : null;
                button.CaptureProgress = _animatedCaptureSquare == square
                    ? (float)Math.Clamp(_captureAnimationElapsed.TotalMilliseconds / 420, 0, 1)
                    : 1F;
                button.Invalidate();
            }
        }
    }

    private void RefreshMoveList()
    {
        _moveList.BeginUpdate();
        _moveList.Items.Clear();
        for (int i = 0; i < _playedMoves.Count; i += 2)
        {
            string white = _playedMoves[i].Notation;
            string black = i + 1 < _playedMoves.Count ? _playedMoves[i + 1].Notation : "";
            _moveList.Items.Add($"{(i / 2) + 1,2}.  {white,-10} {black}");
        }
        _moveList.EndUpdate();
        if (_moveList.Items.Count > 0)
        {
            _moveList.TopIndex = _moveList.Items.Count - 1;
            int selected = _isReviewing
                ? _reviewPly == 0 ? -1 : Math.Min((_reviewPly - 1) / 2, _moveList.Items.Count - 1)
                : _moveList.Items.Count - 1;
            _moveList.SelectedIndex = selected;
        }
        _moveCountLabel.Text = string.Format(T("MovesCount"), _playedMoves.Count);
    }

    private void StartNewGame()
    {
        StopClock();
        StopCaptureAnimation();
        _isReviewing = false;
        _reviewEngine = null;
        _reviewPly = 0;
        _activeTimeControl = _timeControlSelector.SelectedItem is TimeControlPreset selected
            ? selected
            : new TimeControlPreset("10+0", 10, 0);
        _incrementSeconds = _activeTimeControl.IncrementSeconds;
        _whiteRemaining = TimeSpan.FromMinutes(_activeTimeControl.Minutes);
        _blackRemaining = TimeSpan.FromMinutes(_activeTimeControl.Minutes);
        _engine.Reset();
        _playedMoves.Clear();
        _selectedSquare = null;
        _legalTargets.Clear();
        _lastMove = null;
        _lastOpponentMove = null;
        _resignedSide = null;
        _timeoutWinner = null;
        _timeoutOccurred = false;
        _timeoutIsDraw = false;
        _reviewSeek.Maximum = 1;
        _reviewSeek.Value = 0;
        UpdateTimeControlHint();
        StartClockForCurrentTurn();
        RefreshGame();
    }

    private void UndoMove()
    {
        if (_isReviewing || _onlineMode)
            return;
        StopClock();
        StopCaptureAnimation();
        if (_playedMoves.Count > 0 && _engine.Undo())
        {
            PlayedMove undone = _playedMoves[^1];
            _playedMoves.RemoveAt(_playedMoves.Count - 1);
            _whiteRemaining = undone.WhiteBefore;
            _blackRemaining = undone.BlackBefore;
            _lastMove = _playedMoves.Count > 0 ? _playedMoves[^1].Move : null;
        }
        _resignedSide = null;
        _timeoutWinner = null;
        _timeoutOccurred = false;
        _timeoutIsDraw = false;
        _selectedSquare = null;
        _legalTargets.Clear();
        if (_engine.GetResult() == GameResult.Ongoing)
            StartClockForCurrentTurn(captureTurnStart: _playedMoves.Count > 0);
        RefreshGame();
    }

    private void Resign()
    {
        if (_isReviewing || _onlineMode || _resignedSide.HasValue || _timeoutOccurred || _engine.GetResult() != GameResult.Ongoing)
            return;
        string sideName = _engine.SideToMove == Side.White ? T("White") : T("Black");
        if (MessageBox.Show(this, string.Format(T("ResignPrompt"), sideName), T("ResignTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        if (_timeoutOccurred || !SettleClockBeforeMove(_engine.SideToMove))
            return;
        _resignedSide = _engine.SideToMove;
        StopClock();
        RefreshGame();
    }

    private ChessEngine DisplayEngine => _isReviewing ? _reviewEngine! : _engine;

    private static Side Opposite(Side side) => side == Side.White ? Side.Black : Side.White;

    private void StartClockForCurrentTurn(bool captureTurnStart = true)
    {
        if (_onlineMode || _isReviewing || _resignedSide.HasValue || _timeoutOccurred || _engine.GetResult() != GameResult.Ongoing)
        {
            StopClock();
            UpdateClockDisplay();
            return;
        }
        if (captureTurnStart)
        {
            _turnStartWhiteRemaining = _whiteRemaining;
            _turnStartBlackRemaining = _blackRemaining;
        }
        _turnClock.Restart();
        _clockTimer.Start();
        UpdateClockDisplay();
    }

    private void StopClock()
    {
        _clockTimer.Stop();
        _turnClock.Stop();
    }

    private bool SettleClockBeforeMove(Side side)
    {
        if (_timeoutOccurred)
            return false;

        TimeSpan remaining = CurrentRemaining(side);
        SetRemaining(side, remaining);
        _turnClock.Reset();
        if (remaining <= TimeSpan.Zero)
        {
            HandleTimeout(side);
            return false;
        }
        return true;
    }

    private TimeSpan CurrentRemaining(Side side)
    {
        TimeSpan stored = side == Side.White ? _whiteRemaining : _blackRemaining;
        if (_onlineMode || _isReviewing || _resignedSide.HasValue || _timeoutOccurred || _engine.SideToMove != side)
            return stored;
        return stored - _turnClock.Elapsed;
    }

    private void SetRemaining(Side side, TimeSpan value)
    {
        if (side == Side.White) _whiteRemaining = value; else _blackRemaining = value;
    }

    private void AddIncrement(Side side)
    {
        TimeSpan remaining = side == Side.White ? _whiteRemaining : _blackRemaining;
        SetRemaining(side, remaining + TimeSpan.FromSeconds(_incrementSeconds));
    }

    private void TickClock()
    {
        if (_isReviewing || _resignedSide.HasValue || _timeoutOccurred || _engine.GetResult() != GameResult.Ongoing)
        {
            UpdateClockDisplay();
            return;
        }
        Side side = _engine.SideToMove;
        if (CurrentRemaining(side) <= TimeSpan.Zero)
            HandleTimeout(side);
        else
            UpdateClockDisplay();
    }

    private void HandleTimeout(Side flaggedSide)
    {
        if (_timeoutOccurred)
            return;

        _timeoutOccurred = true;
        SetRemaining(flaggedSide, TimeSpan.Zero);
        Side candidate = Opposite(flaggedSide);
        _timeoutIsDraw = !HasMatingPotential(candidate, flaggedSide);
        _timeoutWinner = _timeoutIsDraw ? null : candidate;
        StopClock();
        RefreshGame();
    }

    private bool HasMatingPotential(Side attacker, Side defender)
    {
        if (_engine.GetResult() == GameResult.DrawByInsufficientMaterial)
            return false;

        List<PieceType> attackingPieces = [];
        HashSet<int> attackingBishopSquareColors = [];
        bool defenderHasNonKingPiece = false;
        for (int row = 0; row < 8; row++)
            for (int column = 0; column < 8; column++)
            {
                Square square = new(row, column);
                Piece piece = _engine.GetPiece(square);
                if (piece.IsEmpty || piece.Type == PieceType.King)
                    continue;
                if (piece.Side == attacker)
                {
                    attackingPieces.Add(piece.Type);
                    if (piece.Type == PieceType.Bishop)
                        attackingBishopSquareColors.Add((square.Row + square.Column) % 2);
                }
                else if (piece.Side == defender)
                    defenderHasNonKingPiece = true;
            }

        if (attackingPieces.Any(type => type is PieceType.Pawn or PieceType.Rook or PieceType.Queen))
            return true;
        int minorCount = attackingPieces.Count(type => type is PieceType.Bishop or PieceType.Knight);
        if (minorCount == 0)
            return false;
        if (defenderHasNonKingPiece)
            return true;
        if (minorCount == 1)
            return false;

        // Bishops on one square color cannot mate a lone king, even with several bishops.
        if (attackingPieces.All(type => type == PieceType.Bishop) && attackingBishopSquareColors.Count == 1)
            return false;

        return true;
    }

    private void UpdateClockDisplay()
    {
        if (_onlineMode)
        {
            _whiteClockLabel.Text = "--:--";
            _blackClockLabel.Text = "--:--";
            if (_whiteClockCard is not null) _whiteClockCard.BackColor = Color.FromArgb(39, 48, 55);
            if (_blackClockCard is not null) _blackClockCard.BackColor = Color.FromArgb(39, 48, 55);
            _whiteClockLabel.ForeColor = TextColor;
            _blackClockLabel.ForeColor = TextColor;
            return;
        }
        TimeSpan white = CurrentRemaining(Side.White);
        TimeSpan black = CurrentRemaining(Side.Black);
        if (white < TimeSpan.Zero) white = TimeSpan.Zero;
        if (black < TimeSpan.Zero) black = TimeSpan.Zero;
        _whiteClockLabel.Text = FormatClock(white);
        _blackClockLabel.Text = FormatClock(black);
        bool whiteActive = !_isReviewing && !_resignedSide.HasValue && !_timeoutOccurred && _engine.SideToMove == Side.White && _engine.GetResult() == GameResult.Ongoing;
        bool blackActive = !_isReviewing && !_resignedSide.HasValue && !_timeoutOccurred && _engine.SideToMove == Side.Black && _engine.GetResult() == GameResult.Ongoing;
        if (_whiteClockCard is not null) _whiteClockCard.BackColor = whiteActive ? Color.FromArgb(62, 78, 69) : Color.FromArgb(39, 48, 55);
        if (_blackClockCard is not null) _blackClockCard.BackColor = blackActive ? Color.FromArgb(62, 78, 69) : Color.FromArgb(39, 48, 55);
        _whiteClockLabel.ForeColor = white <= TimeSpan.FromSeconds(10) ? Color.FromArgb(255, 170, 148) : TextColor;
        _blackClockLabel.ForeColor = black <= TimeSpan.FromSeconds(10) ? Color.FromArgb(255, 170, 148) : TextColor;
    }

    private static string FormatClock(TimeSpan time)
        => time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}" : $"{(int)time.TotalMinutes}:{time.Seconds:00}";

    private void SetReviewMode(bool reviewing, int? requestedPly = null)
    {
        if (reviewing == _isReviewing)
        {
            if (reviewing && requestedPly.HasValue)
                SetReviewPly(requestedPly.Value);
            return;
        }
        if (reviewing)
        {
            if (_playedMoves.Count == 0)
                return;
            if (!_onlineMode && !_resignedSide.HasValue && !_timeoutOccurred && _engine.GetResult() == GameResult.Ongoing &&
                !SettleClockBeforeMove(_engine.SideToMove))
                return;
            StopClock();
            StopCaptureAnimation();
            _isReviewing = true;
            _reviewEngine = new ChessEngine();
            SetReviewPly(requestedPly ?? _playedMoves.Count);
        }
        else
        {
            _isReviewing = false;
            _reviewEngine = null;
            _reviewPly = 0;
            _selectedSquare = null;
            _legalTargets.Clear();
            _lastMove = _playedMoves.Count > 0 ? _playedMoves[^1].Move : null;
            _lastOpponentMove = _onlineMode && _onlineSeat.HasValue
                ? _playedMoves.Where(move => move.Side != _onlineSeat.Value).Select(move => (ChessMove?)move.Move).LastOrDefault()
                : null;
            if (!_onlineMode && !_resignedSide.HasValue && !_timeoutOccurred && _engine.GetResult() == GameResult.Ongoing)
                StartClockForCurrentTurn(captureTurnStart: false);
        }
        RefreshGame();
    }

    private void SetReviewPly(int ply)
    {
        if (!_isReviewing || _reviewEngine is null)
            return;
        _reviewPly = Math.Clamp(ply, 0, _playedMoves.Count);
        _reviewEngine.Reset();
        for (int i = 0; i < _reviewPly; i++)
            _reviewEngine.Play(_playedMoves[i].Move);
        _selectedSquare = null;
        _legalTargets.Clear();
        _lastMove = _reviewPly > 0 ? _playedMoves[_reviewPly - 1].Move : null;
        _lastOpponentMove = _onlineMode && _onlineSeat.HasValue
            ? _playedMoves.Take(_reviewPly).Where(move => move.Side != _onlineSeat.Value).Select(move => (ChessMove?)move.Move).LastOrDefault()
            : null;
        _syncingReviewControls = true;
        _reviewSeek.Maximum = Math.Max(1, _playedMoves.Count);
        _reviewSeek.Value = Math.Min(_reviewPly, _reviewSeek.Maximum);
        _syncingReviewControls = false;
        _reviewPositionLabel.Text = string.Format(T("ReplayPosition"), _reviewPly, _playedMoves.Count);
        RefreshGame();
    }

    private void UpdateReviewControls()
    {
        _syncingReviewControls = true;
        _reviewSeek.Maximum = Math.Max(1, _playedMoves.Count);
        _reviewSeek.Value = Math.Min(_reviewPly, _reviewSeek.Maximum);
        _syncingReviewControls = false;
        _reviewPositionLabel.Text = string.Format(T("ReplayPosition"), _reviewPly, _playedMoves.Count);
        bool canNavigate = _isReviewing && _playedMoves.Count > 0;
        _reviewSeek.Enabled = canNavigate;
        _reviewStartButton.Enabled = canNavigate && _reviewPly > 0;
        _reviewPreviousButton.Enabled = canNavigate && _reviewPly > 0;
        _reviewNextButton.Enabled = canNavigate && _reviewPly < _playedMoves.Count;
        _reviewEndButton.Enabled = canNavigate && _reviewPly < _playedMoves.Count;
    }

    private static string Glyph(Piece piece) => (piece.Side, piece.Type) switch
    {
        (Side.White, PieceType.King) => "♔",
        (Side.White, PieceType.Queen) => "♕",
        (Side.White, PieceType.Rook) => "♖",
        (Side.White, PieceType.Bishop) => "♗",
        (Side.White, PieceType.Knight) => "♘",
        (Side.White, PieceType.Pawn) => "♙",
        (Side.Black, PieceType.King) => "♚",
        (Side.Black, PieceType.Queen) => "♛",
        (Side.Black, PieceType.Rook) => "♜",
        (Side.Black, PieceType.Bishop) => "♝",
        (Side.Black, PieceType.Knight) => "♞",
        (Side.Black, PieceType.Pawn) => "♟",
        _ => ""
    };

    private static Color Blend(Color first, Color second, float amount)
        => Color.FromArgb(
            (int)(first.R * (1 - amount) + second.R * amount),
            (int)(first.G * (1 - amount) + second.G * amount),
            (int)(first.B * (1 - amount) + second.B * amount));

    private sealed record PlayedMove(ChessMove Move, Side Side, string Notation, TimeSpan WhiteBefore, TimeSpan BlackBefore);
    private sealed record TimeControlPreset(string Label, int Minutes, int IncrementSeconds)
    {
        public override string ToString() => Label;
    }

    private sealed class AspectBoard : Panel
    {
        private Bitmap? _rotationSnapshot;
        private float _rotationProgress;

        public AspectBoard()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        public bool IsRotationAnimating => _rotationSnapshot is not null;

        public Bitmap? CaptureBoardSnapshot()
        {
            if (Controls.Count == 0)
                return null;

            Control board = Controls[0];
            if (board.Width <= 0 || board.Height <= 0)
                return null;

            Bitmap snapshot = new(board.Width, board.Height);
            board.DrawToBitmap(snapshot, new Rectangle(Point.Empty, snapshot.Size));
            return snapshot;
        }

        public void BeginRotationAnimation(Bitmap snapshot)
        {
            EndRotationAnimation();
            if (Controls.Count == 0)
            {
                snapshot.Dispose();
                return;
            }

            _rotationSnapshot = snapshot;
            _rotationProgress = 0;
            Controls[0].Visible = false;
            Invalidate();
        }

        public void SetRotationProgress(float progress)
        {
            if (_rotationSnapshot is null)
                return;

            _rotationProgress = Math.Clamp(progress, 0F, 1F);
            Invalidate();
        }

        public void EndRotationAnimation()
        {
            if (_rotationSnapshot is null)
                return;

            _rotationSnapshot.Dispose();
            _rotationSnapshot = null;
            _rotationProgress = 0;
            if (Controls.Count > 0)
                Controls[0].Visible = true;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs eventArgs)
        {
            base.OnPaint(eventArgs);
            if (_rotationSnapshot is null || Controls.Count == 0)
                return;

            Rectangle boardBounds = Controls[0].Bounds;
            if (boardBounds.Width <= 0 || boardBounds.Height <= 0)
                return;

            float angle = _rotationProgress * 180F;
            double radians = angle * Math.PI / 180D;
            float cosine = (float)Math.Abs(Math.Cos(radians));
            float sine = (float)Math.Abs(Math.Sin(radians));
            float scale = Math.Min(
                boardBounds.Width / (boardBounds.Width * cosine + boardBounds.Height * sine),
                boardBounds.Height / (boardBounds.Height * cosine + boardBounds.Width * sine));

            Graphics graphics = eventArgs.Graphics;
            GraphicsState state = graphics.Save();
            graphics.SetClip(boardBounds);
            graphics.TranslateTransform(
                boardBounds.Left + boardBounds.Width / 2F,
                boardBounds.Top + boardBounds.Height / 2F);
            graphics.RotateTransform(angle);
            graphics.ScaleTransform(scale, scale);
            graphics.DrawImage(_rotationSnapshot,
                -boardBounds.Width / 2F,
                -boardBounds.Height / 2F,
                boardBounds.Width,
                boardBounds.Height);
            graphics.Restore(state);
        }

        protected override void OnResize(EventArgs eventArgs)
        {
            base.OnResize(eventArgs);
            LayoutSquareBoard();
        }

        protected override void OnLayout(LayoutEventArgs layoutEventArgs)
        {
            base.OnLayout(layoutEventArgs);
            LayoutSquareBoard();
        }

        private void LayoutSquareBoard()
        {
            if (Controls.Count == 0)
                return;

            Control board = Controls[0];
            Rectangle area = DisplayRectangle;
            int side = Math.Max(0, Math.Min(area.Width, area.Height));
            Rectangle squareBounds = new(
                area.Left + (area.Width - side) / 2,
                area.Top + (area.Height - side) / 2,
                side,
                side);
            if (board.Bounds != squareBounds)
                board.Bounds = squareBounds;
        }
    }

    private sealed class ChessSquareButton : Button
    {
        public string Glyph = "";
        public string CaptureGlyph = "";
        public Side? PieceSide;
        public Side? CaptureSide;
        public bool ShowTargetDot;
        public bool IsOpponentMoveMarker;
        public float CaptureProgress = 1F;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (ShowTargetDot)
            {
                float dotSize = Math.Max(10F, Math.Min(ClientSize.Width, ClientSize.Height) * .15F);
                using SolidBrush dotBrush = new(Color.FromArgb(105, 30, 35, 32));
                e.Graphics.FillEllipse(dotBrush,
                    (ClientSize.Width - dotSize) / 2F,
                    (ClientSize.Height - dotSize) / 2F,
                    dotSize,
                    dotSize);
            }
            if (Glyph.Length > 0)
                DrawPieceGlyph(e, Glyph, PieceSide, 255, 1F, 0F);

            if (CaptureGlyph.Length > 0 && CaptureProgress < 1F)
            {
                float progress = Math.Clamp(CaptureProgress, 0F, 1F);
                float diameter = Math.Min(ClientSize.Width, ClientSize.Height) * (.28F + progress * .58F);
                using Pen ring = new(Color.FromArgb((int)(150 * (1F - progress)), 255, 238, 177), Math.Max(1F, diameter * .045F));
                e.Graphics.DrawEllipse(ring,
                    (ClientSize.Width - diameter) / 2F,
                    (ClientSize.Height - diameter) / 2F,
                    diameter,
                    diameter);
                DrawPieceGlyph(e, CaptureGlyph, CaptureSide, (int)(255 * (1F - progress)), 1F - progress * .72F, progress * 34F);
            }

            if (IsOpponentMoveMarker)
            {
                Rectangle markerBounds = new(4, 4, Math.Max(0, ClientSize.Width - 9), Math.Max(0, ClientSize.Height - 9));
                using Pen marker = new(Color.FromArgb(190, 44, 117, 112), 2.4F);
                e.Graphics.DrawRectangle(marker, markerBounds);
            }
        }

        private void DrawPieceGlyph(PaintEventArgs e, string glyph, Side? side, int alpha, float scale, float rotation)
        {
            if (alpha <= 0 || scale <= 0)
                return;
            GraphicsState state = e.Graphics.Save();
            float centerX = ClientSize.Width / 2F;
            float centerY = ClientSize.Height / 2F;
            e.Graphics.TranslateTransform(centerX, centerY);
            e.Graphics.RotateTransform(rotation);
            e.Graphics.ScaleTransform(scale, scale);
            e.Graphics.TranslateTransform(-centerX, -centerY);

            using Font glyphFont = new("Segoe UI Symbol", Math.Max(20F, Math.Min(ClientSize.Width, ClientSize.Height) * .62F), FontStyle.Regular, GraphicsUnit.Point);
            using GraphicsPath path = new();
            RectangleF bounds = new(ClientSize.Width * .12F, ClientSize.Height * .04F, ClientSize.Width * .76F, ClientSize.Height * .88F);
            path.AddString(glyph, glyphFont.FontFamily, (int)FontStyle.Regular, e.Graphics.DpiY * glyphFont.Size / 72F, bounds,
                new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });

            bool whitePiece = side == Side.White;
            using SolidBrush shadowBrush = new(Color.FromArgb((int)(alpha * .28F), 18, 24, 25));
            using GraphicsPath shadowPath = (GraphicsPath)path.Clone();
            using Matrix shadowOffset = new();
            shadowOffset.Translate(1.5F, 2F);
            shadowPath.Transform(shadowOffset);
            e.Graphics.FillPath(shadowBrush, shadowPath);

            Color fillColor = whitePiece ? Color.FromArgb(255, 252, 241) : Color.FromArgb(30, 36, 41);
            Color outlineColor = whitePiece ? Color.FromArgb(116, 82, 57) : Color.FromArgb(231, 218, 193);
            using SolidBrush fill = new(Color.FromArgb(alpha, fillColor));
            using Pen outline = new(Color.FromArgb(alpha, outlineColor), 1.8F) { LineJoin = LineJoin.Round };
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(outline, path);
            e.Graphics.Restore(state);
        }
    }
}
