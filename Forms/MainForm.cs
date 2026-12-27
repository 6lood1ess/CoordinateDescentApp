using CoordinateDescentApp.Charting;
using CoordinateDescentApp.Models;
using CoordinateDescentApp.Presenters;
using CoordinateDescentApp.Services;
using CoordinateDescentApp.Theme;
using CoordinateDescentApp.Validators;
using CoordinateDescentApp.Views;
using GdiFont = System.Drawing.Font;

namespace CoordinateDescentApp.Forms {
  public class MainForm : Form, IMainView {
    private Panel _sidebar;
    private Panel _workspace;
    private Panel _chartCard;
    private Panel _tableCard;
    private Panel _hintPanel;
    private Panel _midSpacer;

    private TextBox _txtFunction;
    private TextBox _txtX0;
    private TextBox _txtY0;
    private TextBox _txtH;
    private TextBox _txtE;

    private DataGridView _gridSteps;
    private Label _lblMinimumValue;
    private Label _lblStatus;
    private OpenTKChart3D _chart3D;
    private NumericUpDown _numAnimSpeed;

    private Label _lblResultHeader;
    private Label _lblTableHeader;

    private Button _btnCalculate;
    private Button _btnStop;
    private Button _btnClear;
    private Button _btnStartAnim;
    private Button _btnPauseAnim;
    private Button _btnReplayAnim;

    private readonly MainPresenter _presenter;

    public MainForm() {
      BuildUi();

      var evaluator = new Function2DEvaluator();
      var validator = new InputValidator(evaluator);
      var solver = new CoordinateDescentSolver(evaluator);

      _presenter = new MainPresenter(this, validator, solver);
    }

    public string FunctionExpression => _txtFunction.Text;
    public string X0Text => _txtX0.Text;
    public string Y0Text => _txtY0.Text;
    public string StepText => _txtH.Text;
    public string EpsilonText => _txtE.Text;

    public event EventHandler CalculateRequested;
    public event EventHandler StopRequested;
    public event EventHandler ClearRequested;
    public event EventHandler StartAnimationRequested;
    public event EventHandler PauseAnimationRequested;
    public event EventHandler ReplayAnimationRequested;
    public event EventHandler AnimationSpeedChanged;

    public void Invoke(Action action) {
      if (InvokeRequired) BeginInvoke(action);
      else action();
    }

    public void ShowSteps(IEnumerable<CoordinateDescentStep> steps) {
      _gridSteps.Rows.Clear();

      foreach (var s in steps) {
        _gridSteps.Rows.Add(
          s.Number,
          s.X.ToString("F6"),
          s.Y.ToString("F6"),
          s.F.ToString("F6"));
      }
    }

