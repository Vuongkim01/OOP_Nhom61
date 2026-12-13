using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using TamQuoc.Infrastructure;

namespace TamQuoc.DebugMenu
{
    internal sealed class MenuForm : Form
    {
        private readonly DebugClient client = new DebugClient();
        private readonly Label connection = new Label { AutoSize = true, ForeColor = Color.Firebrick, Text = "Đang tìm game…" };
        private readonly Label state = new Label { AutoSize = true, Text = "Chưa có trạng thái game" };
        private readonly ComboBox player = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 135 };
        private readonly NumericUpDown supply = new NumericUpDown { Minimum = 0, Maximum = 20, Width = 65 };
        private readonly NumericUpDown slot = new NumericUpDown { Minimum = 1, Maximum = 5, Width = 55 };
        private readonly TextBox cardId = new TextBox { Width = 90, CharacterCasing = CharacterCasing.Upper };
        private readonly TextBox search = new TextBox { Width = 260, PlaceholderText = "Tìm mã / tên thẻ (H005, W001...)" };
        private readonly ListView catalog = List("Mã", "Tên", "Loại", "Giá", "Tướng sở hữu");
        private readonly ListView shop = List("Ô", "Mã", "Tên", "Giá");
        private readonly ComboBox hand = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 310 };
        private readonly ComboBox board = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 310 };
        private readonly NumericUpDown boardSlot = new NumericUpDown { Minimum = 1, Maximum = 5, Width = 55 };
        private readonly CheckBox paused = new CheckBox { Text = "Tạm dừng AI", AutoSize = true };
        private readonly Label balances = new Label { AutoSize = true };
        private readonly RichTextBox log = new RichTextBox { ReadOnly = true, Dock = DockStyle.Fill, BackColor = Color.FromArgb(245, 247, 249) };
        private readonly FlowLayoutPanel actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Enabled = false };
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1000 };
        private DebugReply snapshot;
        private DebugCard[] cards = Array.Empty<DebugCard>();
        private bool busy, updating;
        private string lastConnectionError;
        private Button connect;

        public MenuForm()
        {
            Text = "Tam Quốc · Menu chỉnh game";
            Size = new Size(1120, 850); MinimumSize = new Size(950, 720);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10);
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(12) };
            for (int i = 0; i < 4; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
            Controls.Add(root);
            var connectionRow = Row(Label("Tự động kết nối game trên máy"));
            connect = Button("Tìm lại game", Connect);
            connectionRow.Controls.Add(connect);
            connectionRow.Controls.Add(connection); root.Controls.Add(connectionRow);
            root.Controls.Add(state);
            player.Items.AddRange(new object[] { "Người chơi", "Máy PvE" }); player.SelectedIndex = 0;
            actions.Controls.AddRange(new Control[] { Label("Áp dụng cho"), player, Label("Lương"), supply,
                Button("Đặt số đã nhập", () => Send("supply", value: (int)supply.Value)),
                Button("Đặt thành 20", () => Send("supply", value: 20)),
                Button("Tạo kịch bản vòng 10", () => Send("round10")), paused, balances });
            root.Controls.Add(actions);
            var hints = Label("Mở TamQuoc.exe bản thường là menu tự kết nối. Chọn thao tác để thay đổi ngay. Kịch bản vòng 10 tạo trận thử mới, AI tạm dừng. Ô sân 1–2: trước, 3–5: sau.");
            hints.MaximumSize = new Size(1050, 0); root.Controls.Add(hints);

            var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55)); columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(Row(Label("Danh mục"), search)); left.Controls.Add(catalog);
            left.Controls.Add(Row(Label("Mã thẻ"), cardId, Label("→ ô shop"), slot, Button("Đưa vào cửa hàng", () => Send("put_shop", id: cardId.Text.Trim()))));
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(Label("Cửa hàng của bên đang chọn")); right.Controls.Add(shop);
            right.Controls.Add(Row(Button("Mua ô đã chọn", () => Send("buy")), Button("Roll · 1 lương", () => Send("roll")), Button("Sẵn sàng", () => Send("ready"))));
            columns.Controls.Add(left); columns.Controls.Add(right); root.Controls.Add(columns);
            var realRules = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            realRules.Controls.AddRange(new Control[] { Label("Lá trên tay"), hand, Label("Ô sân"), boardSlot,
                Button("Đưa lên sân", () => Send("deploy", source: Selected(hand)?.instanceId, useBoardSlot: true)),
                Label("Tướng trên sân"), board, Button("Gắn vũ khí đang chọn", () => Send("equip", source: Selected(hand)?.instanceId, target: Selected(board)?.instanceId)) });
            root.Controls.Add(realRules); root.Controls.Add(log);
            player.SelectedIndexChanged += (_, __) => UpdatePlayer();
            search.TextChanged += (_, __) => FilterCards();
            catalog.SelectedIndexChanged += (_, __) => { if (catalog.SelectedItems.Count > 0) cardId.Text = catalog.SelectedItems[0].Text; };
            shop.SelectedIndexChanged += (_, __) => { if (shop.SelectedItems.Count > 0) slot.Value = int.Parse(shop.SelectedItems[0].Text); };
            paused.CheckedChanged += async (_, __) => { if (!updating) await Send("pause_ai", value: paused.Checked ? 1 : 0); };
            timer.Tick += async (_, __) => { if (!busy) { if (client.Connected) await Perform(new DebugRequest { op = "status" }, false); else await Connect(); } };
            timer.Start();
            FormClosed += (_, __) => { timer.Stop(); client.Dispose(); };
            Shown += async (_, __) => await Connect();
            Write("Mở Builds/Windows/TamQuoc.exe rồi chọn thao tác. Menu tự tìm game và tự kết nối lại khi game được mở lại.", true);
        }

        private static ListView List(params string[] names)
        {
            var list = new ListView { View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, Dock = DockStyle.Fill };
            foreach (string name in names) list.Columns.Add(name, name == "Tên" ? 200 : 80);
            return list;
        }
        private static Label Label(string text) => new Label { Text = text, AutoSize = true, Margin = new Padding(5, 7, 5, 3) };
        private static FlowLayoutPanel Row(params Control[] controls)
        { var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true }; row.Controls.AddRange(controls); return row; }
        private static Button Button(string text, Func<Task> action)
        { var b = new Button { Text = text, AutoSize = true, Padding = new Padding(3), Margin = new Padding(3) }; b.Click += async (_, __) => await action(); return b; }
        private static DebugCard Selected(ComboBox combo) => (combo.SelectedItem as CardItem)?.Card;
        private sealed class CardItem
        {
            public DebugCard Card;
            public override string ToString() => (Card.slot + 1) + ": " + Card.id + " · " + Card.name + (string.IsNullOrEmpty(Card.weaponId) ? "" : " [" + Card.weaponId + "]") + (Card.usableFromRound > 0 ? " (dùng vòng " + Card.usableFromRound + ")" : "");
        }
        private async Task Connect()
        {
            if (busy) return;
            busy = true; connect.Enabled = false;
            try
            {
                var session = await client.ConnectToRunningGame();
                connection.Text = "Đã kết nối game · PID " + session.ProcessId; connection.ForeColor = Color.DarkGreen;
                var reply = await client.Send(new DebugRequest { op = "catalog" });
                cards = reply.catalog ?? Array.Empty<DebugCard>(); FilterCards(); Apply(reply);
                lastConnectionError = null;
                Write("Đã tự kết nối game. Các nút đã sẵn sàng.", true);
            }
            catch (Exception ex) { Disconnect(ex.Message); }
            finally { busy = false; connect.Enabled = true; actions.Enabled = client.Connected; }
        }
        private Task Send(string op, int value = -1, string id = null, string source = null, string target = null, bool useBoardSlot = false)
            => Perform(new DebugRequest { op = op, player = player.SelectedIndex, value = value, cardId = id, sourceId = source, targetId = target,
                slot = (int)(useBoardSlot ? boardSlot.Value : slot.Value) - 1 }, true);
        private async Task Perform(DebugRequest request, bool feedback)
        {
            if (busy) { if (feedback) Write("Đang chờ phản hồi lệnh trước.", false); return; }
            if (!client.Connected) { if (feedback) Write("Chưa kết nối game.", false); return; }
            busy = true; actions.Enabled = false;
            try { var reply = await client.Send(request); Apply(reply); if (feedback || !reply.ok) Write(reply.message, reply.ok); }
            catch (Exception ex) { Disconnect("Mất kết nối: " + ex.Message); }
            finally { busy = false; actions.Enabled = client.Connected; }
        }
        private void Apply(DebugReply reply)
        {
            snapshot = reply;
            state.Text = reply.hasBattle ? "Vòng " + reply.round + " · " + reply.phase + " · " + (reply.firstPlayer == 0 ? "Người chơi" : "Máy") + " đi trước · Kho chung " + reply.reserve : "Đã kết nối · Chưa vào trận";
            updating = true; paused.Checked = reply.aiPaused; updating = false;
            balances.Text = reply.players == null ? "" : string.Join(" | ", reply.players.Select(p => (p.id == 0 ? "Bạn: " : "Máy: ") + p.supply + "/20" + (p.ready ? " · Sẵn sàng" : "")));
            UpdatePlayer();
        }
        private void UpdatePlayer()
        {
            var p = snapshot?.players?.FirstOrDefault(x => x.id == player.SelectedIndex);
            int selectedShop = (int)slot.Value - 1;
            shop.BeginUpdate(); shop.Items.Clear();
            if (p != null) foreach (var c in p.shop ?? Array.Empty<DebugCard>())
            { var row = shop.Items.Add((c.slot + 1).ToString()); row.SubItems.Add(c.id ?? ""); row.SubItems.Add(c.name ?? ""); row.SubItems.Add(string.IsNullOrEmpty(c.id) ? "" : c.cost.ToString()); if (c.slot == selectedShop) row.Selected = true; }
            shop.EndUpdate(); Fill(hand, p?.hand); Fill(board, p?.board);
        }
        private static void Fill(ComboBox combo, DebugCard[] values)
        {
            values = values ?? Array.Empty<DebugCard>();
            // Status polling must not close an open dropdown or disturb its current selection.
            if (combo.Items.Count == values.Length && combo.Items.Cast<CardItem>().Select(i => i.Card.instanceId + ":" + i.Card.weaponId + ":" + i.Card.slot + ":" + i.Card.usableFromRound)
                .SequenceEqual(values.Select(c => c.instanceId + ":" + c.weaponId + ":" + c.slot + ":" + c.usableFromRound))) return;
            string id = Selected(combo)?.instanceId;
            combo.BeginUpdate(); combo.Items.Clear();
            foreach (var card in values ?? Array.Empty<DebugCard>()) combo.Items.Add(new CardItem { Card = card });
            int index = Array.FindIndex(values ?? Array.Empty<DebugCard>(), c => c.instanceId == id);
            if (combo.Items.Count > 0) combo.SelectedIndex = Math.Max(0, index);
            combo.EndUpdate();
        }
        private void FilterCards()
        {
            string query = search.Text.Trim(); catalog.BeginUpdate(); catalog.Items.Clear();
            foreach (var c in cards.Where(c => (c.id + " " + c.name).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0))
            { var row = catalog.Items.Add(c.id); row.SubItems.Add(c.name); row.SubItems.Add(c.type); row.SubItems.Add(c.cost.ToString()); row.SubItems.Add(c.characterId ?? ""); }
            catalog.EndUpdate();
        }
        private void Disconnect(string reason)
        { client.Dispose(); actions.Enabled = false; connection.Text = "Đang chờ game…"; connection.ForeColor = Color.Firebrick; state.Text = "Sẽ tự kết nối khi game sẵn sàng"; if (lastConnectionError != reason) Write(reason, false); lastConnectionError = reason; }
        private void Write(string text, bool ok)
        {
            log.SelectionStart = log.TextLength; log.SelectionColor = ok ? Color.DarkGreen : Color.Firebrick;
            log.AppendText(DateTime.Now.ToString("HH:mm:ss") + " · " + text + Environment.NewLine); log.ScrollToCaret();
        }
    }
}
