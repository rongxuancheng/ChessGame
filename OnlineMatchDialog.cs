namespace ChessGame;

internal sealed class OnlineMatchDialog : Form
{
    private readonly bool _isEnglish;
    private readonly TextBox _serverAddress = new();
    private readonly TextBox _roomCode = new();

    public string ServerAddress => _serverAddress.Text.Trim();
    public string RoomCode => _roomCode.Text.Trim().ToUpperInvariant();

    public OnlineMatchDialog(bool isEnglish, string serverAddress)
    {
        _isEnglish = isEnglish;
        Text = T("OnlineDialogTitle");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(24, 31, 38);
        ForeColor = Color.FromArgb(241, 239, 230);
        Font = new Font("Microsoft YaHei UI", 9.5F);
        ClientSize = new Size(470, 260);

        Label endpointLabel = MakeLabel(T("ServerAddress"), 20, 18, true);
        Label endpointHint = MakeLabel(T("ServerAddressHint"), 20, 43, false);
        endpointHint.ForeColor = Color.FromArgb(163, 174, 177);
        _serverAddress.SetBounds(20, 70, 430, 30);
        _serverAddress.Text = serverAddress;
        _serverAddress.Font = new Font("Segoe UI", 10F);
        _serverAddress.PlaceholderText = "https://your-worker.workers.dev";

        Label roomLabel = MakeLabel(T("RoomCode"), 20, 116, true);
        _roomCode.SetBounds(20, 143, 205, 30);
        _roomCode.CharacterCasing = CharacterCasing.Upper;
        _roomCode.MaxLength = 6;
        _roomCode.Font = new Font("Consolas", 12F, FontStyle.Bold);
        _roomCode.TextChanged += (_, _) =>
        {
            string filtered = new(_roomCode.Text.Where(character => "ABCDEFGHJKLMNPQRSTUVWXYZ23456789".Contains(character)).ToArray());
            if (_roomCode.Text != filtered)
            {
                int selection = _roomCode.SelectionStart;
                _roomCode.Text = filtered;
                _roomCode.SelectionStart = Math.Min(selection, filtered.Length);
            }
        };

        Button createButton = MakeButton(T("CreateRoom"), 20, 202, 132);
        createButton.BackColor = Color.FromArgb(190, 146, 73);
        createButton.Click += (_, _) =>
        {
            _roomCode.Text = OnlineChessClient.GenerateRoomCode();
            AcceptIfValid();
        };
        Button joinButton = MakeButton(T("JoinRoom"), 162, 202, 132);
        joinButton.Click += (_, _) => AcceptIfValid();
        Button cancelButton = MakeButton(T("Cancel"), 318, 202, 132);
        cancelButton.DialogResult = DialogResult.Cancel;
        AcceptButton = joinButton;
        CancelButton = cancelButton;
        Controls.AddRange([endpointLabel, endpointHint, _serverAddress, roomLabel, _roomCode, createButton, joinButton, cancelButton]);
    }

    private string T(string key) => UiLocalization.Get(key, _isEnglish);

    private Label MakeLabel(string text, int x, int y, bool bold)
        => new()
        {
            Text = text,
            AutoSize = true,
            Location = new Point(x, y),
            Font = new Font("Microsoft YaHei UI", bold ? 9.5F : 8.5F, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = Color.FromArgb(241, 239, 230)
        };

    private Button MakeButton(string text, int x, int y, int width)
        => new()
        {
            Text = text,
            Bounds = new Rectangle(x, y, width, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(48, 59, 67),
            ForeColor = Color.FromArgb(241, 239, 230),
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };

    private void AcceptIfValid()
    {
        if (!OnlineChessClient.IsValidServerAddress(ServerAddress))
        {
            MessageBox.Show(this, T("InvalidServerAddress"), T("OnlineDialogTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _serverAddress.Focus();
            return;
        }
        if (!OnlineChessClient.IsValidRoomCode(RoomCode))
        {
            MessageBox.Show(this, T("InvalidRoomCode"), T("OnlineDialogTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _roomCode.Focus();
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