    public void ShowMinimum(string minimumText) {
      var lines = minimumText.Split(
        new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

      if (lines.Length >= 4) {
        _lblMinimumValue.Text = string.Join(Environment.NewLine, lines.Take(3));
        _lblStatus.Text = string.Join(" ", lines.Skip(3));
      } else {
        _lblMinimumValue.Text = lines.Length > 0 ? lines[0] : string.Empty;
        _lblStatus.Text = lines.Length > 1 ? lines[1] : string.Empty;
      }

      _lblMinimumValue.ForeColor = AppTheme.Success;
      _lblStatus.ForeColor = AppTheme.TextSecondary;
    }

    public void ShowCancelledStatus(string statusText) {
      _lblMinimumValue.Text = statusText;
      _lblMinimumValue.ForeColor = AppTheme.Danger;
      _lblStatus.Text = string.Empty;
    }

    public void ClearSteps() {
      _gridSteps.Rows.Clear();
    }

    public void ClearMinimum() {
      _lblMinimumValue.Text = "—";
      _lblMinimumValue.ForeColor = AppTheme.Success;
      _lblStatus.Text = string.Empty;
    }

    public void ClearCancelledStatus() {
      _lblStatus.Text = string.Empty;
    }

    public void SetCalculatingState(bool calculating) {
      _btnCalculate.Enabled = !calculating;
      _btnStop.Enabled = calculating;
    }

    public void BuildChart3D(
      string expression,
      IReadOnlyList<CoordinateDescentStep> steps,
      double? minX,
      double? minY,
      bool hasMinimum) {

      _chart3D.SetExpression(expression);
      _chart3D.BuildChart(expression, steps, minX, minY, hasMinimum);
    }

    public void ShowError(string message) {
      MessageBox.Show(message, "Ошибка",
        MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    public void ShowInfo(string message) {
      MessageBox.Show(message, "Информация",
        MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void BuildUi() {
      this.SuspendLayout();

      this.Text = "Метод покоординатного спуска";

      this.AutoScaleMode = AutoScaleMode.Dpi;
      this.AutoScaleDimensions = new SizeF(96f, 96f);

      this.ClientSize = new Size(1500, 900);
      this.MinimumSize = new Size(1320, 800);
      this.StartPosition = FormStartPosition.CenterScreen;
      this.BackColor = AppTheme.Background;
      this.Font = AppTheme.FontRegular;

      _workspace = new Panel {
        Dock = DockStyle.Fill,
        Padding = new Padding(12),
        BackColor = AppTheme.Background,
        AutoScroll = false
      };
      this.Controls.Add(_workspace);

      _sidebar = new Panel {
        Dock = DockStyle.Left,
        Width = 380,
        BackColor = AppTheme.Sidebar,
        Padding = new Padding(0),
        AutoScroll = true
      };
      this.Controls.Add(_sidebar);

      BuildSidebar();
      BuildWorkspace();

      this.ResumeLayout(true);
    }

    private void BuildSidebar() {
      _sidebar.SuspendLayout();

      var content = new Panel {
        Location = new Point(0, 0),
        Width = _sidebar.Width,
        BackColor = AppTheme.Sidebar
      };
      _sidebar.Controls.Add(content);

      const int padLeft = 20;
      const int padRight = 20;
      const int padTop = 14;
      const int padBottom = 18;

      int innerWidth = Math.Max(100, _sidebar.Width - padLeft - padRight);
      int y = padTop;

      Label AddLabel(string text, GdiFont font, Color color,
        int topGap, int bottomGap) {
        var label = new Label {
          Text = text,
          Font = font,
          ForeColor = color,
          AutoSize = true,
          Location = new Point(padLeft, y + topGap),
          UseMnemonic = false
        };
        content.Controls.Add(label);
        y += topGap + label.PreferredSize.Height + bottomGap;
        return label;
      }

      TextBox AddField(string caption) {
        AddLabel(caption, AppTheme.FontBold, AppTheme.SidebarText, 0, 2);
        var textBox = new TextBox {
          Location = new Point(padLeft, y),
          Width = innerWidth,
          Font = AppTheme.FontRegular,
          BorderStyle = BorderStyle.FixedSingle
        };
        content.Controls.Add(textBox);
        y += textBox.PreferredHeight + 8;
        return textBox;
      }

      Button AddButton(string text, Color backColor, int topGap, int bottomGap = 0) {
        var button = new Button {
          Text = text,
          Location = new Point(padLeft, y + topGap),
          Width = innerWidth,
          Height = 42,
          FlatStyle = FlatStyle.Flat,
          BackColor = backColor,
          ForeColor = Color.White,
          Font = AppTheme.FontBold,
          Cursor = Cursors.Hand,
          UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = 0;
        content.Controls.Add(button);
        y += topGap + button.Height + bottomGap;
        return button;
      }

      var titleLabel = AddLabel("Метод покоординатного спуска", AppTheme.FontTitle,
        Color.White, 0, 2);

      AddLabel("Поиск минимума f(x, y)", AppTheme.FontRegular,
        AppTheme.SidebarText, 0, 10);

      _txtFunction = AddField("Функция f(x, y)");
      _txtFunction.Text = "(x - 2)^2 + (y - 1)^2";

      _txtX0 = AddField("Начальная координата x0");
      _txtX0.Text = "-3";

      _txtY0 = AddField("Начальная координата y0");
      _txtY0.Text = "4";

      _txtH = AddField("Шаг спуска h");
      _txtH.Text = "0,1";

      _txtE = AddField("Точность e");
      _txtE.Text = "0,0001";

      _btnCalculate = AddButton("Рассчитать", AppTheme.Accent, 8, 6);
      _btnCalculate.Click += (s, e) => CalculateRequested?.Invoke(this, EventArgs.Empty);

      _btnStop = AddButton("Остановить вычисление", AppTheme.Danger, 0, 6);
      _btnStop.Enabled = false;
      _btnStop.Click += (s, e) => StopRequested?.Invoke(this, EventArgs.Empty);

      _btnClear = AddButton("Очистить", Color.FromArgb(58, 68, 90), 0, 0);
      _btnClear.Click += (s, e) => {
        ClearRequested?.Invoke(this, EventArgs.Empty);
        _txtFunction.Clear();
        _txtX0.Clear();
        _txtY0.Clear();
        _txtH.Clear();
        _txtE.Clear();
      };

      AddLabel("Скорость анимации (точек/с)", AppTheme.FontBold,
        AppTheme.SidebarText, 14, 2);

      _numAnimSpeed = new NumericUpDown {
        Location = new Point(padLeft, y),
        Width = innerWidth,
        Minimum = 1,
        Maximum = 200,
        Value = 20,
        Font = AppTheme.FontRegular
      };
      _numAnimSpeed.ValueChanged += (s, e) => {
        _chart3D?.SetAnimationSpeed((int)_numAnimSpeed.Value);
        AnimationSpeedChanged?.Invoke(this, EventArgs.Empty);
      };
      content.Controls.Add(_numAnimSpeed);
      y += _numAnimSpeed.PreferredHeight + 8;

      _btnStartAnim = AddButton("Запустить анимацию", AppTheme.AccentHover, 6, 6);
      _btnStartAnim.Click += (s, e) => {
        StartAnimationRequested?.Invoke(this, EventArgs.Empty);
        _chart3D?.StartAnimation();
      };

      _btnPauseAnim = AddButton("Пауза / Продолжить", Color.FromArgb(58, 68, 90), 0, 6);
      _btnPauseAnim.Click += (s, e) => {
        PauseAnimationRequested?.Invoke(this, EventArgs.Empty);
        _chart3D?.PauseAnimation();
      };

      _btnReplayAnim = AddButton("Повтор", Color.FromArgb(58, 68, 90), 0, 0);
      _btnReplayAnim.Click += (s, e) => {
        ReplayAnimationRequested?.Invoke(this, EventArgs.Empty);
        _chart3D?.ReplayAnimation();
      };

      content.Height = y + padBottom;
      _sidebar.AutoScrollMinSize = new Size(0, content.Height + 2);

      void RelayoutSidebar() {
        int width = Math.Max(220, _sidebar.ClientSize.Width);
        content.Width = width;
        int padPx = Math.Max(1, titleLabel.Left);
        int fieldWidth = Math.Max(80, width - padPx * 2);
        foreach (Control c in content.Controls) {
          if (c is TextBox || c is Button || c is NumericUpDown) {
            c.Width = fieldWidth;
          }
        }
        _sidebar.AutoScrollMinSize = new Size(0, content.Height + 2);
      }

      _sidebar.Resize += (s, e) => RelayoutSidebar();
      _sidebar.ClientSizeChanged += (s, e) => RelayoutSidebar();

      _sidebar.ResumeLayout(true);
    }

    private void BuildWorkspace() {
      _workspace.SuspendLayout();

      _tableCard = CreateCard();
      _tableCard.Dock = DockStyle.Left;
      _tableCard.Width = 600;
      _tableCard.Padding = new Padding(16, 12, 16, 16);

      _lblTableHeader = new Label {
        Text = "Траектория спуска",
        Font = AppTheme.FontHeader,
        ForeColor = AppTheme.TextPrimary,
        Dock = DockStyle.Top,
        Height = 30,
        TextAlign = ContentAlignment.MiddleLeft
      };

      _gridSteps = new DataGridView {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        BackgroundColor = AppTheme.Card,
        BorderStyle = BorderStyle.None,
        GridColor = AppTheme.Border,
        Font = new GdiFont("Consolas", 9f, FontStyle.Regular),
        ScrollBars = ScrollBars.Vertical,
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle {
          BackColor = Color.FromArgb(240, 242, 246),
          ForeColor = AppTheme.TextPrimary,
          Font = new GdiFont("Segoe UI", 9f, FontStyle.Bold),
          SelectionBackColor = Color.FromArgb(240, 242, 246),
          SelectionForeColor = AppTheme.TextPrimary,
          Alignment = DataGridViewContentAlignment.MiddleCenter,
          WrapMode = DataGridViewTriState.False
        },
        DefaultCellStyle = new DataGridViewCellStyle {
          SelectionBackColor = Color.FromArgb(220, 235, 250),
          SelectionForeColor = AppTheme.TextPrimary,
          Alignment = DataGridViewContentAlignment.MiddleCenter,
          Padding = new Padding(2)
        },
        EnableHeadersVisualStyles = false
      };

      var colN = new DataGridViewTextBoxColumn {
        Name = "n", HeaderText = "n", FillWeight = 45f, MinimumWidth = 45
      };
      var colX = new DataGridViewTextBoxColumn {
        Name = "x", HeaderText = "x", FillWeight = 105f, MinimumWidth = 80
      };
      var colY = new DataGridViewTextBoxColumn {
        Name = "y", HeaderText = "y", FillWeight = 105f, MinimumWidth = 80
      };
      var colF = new DataGridViewTextBoxColumn {
        Name = "f", HeaderText = "f(x, y)", FillWeight = 130f, MinimumWidth = 100
      };
      colN.SortMode = DataGridViewColumnSortMode.NotSortable;
      colX.SortMode = DataGridViewColumnSortMode.NotSortable;
      colY.SortMode = DataGridViewColumnSortMode.NotSortable;
      colF.SortMode = DataGridViewColumnSortMode.NotSortable;

      _gridSteps.Columns.AddRange(colN, colX, colY, colF);
      _gridSteps.ColumnHeadersHeight = 34;
      _gridSteps.RowTemplate.Height = 27;

      var resultPanel = new Panel {
        Dock = DockStyle.Bottom,
        Height = 132,
        BackColor = AppTheme.Card,
        Padding = new Padding(0, 8, 0, 0)
      };

      _lblResultHeader = new Label {
        Text = "Найденный минимум",
        Font = AppTheme.FontBold,
        ForeColor = AppTheme.TextSecondary,
        Dock = DockStyle.Top,
        Height = 22,
        TextAlign = ContentAlignment.MiddleLeft
      };

      _lblMinimumValue = new Label {
        Text = "—",
        Font = new GdiFont("Consolas", 10f, FontStyle.Bold),
        ForeColor = AppTheme.Success,
        Dock = DockStyle.Top,
        Height = 72,
        TextAlign = ContentAlignment.MiddleLeft,
        AutoEllipsis = false
      };

      _lblStatus = new Label {
        Text = string.Empty,
        Font = AppTheme.FontRegular,
        ForeColor = AppTheme.TextSecondary,
        Dock = DockStyle.Top,
        Height = 22,
        TextAlign = ContentAlignment.MiddleLeft
      };

      resultPanel.Controls.Add(_lblStatus);
      resultPanel.Controls.Add(_lblMinimumValue);
      resultPanel.Controls.Add(_lblResultHeader);

      _tableCard.Controls.Add(_gridSteps);
      _tableCard.Controls.Add(_lblTableHeader);
      _tableCard.Controls.Add(resultPanel);

      _midSpacer = new Panel {
        Dock = DockStyle.Left,
        Width = 16,
        BackColor = AppTheme.Background
      };

      _chartCard = CreateCard();
      _chartCard.Dock = DockStyle.Fill;
      _chartCard.Padding = new Padding(16, 12, 16, 16);

      var lblChartHeader = new Label {
        Text = "3D-график функции и маршрут спуска",
        Font = AppTheme.FontHeader,
        ForeColor = AppTheme.TextPrimary,
        Dock = DockStyle.Top,
        Height = 44,
        TextAlign = ContentAlignment.MiddleLeft
      };

      _hintPanel = new Panel {
        Dock = DockStyle.Bottom,
        Height = 46,
        BackColor = Color.FromArgb(248, 249, 252),
        Padding = new Padding(10, 4, 10, 4)
      };

      var lblHintLeft = new Label {
        Text = "ЛКМ + перетаскивание — вращение",
        Font = AppTheme.FontHint,
        ForeColor = AppTheme.TextSecondary,
        Dock = DockStyle.Top,
        Height = 19,
        AutoSize = false,
        TextAlign = ContentAlignment.MiddleLeft,
        UseMnemonic = false
      };

      var lblHintRight = new Label {
        Text = "Колесо мыши — масштаб",
        Font = AppTheme.FontHint,
        ForeColor = AppTheme.TextSecondary,
        Dock = DockStyle.Top,
        Height = 19,
        AutoSize = false,
        TextAlign = ContentAlignment.MiddleLeft,
        UseMnemonic = false
      };

      _hintPanel.Controls.Add(lblHintRight);
      _hintPanel.Controls.Add(lblHintLeft);

      _chart3D = new OpenTKChart3D {
        Dock = DockStyle.Fill
      };
      _chart3D.SetAnimationSpeed(20);

      _chartCard.Controls.Add(_chart3D);
      _chartCard.Controls.Add(lblChartHeader);
      _chartCard.Controls.Add(_hintPanel);

      _workspace.Controls.Add(_chartCard);
      _workspace.Controls.Add(_midSpacer);
      _workspace.Controls.Add(_tableCard);

      _workspace.Resize += (s, e) => LayoutWorkspace();
      LayoutWorkspace();

      _workspace.ResumeLayout(true);
    }

    private void LayoutWorkspace() {
      if (_tableCard == null || _midSpacer == null || _workspace == null) return;

      float scale = DeviceDpi > 0 ? DeviceDpi / 96f : 1f;
      int available = _workspace.ClientSize.Width - _workspace.Padding.Horizontal;
      int spacer = _midSpacer.Width;

      int minChart = (int)Math.Round(400 * scale);
      int minTable = (int)Math.Round(460 * scale);
      int desiredTable = (int)Math.Round(560 * scale);

      int tableWidth = desiredTable;
      if (available - spacer - tableWidth < minChart) {
        tableWidth = Math.Max(minTable, available - spacer - minChart);
      }

      tableWidth = Math.Clamp(tableWidth, 1, Math.Max(1, available - spacer));
      _tableCard.Width = tableWidth;
    }

    protected override void OnShown(EventArgs e) {
      base.OnShown(e);
      LayoutWorkspace();
    }

    private Panel CreateCard() {
      var panel = new Panel {
        BackColor = AppTheme.Card,
        Padding = new Padding(16)
      };

      panel.Paint += (s, e) => {
        var p = (Panel)s;
        using (var pen = new Pen(AppTheme.Border, 1)) {
          e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        }
      };

      return panel;
    }
  }
}
