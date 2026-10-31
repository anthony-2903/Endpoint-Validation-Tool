// Appta Scanner v1.6.14. Native .NET Framework Windows Forms application.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EndpointReadinessScanner {
  #region Baseline models

  /// <summary>Regla reutilizable para software o servicios requeridos.</summary>
  public class Rule {
    public string Name { get; set; }
    public string ServiceName { get; set; }
    public List<string> ServiceNames { get; set; }
    public List<string> ServiceDisplayNames { get; set; }
    public List<string> RegistryInstallKeys { get; set; }
    public List<string> ServiceExecutableNames { get; set; }
    public bool Required { get; set; }
    public string MinimumVersion { get; set; }
    public string DetectionKind { get; set; }
    public List<string> DisplayNamePatterns { get; set; }
  }

  /// <summary>Miembros permitidos del grupo local Administradores.</summary>
  public class AdminRule { public List<string> AllowedMembers { get; set; } }

  /// <summary>Parámetros esperados para BitLocker.</summary>
  public class BitLockerRule { public bool Required { get; set; } public int MinimumEncryptionPercentage { get; set; } public bool RequireProtection { get; set; } }

  /// <summary>Edición y nivel mínimo de Windows aprobado.</summary>
  public class WindowsRule { public string Edition { get; set; } public string MinimumBuild { get; set; } public int MinimumUBR { get; set; } public List<string> ApprovedKB { get; set; } }

  /// <summary>Determina si el equipo debe estar al día y sin reinicio pendiente.</summary>
  public class WindowsUpdateRule { public bool Required { get; set; } public bool RequireNoPendingUpdates { get; set; } public bool RequireNoReboot { get; set; } public string UpdateSource { get; set; } public bool Online { get; set; } public bool RequireFreshCatalog { get; set; } }

  /// <summary>Define la red Wi-Fi corporativa requerida.</summary>
  public class CorporateWifiRule { public bool Required { get; set; } public string Ssid { get; set; } public List<string> AlternativeSsids { get; set; } public List<string> AllowUnencryptedSsids { get; set; } public bool RequireSecurity { get; set; } public bool RequireOneX { get; set; } public string ProfileName { get; set; } }

  /// <summary>Archivo Baseline.json deserializado para el escaneo.</summary>
  public class Baseline {
    public string BaselineVersion { get; set; }
    public bool RequireCorporateStandard { get; set; }
    public int ScanTimeoutSeconds { get; set; }
    public AdminRule LocalAdministrators { get; set; }
    public BitLockerRule BitLocker { get; set; }
    public List<Rule> SecurityAgents { get; set; }
    public List<Rule> RequiredSoftware { get; set; }
    public WindowsRule Windows { get; set; }
    public WindowsUpdateRule WindowsUpdate { get; set; }
    public CorporateWifiRule CorporateWifi { get; set; }
  }

  /// <summary>Datos de identificación recopilados localmente del equipo.</summary>
  public class Device {
    public string Hostname;
    public string User;
    public string Domain;
    public string Manufacturer;
    public string Model;
    public string Serial;
    public string SystemType; // Laptop / Desktop / Mini PC / Workstation
    public string ValidationDate;
    public string Windows;
    public string Version;
    public string Build;
    public int UBR;
  }

  /// <summary>Información de software detectado en el sistema.</summary>
  public class SoftwareInfo {
    public string DisplayName { get; set; }
    public string DisplayVersion { get; set; }
    public string InstallLocation { get; set; }
  }

  /// <summary>Resultado visible y exportable de un control.</summary>
  public class ScanResult {
    public string Name { get; set; }
    public bool Critical { get; set; }
    public string Status { get; set; }
    public string Expected { get; set; }
    public string Detected { get; set; }
    public string Problem { get; set; }
    public string Action { get; set; }
    public string EvaluatedAt { get; set; }
    public string Icon { get { return Status == "OK" ? "✓" : Status == "FALLA" ? "✕" : Status == "ADVERTENCIA" ? "!" : "?"; } }
  }

  #endregion

  #region Custom UI Controls

  public class HeaderPanel : Panel {
    public HeaderPanel() {
      DoubleBuffered = true;
      SetStyle(ControlStyles.ResizeRedraw, true);
      BackColor = Color.FromArgb(15, 23, 42);
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
      Rectangle rect = ClientRectangle;
      if (rect.Width <= 0 || rect.Height <= 0) return;
      using (LinearGradientBrush b = new LinearGradientBrush(rect, Color.FromArgb(15, 23, 42), Color.FromArgb(30, 58, 138), LinearGradientMode.Horizontal)) {
        e.Graphics.FillRectangle(b, rect);
      }
    }
    protected override void OnPaint(PaintEventArgs e) {
      base.OnPaint(e);
      if (Width <= 0 || Height <= 0) return;
      using (Pen p = new Pen(Color.FromArgb(59, 130, 246), 2)) {
        e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1);
      }
    }
  }

  public class RoundedPanel : Panel {
    public int CornerRadius = 10;
    public Color BorderColor = Color.FromArgb(226, 232, 240);
    public RoundedPanel() { DoubleBuffered = true; Padding = new Padding(1); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (Width > 1 && Height > 1) using (var p = PathFor(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius)) Region = new Region(p); }
    protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (var path = PathFor(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius)) using (var brush = new SolidBrush(BackColor)) { e.Graphics.FillPath(brush, path); } }
    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (var path = PathFor(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius)) using (var pen = new Pen(BorderColor)) { e.Graphics.DrawPath(pen, path); } }
    static GraphicsPath PathFor(Rectangle box, int r) { var p = new GraphicsPath(); r = Math.Min(r, Math.Min(box.Width, box.Height) / 2); if (box.Width <= 0 || box.Height <= 0) return p; p.AddArc(box.Left, box.Top, r * 2, r * 2, 180, 90); p.AddArc(box.Right - r * 2, box.Top, r * 2, r * 2, 270, 90); p.AddArc(box.Right - r * 2, box.Bottom - r * 2, r * 2, r * 2, 0, 90); p.AddArc(box.Left, box.Bottom - r * 2, r * 2, r * 2, 90, 90); p.CloseFigure(); return p; }
  }

  public class RoundedButton : Button {
    public int CornerRadius = 8;
    public RoundedButton() { FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; BackColor = Color.FromArgb(37, 99, 235); ForeColor = Color.White; DoubleBuffered = true; Cursor = Cursors.Hand; }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (Width > 1 && Height > 1) using (var p = Path()) Region = new Region(p); }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (var p = Path()) { using (var b = new SolidBrush(Enabled ? BackColor : Color.FromArgb(226, 232, 240))) e.Graphics.FillPath(b, p); } TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : Color.DimGray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
    GraphicsPath Path() { var r = new Rectangle(0, 0, Width - 1, Height - 1); int c = Math.Min(CornerRadius, Math.Min(r.Width, r.Height) / 2); var p = new GraphicsPath(); if (r.Width <= 0 || r.Height <= 0) return p; p.AddArc(r.Left, r.Top, c * 2, c * 2, 180, 90); p.AddArc(r.Right - c * 2, r.Top, c * 2, c * 2, 270, 90); p.AddArc(r.Right - c * 2, r.Bottom - c * 2, c * 2, c * 2, 0, 90); p.AddArc(r.Left, r.Bottom - c * 2, c * 2, c * 2, 90, 90); p.CloseFigure(); return p; }
  }

  public class PercentageProgressBar : Control {
    private int percent = 0;
    public int Value {
      get { return percent; }
      set { percent = Math.Max(0, Math.Min(100, value)); Invalidate(); }
    }
    public PercentageProgressBar() {
      DoubleBuffered = true;
      Height = 22;
    }
    protected override void OnPaint(PaintEventArgs e) {
      base.OnPaint(e);
      e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
      e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

      Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
      int corner = 8;
      using (GraphicsPath path = PathFor(rect, corner)) {
        using (SolidBrush trackBrush = new SolidBrush(Color.FromArgb(226, 232, 240))) {
          e.Graphics.FillPath(trackBrush, path);
        }

        int fillWidth = (int)(rect.Width * (percent / 100.0));
        if (fillWidth > 4) {
          Rectangle fillRect = new Rectangle(0, 0, fillWidth, Height - 1);
          using (GraphicsPath fillPath = PathFor(fillRect, corner))
          using (LinearGradientBrush fillBrush = new LinearGradientBrush(fillRect, Color.FromArgb(37, 99, 235), Color.FromArgb(59, 130, 246), LinearGradientMode.Horizontal)) {
            e.Graphics.FillPath(fillBrush, fillPath);
          }
        }

        using (Pen borderPen = new Pen(Color.FromArgb(203, 213, 225))) {
          e.Graphics.DrawPath(borderPen, path);
        }

        string text = percent + "%";
        using (Font font = new Font("Segoe UI", 9f, FontStyle.Bold))
        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) {
          Rectangle textRect = new Rectangle(0, 0, Width, Height);
          Color textColor = percent > 52 ? Color.White : Color.FromArgb(30, 41, 59);
          using (SolidBrush textBrush = new SolidBrush(textColor)) {
            e.Graphics.DrawString(text, font, textBrush, textRect, sf);
          }
        }
      }
    }
    static GraphicsPath PathFor(Rectangle box, int r) {
      var p = new GraphicsPath();
      r = Math.Min(r, Math.Min(box.Width, box.Height) / 2);
      if (box.Width <= 0 || box.Height <= 0) return p;
      p.AddArc(box.Left, box.Top, r * 2, r * 2, 180, 90);
      p.AddArc(box.Right - r * 2, box.Top, r * 2, r * 2, 270, 90);
      p.AddArc(box.Right - r * 2, box.Bottom - r * 2, r * 2, r * 2, 0, 90);
      p.AddArc(box.Left, box.Bottom - r * 2, r * 2, r * 2, 90, 90);
      p.CloseFigure();
      return p;
    }
  }

  #endregion

  static class Program {
    [STAThread]
    static void Main() {
      string accessDenied = StartupAccess.GetDenialReason();
      if (accessDenied != null) {
        MessageBox.Show(accessDenied, "Acceso denegado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }
      try {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
        using (var session = new OperatorSession(new SupabaseAuthTransport())) {
          using (var login = new OperatorLoginForm(session)) {
            if (login.ShowDialog() != DialogResult.OK) return;
          }
          Application.Run(new ScannerForm(session));
        }
      } catch (Exception ex) {
        try { File.AppendAllText(Path.Combine(EvidenceStore.DefaultRoot(), "Logs", "StartupErrors.log"), DateTime.Now.ToString("s") + " " + ex + Environment.NewLine); } catch { }
        MessageBox.Show("No se pudo iniciar Appta Scanner. Revise Logs\\StartupErrors.log.\r\n\r\n" + ex.Message, "Error de inicio", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }
  }

  public class ScannerForm : Form {
    private const string Version = SecurityPolicy.Version;

    // Estado de la ejecución.
    private string root;
    private string storageRoot = EvidenceStore.DefaultRoot();
    private string evidenceFolder;
    private Device device;
    private Baseline baseline;
    private DateTime started;
    private string baselineSnapshot;
    private string pdfPath;
    private bool completeScan;
    private bool isScanning;
    private bool evidenceReady;
    private int revalidations;
    private int selectedIndex = -1;
    private readonly List<ScanResult> results = new List<ScanResult>();
    private readonly ScanVoiceAnnouncer voice;
    private OperatorSession operatorSession;
    private OperatorIdentity scanOperator;
    private string scanId;
    private readonly Button logout = new Button();

    // Controles principales de la interfaz.
    private readonly HeaderPanel header = new HeaderPanel();
    private readonly Panel info = new Panel();
    private readonly SplitContainer body = new SplitContainer();
    private readonly Panel bottom = new Panel();
    private readonly FlowLayoutPanel grid = new FlowLayoutPanel();
    private readonly ControlDetailsView details = new ControlDetailsView();
    private readonly PercentageProgressBar progressBar = new PercentageProgressBar();
    private readonly Label progressText = new Label();
    private readonly Label loadingBadge = new Label();
    private readonly System.Windows.Forms.Timer loadingTimer = new System.Windows.Forms.Timer();
    private readonly Label finalLabel = new Label();
    private readonly Button scan = new RoundedButton();
    private readonly Button evidence = new RoundedButton();
    private readonly Button copySummary = new RoundedButton();
    private readonly Button revalidate = new RoundedButton();
    private readonly Button openPdf = new RoundedButton();

    // Las 8 mini-tarjetas contenedoras
    private readonly List<RoundedPanel> miniCards = new List<RoundedPanel>();
    private readonly Label deviceHost = new Label();
    private readonly Label deviceManufacturer = new Label();
    private readonly Label deviceModel = new Label();
    private readonly Label deviceSystemType = new Label();
    private readonly Label deviceUser = new Label();
    private readonly Label deviceSerial = new Label();
    private readonly Label deviceWindows = new Label();
    private readonly Label deviceDate = new Label();
    private int loadingFrame;

    internal ScannerForm(OperatorSession session) : this() {
      operatorSession = session;
      if (session == null || session.Identity == null) throw new InvalidOperationException("Debe iniciar sesión antes de abrir el escáner.");
      Text += " | " + session.Identity.Email;
      progressText.Text = "Operador: " + session.Identity.Email + " · Listo para iniciar.";
    }

    public ScannerForm() {
      voice = new ScanVoiceAnnouncer(message => Log("VOZ: " + message));
      FormClosed += (s, e) => voice.Dispose();
      root = Path.GetDirectoryName(Application.ExecutablePath);
      Text = "Appta Scanner v" + Version;
      using (var stream = typeof(ScannerForm).Assembly.GetManifestResourceStream("EndpointReadinessScanner.AppIcon.ico")) {
        if (stream == null) throw new InvalidOperationException("No se encontró el icono integrado de Appta Scanner.");
        using (var resourceIcon = new Icon(stream)) {
          var windowIcon = (Icon)resourceIcon.Clone();
          Icon = windowIcon;
          Disposed += (s, e) => windowIcon.Dispose();
        }
      }
      Size = new Size(1100, 780);
      MinimumSize = new Size(880, 620);
      StartPosition = FormStartPosition.CenterScreen;
      BackColor = Color.FromArgb(248, 250, 252);
      Font = new Font("Segoe UI", 9);
      AutoScaleMode = AutoScaleMode.Dpi;

      loadingTimer.Interval = 250;
      loadingTimer.Tick += (s, e) => AnimateLoadingBadge();

      // 1. CABECERA PRINCIPAL (Fondo oscuro de alto contraste)
      header.Dock = DockStyle.None;
      header.Height = 88;
      header.Padding = new Padding(22, 10, 22, 10);

      var productName = new Label {
        Text = "Scanner",
        ForeColor = Color.White,
        BackColor = Color.Transparent,
        Font = new Font("Segoe UI", 18, FontStyle.Bold),
        AutoSize = true,
        Location = new Point(22, 12)
      };

      var subtitle = new Label {
        Text = "Validación automatizada de preparación de Equipo",
        ForeColor = Color.FromArgb(203, 213, 225),
        BackColor = Color.Transparent,
        Font = new Font("Segoe UI", 9),
        AutoSize = true,
        Location = new Point(22, 46)
      };

      var versionBadge = new Label {
        Text = "v" + Version,
        ForeColor = Color.FromArgb(56, 189, 248),
        BackColor = Color.FromArgb(30, 41, 59),
        Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
        AutoSize = true,
        Padding = new Padding(8, 4, 8, 4)
      };

      header.Controls.Add(productName);
      header.Controls.Add(subtitle);
      header.Controls.Add(versionBadge);
      var brandLogos = new[] {
        CreateBrandLogo("Appta Scanner", "APPTA-logo.png"),
        CreateBrandLogo("Chinalco", "Chinalco-logo.png"),
        CreateBrandLogo("Indra", "Indra-logo.png")
      };
      var brandWidths = new[] { 140, 72, 140 };
      foreach (var logo in brandLogos) header.Controls.Add(logo);
      Action arrangeHeader = () => {
        header.SuspendLayout();
        try {
          float scale;
          using (var graphics = header.CreateGraphics()) scale = graphics.DpiX / 96f;
          int margin = (int)Math.Round(22 * scale), gap = (int)Math.Round(8 * scale);
          int logoHeight = (int)Math.Round(64 * scale);
          int apptaWidth = (int)Math.Round(brandWidths[0] * scale);
          brandLogos[0].Padding = new Padding((int)Math.Round(4 * scale));
          brandLogos[0].Bounds = new Rectangle(margin, (header.Height - logoHeight) / 2, apptaWidth, logoHeight);
          int textLeft = brandLogos[0].Right + 2 * gap;
          int logoWidth = brandWidths.Skip(1).Sum(width => (int)Math.Round(width * scale)) + gap;
          int left = header.ClientSize.Width - margin - logoWidth;
          productName.Location = new Point(textLeft, (int)Math.Round(12 * scale));
          subtitle.Location = new Point(textLeft, (int)Math.Round(46 * scale));
          versionBadge.Location = new Point(productName.Right + (int)Math.Round(10 * scale), (int)Math.Round(19 * scale));
          // Keep the version visible below the subtitle if the text needs more space.
          if (versionBadge.Right + gap > left)
            versionBadge.Location = new Point(textLeft, (int)Math.Round(62 * scale));
          for (int i = 1; i < brandLogos.Length; i++) {
            int width = (int)Math.Round(brandWidths[i] * scale);
            brandLogos[i].Padding = new Padding((int)Math.Round(4 * scale));
            brandLogos[i].Bounds = new Rectangle(left, (header.Height - logoHeight) / 2, width, logoHeight);
            left += width + gap;
          }
        } finally {
          header.ResumeLayout(false);
          // Repaint the old positions and transparent child backgrounds after moving logos.
          header.Invalidate(true);
        }
      };
      header.Resize += (s, e) => arrangeHeader();
      Controls.Add(header);

      // 2. PANEL DE DATOS DEL EQUIPO (8 mini-tarjetas adaptables al 100% del ancho)
      info.Dock = DockStyle.None;
      info.Height = 104;
      info.BackColor = Color.FromArgb(248, 250, 252);

      CreateMiniCards();
      info.Resize += (s, e) => LayoutMiniCards();
      Controls.Add(info);

      // 3. CUERPO PRINCIPAL (SplitContainer adaptativo)
      body.Dock = DockStyle.None;
      body.SplitterDistance = 610;
      body.Padding = new Padding(14, 8, 14, 6);

      var resultsPanel = new RoundedPanel { Dock = DockStyle.Fill, BackColor = Color.White, CornerRadius = 10, BorderColor = Color.FromArgb(226, 232, 240) };
      var tableHeader = new Panel { Height = 34, BackColor = Color.FromArgb(241, 245, 249) };
      tableHeader.Controls.Add(new Label { Text = "  ESTADO", Location = new Point(8, 9), AutoSize = true, Font = new Font("Segoe UI", 8, FontStyle.Bold), ForeColor = Color.FromArgb(71, 85, 105) });
      tableHeader.Controls.Add(new Label { Text = "CONTROL ESTRATÉGICO", Location = new Point(110, 9), AutoSize = true, Font = new Font("Segoe UI", 8, FontStyle.Bold), ForeColor = Color.FromArgb(71, 85, 105) });
      tableHeader.Controls.Add(new Label { Text = "RESULTADO DETECTADO", Location = new Point(310, 9), AutoSize = true, Font = new Font("Segoe UI", 8, FontStyle.Bold), ForeColor = Color.FromArgb(71, 85, 105) });

      grid.FlowDirection = FlowDirection.TopDown;
      grid.WrapContents = false;
      grid.AutoScroll = true;
      grid.Padding = new Padding(8, 8, 8, 8);
      grid.BackColor = Color.White;

      resultsPanel.Resize += (s, e) => {
        tableHeader.Bounds = new Rectangle(1, 1, resultsPanel.ClientSize.Width - 2, 34);
        grid.Bounds = new Rectangle(1, 35, resultsPanel.ClientSize.Width - 2, Math.Max(0, resultsPanel.ClientSize.Height - 36));
        ResizeGridRows();
      };
      grid.Resize += (s, e) => ResizeGridRows();

      resultsPanel.Controls.Add(tableHeader);
      resultsPanel.Controls.Add(grid);
      body.Panel1.Controls.Add(resultsPanel);

      var detailsPanel = new RoundedPanel { Dock = DockStyle.Fill, BackColor = Color.White, CornerRadius = 10, BorderColor = Color.FromArgb(226, 232, 240) };
      details.Dock = DockStyle.Fill;
      details.BackColor = Color.White;
      detailsPanel.Controls.Add(details);
      detailsPanel.Controls.Add(new Label { Text = "EXPEDIENTE DETALLADO DEL CONTROL SELECCIONADO", Dock = DockStyle.Top, Height = 32, Padding = new Padding(12, 8, 0, 0), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59), BackColor = Color.FromArgb(248, 250, 252) });
      body.Panel2.Controls.Add(detailsPanel);
      Controls.Add(body);

      // 4. FOOTER CON BARRA PORCENTUAL Y BOTONES
      bottom.Dock = DockStyle.None;
      bottom.Height = 160;
      bottom.Padding = new Padding(20, 8, 20, 9);
      bottom.BackColor = Color.White;

      progressText.AutoSize = true;
      progressText.Location = new Point(20, 8);
      progressText.Font = new Font("Segoe UI", 9, FontStyle.Regular);
      progressText.ForeColor = Color.FromArgb(71, 85, 105);
      progressText.Text = "Sistema listo para iniciar la validación.";
      bottom.Controls.Add(progressText);
      logout.Text = "Cerrar sesión";
      logout.Size = new Size(116, 28);
      logout.Anchor = AnchorStyles.Top | AnchorStyles.Right;
      logout.Click += async (s, e) => {
        if (isScanning || operatorSession == null) return;
        logout.Enabled = false;
        await operatorSession.SignOut();
        Close();
      };
      bottom.Controls.Add(logout);

      loadingBadge.AutoSize = true;
      loadingBadge.Font = new Font("Segoe UI", 8, FontStyle.Bold);
      loadingBadge.ForeColor = Color.FromArgb(37, 99, 235);
      loadingBadge.BackColor = Color.FromArgb(239, 246, 255);
      loadingBadge.Padding = new Padding(10, 5, 10, 5);
      loadingBadge.Text = "LISTO (0%)";
      loadingBadge.Location = new Point(20, 52);
      bottom.Controls.Add(loadingBadge);

      progressBar.Location = new Point(20, 28);
      progressBar.Height = 22;
      progressBar.Value = 0;
      bottom.Controls.Add(progressBar);

      finalLabel.AutoSize = true;
      finalLabel.Font = new Font("Segoe UI", 13, FontStyle.Bold);
      finalLabel.Text = "PENDIENTE DE VALIDACIÓN";
      finalLabel.ForeColor = Color.FromArgb(100, 116, 139);
      finalLabel.Location = new Point(20, 82);
      bottom.Controls.Add(finalLabel);

      var actions = new FlowLayoutPanel { Width = 780, Height = 40, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0, 2, 0, 0), BackColor = Color.White };

      scan.Text = "▶ INICIAR ESCANEO";
      scan.Font = new Font("Segoe UI", 9, FontStyle.Bold);
      scan.Size = new Size(160, 32);
      scan.Margin = new Padding(3);
      scan.BackColor = Color.FromArgb(37, 99, 235);
      scan.Click += async (s, e) => await RunScan();
      actions.Controls.Add(scan);

      revalidate.Text = "REVALIDAR PENDIENTES";
      revalidate.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
      revalidate.Size = new Size(175, 32);
      revalidate.Margin = new Padding(3);
      revalidate.BackColor = Color.FromArgb(239, 246, 255);
      revalidate.ForeColor = Color.FromArgb(37, 99, 235);
      revalidate.Enabled = false;
      revalidate.Click += async (s, e) => await RunRevalidation();
      actions.Controls.Add(revalidate);

      openPdf.Text = "ABRIR PDF";
      openPdf.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
      openPdf.Size = new Size(120, 32);
      openPdf.Margin = new Padding(3);
      openPdf.BackColor = Color.FromArgb(239, 246, 255);
      openPdf.ForeColor = Color.FromArgb(37, 99, 235);
      openPdf.Enabled = false;
      openPdf.Click += (s, e) => {
        try {
          string viewer = PdfReportOpener.Open(pdfPath);
          progressText.Text = "Reporte PDF enviado a " + viewer + ".";
          Log("PDF OPEN: " + viewer + " | " + pdfPath);
        } catch (Exception ex) {
          Log("PDF OPEN ERROR: " + ex);
          MessageBox.Show("No se pudo abrir el PDF. Puede encontrarlo en VER EVIDENCIA.\n" + ex.Message, "Reporte PDF", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
      };
      actions.Controls.Add(openPdf);

      copySummary.Text = "📋 COPIAR RESUMEN";
      copySummary.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
      copySummary.Size = new Size(140, 32);
      copySummary.Margin = new Padding(3);
      copySummary.BackColor = Color.FromArgb(241, 245, 249);
      copySummary.ForeColor = Color.FromArgb(30, 41, 59);
      copySummary.Click += (s, e) => CopySummaryToClipboard();
      actions.Controls.Add(copySummary);

      evidence.Text = "📂 VER EVIDENCIA";
      evidence.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
      evidence.Size = new Size(135, 32);
      evidence.Margin = new Padding(3);
      evidence.BackColor = Color.FromArgb(239, 246, 255);
      evidence.ForeColor = Color.FromArgb(37, 99, 235);
      evidence.Enabled = false;
      evidence.Click += (s, e) => {
        try { DesktopLauncher.Open(evidenceFolder); }
        catch (Exception error) { MessageBox.Show(error.Message, "Abrir evidencia", MessageBoxButtons.OK, MessageBoxIcon.Information); }
      };
      actions.Controls.Add(evidence);

      bottom.Controls.Add(actions);
      bottom.Resize += (s, e) => {
        logout.Location = new Point(bottom.ClientSize.Width - logout.Width - 20, 50);
        progressBar.Width = bottom.ClientSize.Width - 40;
        actions.Location = new Point(Math.Max(20, bottom.ClientSize.Width - actions.Width - 20), bottom.ClientSize.Height - actions.Height - 10);
      };
      actions.BringToFront();
      Controls.Add(bottom);

      // Organización Responsiva de Controles en Pantalla
      Action arrangeLayout = () => {
        float scale;
        using (var graphics = CreateGraphics()) scale = graphics.DpiY / 96f;
        int hHeader = (int)Math.Round(88 * scale), hInfo = 104, hFooter = 160;
        header.Bounds = new Rectangle(0, 0, ClientSize.Width, hHeader);
        arrangeHeader();
        info.Bounds = new Rectangle(0, hHeader, ClientSize.Width, hInfo);
        body.Bounds = new Rectangle(0, hHeader + hInfo, ClientSize.Width, Math.Max(100, ClientSize.Height - hHeader - hInfo - hFooter));
        bottom.Bounds = new Rectangle(0, ClientSize.Height - hFooter, ClientSize.Width, hFooter);
        progressBar.Width = bottom.ClientSize.Width - 40;
        if (body.Width > 200) body.SplitterDistance = (body.Width * 56) / 100;
        LayoutMiniCards();
        ResizeGridRows();
      };

      Resize += (s, e) => arrangeLayout();
      Shown += (s, e) => arrangeLayout();
      Load += async (s, e) => {
        arrangeLayout();
        InitializePendingResults();
        await LoadDevice();
      };
    }

    static RoundedPanel CreateBrandLogo(string brand, string filename) {
      var card = new RoundedPanel {
        Name = "Brand" + brand,
        BackColor = Color.White,
        BorderColor = Color.FromArgb(226, 232, 240),
        CornerRadius = 8,
        Padding = new Padding(4),
        TabStop = false
      };
      var picture = new PictureBox {
        Dock = DockStyle.Fill,
        BackColor = Color.White,
        SizeMode = PictureBoxSizeMode.Zoom,
        AccessibleName = "Logo de " + brand,
        AccessibleRole = AccessibleRole.Graphic,
        TabStop = false
      };
      using (var stream = typeof(ScannerForm).Assembly.GetManifestResourceStream("EndpointReadinessScanner.Brand." + filename)) {
        if (stream == null) throw new InvalidOperationException("No se encontró el logo integrado de " + brand + ".");
        using (var image = Image.FromStream(stream)) picture.Image = new Bitmap(image);
      }
      picture.Disposed += (s, e) => { var image = picture.Image; picture.Image = null; if (image != null) image.Dispose(); };
      card.Controls.Add(picture);
      return card;
    }

    void CreateMiniCards() {
      miniCards.Clear();
      info.Controls.Clear();

      var items = new Tuple<string, Label>[] {
        Tuple.Create("NOMBRE EQUIPO", deviceHost),
        Tuple.Create("MARCA", deviceManufacturer),
        Tuple.Create("MODELO", deviceModel),
        Tuple.Create("TIPO DE EQUIPO", deviceSystemType),
        Tuple.Create("EJECUTOR", deviceUser),
        Tuple.Create("NÚMERO DE SERIE", deviceSerial),
        Tuple.Create("SISTEMA OPERATIVO", deviceWindows),
        Tuple.Create("FECHA VALIDACIÓN", deviceDate)
      };

      foreach (var item in items) {
        var card = new RoundedPanel {
          BackColor = Color.White,
          BorderColor = Color.FromArgb(226, 232, 240),
          CornerRadius = 8
        };

        var lblCaption = new Label {
          Text = item.Item1,
          Location = new Point(8, 4),
          AutoSize = true,
          Font = new Font("Segoe UI", 7f, FontStyle.Bold),
          ForeColor = Color.FromArgb(100, 116, 139)
        };

        item.Item2.Location = new Point(8, 18);
        item.Item2.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        item.Item2.ForeColor = Color.FromArgb(15, 23, 42);
        item.Item2.AutoEllipsis = true;

        card.Controls.Add(lblCaption);
        card.Controls.Add(item.Item2);
        miniCards.Add(card);
        info.Controls.Add(card);
      }
      LayoutMiniCards();
    }

    void LayoutMiniCards() {
      if (miniCards.Count < 8 || info.ClientSize.Width <= 0) return;
      int paddingLeft = 14;
      int totalWidth = info.ClientSize.Width - (paddingLeft * 2);
      int cardWidth = Math.Max(150, (totalWidth - (3 * 10)) / 4);

      for (int i = 0; i < 8; i++) {
        int col = i % 4;
        int row = i / 4;
        int x = paddingLeft + col * (cardWidth + 10);
        int y = 6 + row * 46;
        miniCards[i].Bounds = new Rectangle(x, y, cardWidth, 42);
        if (miniCards[i].Controls.Count > 1) {
          miniCards[i].Controls[1].Width = Math.Max(40, cardWidth - 16);
        }
      }
    }

    void ResizeGridRows() {
      if (grid.IsDisposed) return;
      int targetWidth = Math.Max(320, grid.ClientSize.Width - 20);
      foreach (Control ctrl in grid.Controls) {
        RoundedPanel row = ctrl as RoundedPanel;
        if (row != null) {
          row.Width = targetWidth;
          foreach (Control child in row.Controls) {
            if (child is Button || child is RoundedButton) {
              child.Location = new Point(Math.Max(240, row.Width - 96), 8);
            } else if (child.Name == "lblDetectedPreview") {
              child.Width = Math.Max(80, row.Width - 320);
            }
          }
        }
      }
    }

    void InitializePendingResults() {
      if (results.Count > 0) return;
      foreach (string name in ScanWorkflow.ControlNames)
        results.Add(Result(name, "NO EVALUADO", "Presione INICIAR ESCANEO.", "Pendiente de validación.", "El control todavía no fue evaluado.", "Inicie el escaneo para obtener el resultado."));
      selectedIndex = 0;
      Bind();
      ShowDetails();
    }

    async Task LoadDevice() {
      try {
        device = await Task.Run(() => GetDevice());
        DisplayDevice();
      } catch (Exception ex) {
        deviceHost.Text = "No disponible";
        deviceUser.Text = "No disponible";
        deviceSerial.Text = "No disponible";
        deviceModel.Text = "Error: " + ex.Message;
        deviceManufacturer.Text = "No disponible";
        deviceSystemType.Text = "No disponible";
        deviceDate.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
      }
    }

    void DisplayDevice() {
      deviceHost.Text = device.Hostname;
      deviceUser.Text = device.User;
      deviceSerial.Text = device.Serial;
      deviceManufacturer.Text = string.IsNullOrWhiteSpace(device.Manufacturer) ? "No especificada" : device.Manufacturer;
      deviceModel.Text = string.IsNullOrWhiteSpace(device.Model) ? "No especificado" : device.Model;
      deviceSystemType.Text = device.SystemType;
      deviceWindows.Text = device.Windows + " (" + device.Version + ")";
      deviceDate.Text = device.ValidationDate;
    }

    void SetLoading(bool active, string message, int percent = 0) {
      progressText.Text = message;
      progressBar.Value = percent;
      loadingFrame = 0;
      loadingBadge.Text = active ? "ESCANEANDO " + percent + "%" : percent == 100 ? "LISTO (100%)" : "INTERRUMPIDO";
      loadingBadge.ForeColor = active ? Color.FromArgb(37, 99, 235) : Color.FromArgb(22, 101, 52);
      loadingBadge.BackColor = active ? Color.FromArgb(239, 246, 255) : Color.FromArgb(240, 253, 244);
      if (active) loadingTimer.Start(); else loadingTimer.Stop();
    }

    void AnimateLoadingBadge() {
      loadingFrame = (loadingFrame + 1) % 4;
      loadingBadge.Text = "ESCANEANDO " + progressBar.Value + "%" + new string('•', loadingFrame + 1);
    }

    async Task RunScan() {
      if (isScanning) return;
      voice.Cancel();
      isScanning = true;
      completeScan = false;
      evidenceReady = false;
      revalidations = 0;
      pdfPath = null;
      UpdateActionButtons();
      SetLoading(true, "Iniciando proceso de escaneo y auditoría...", 0);
      try {
        scanOperator = await VerifyOperator(false);
        scanId = Guid.NewGuid().ToString();
        ScanWorkflow.EnsureIdle();
        evidenceFolder = null;
        results.Clear();
        Bind();
        started = DateTime.Now;
        SetFinal("ESCANEANDO EQUIPO...", Color.DarkGoldenrod);

        var baselineBytes = SecurityPolicy.ReadBaseline(root);
        SecurityPolicy.VerifyBaseline(baselineBytes, SecurityPolicy.ApprovedBaselineHash());
        baselineSnapshot = Encoding.UTF8.GetString(baselineBytes).TrimStart('\ufeff');
        baseline = new JavaScriptSerializer().Deserialize<Baseline>(baselineSnapshot);
        SecurityPolicy.Validate(baseline);

        device = await Task.Run(() => GetDevice());
        DisplayDevice();

        var checks = CreateChecks();

        for (int i = 0; i < checks.Length; i++) {
          int currentPercent = ((i + 1) * 100) / checks.Length;
          progressText.Text = "[" + (i + 1) + " / " + checks.Length + "] Validando: " + GetControlShortName(i) + "...";
          SetLoading(true, progressText.Text, currentPercent);

          ScanResult r = await ScanWorkflow.EvaluateAsync(i, checks[i], baseline.ScanTimeoutSeconds);
          results.Add(r);
          selectedIndex = results.Count - 1;
          Bind();
          ShowDetails();
          await Task.Delay(80);
        }

        completeScan = ScanWorkflow.IsComplete(results);
          SetFinal(ScanWorkflow.IsReady(results) ? "APTO PARA ENTREGA" : "NO APTO PARA ENTREGA", ScanWorkflow.IsReady(results) ? Color.FromArgb(22, 101, 52) : Color.FromArgb(180, 35, 24));
        await VerifyOperator(true);
        CreateEvidence();
        SetLoading(false, "Validación terminada. Evidencia generada automáticamente.", 100);
        voice.AnnounceResults(results);
      } catch (Exception ex) {
        results.Add(Result("Baseline / inicialización", "NO EVALUADO", "Baseline.json válido", "", ex.Message, "Revise Baseline.json y vuelva a ejecutar."));
        Bind();
        SetFinal("NO APTO PARA ENTREGA", Color.Firebrick);
        SetLoading(false, ex.Message, 0);
        Log("ERROR: " + ex);
        voice.AnnounceIncompleteScan();
      } finally {
        isScanning = false;
        UpdateActionButtons();
      }
    }

    Func<ScanResult>[] CreateChecks() {
      return new Func<ScanResult>[] { CheckAdmins, CheckBitLocker, CheckAgents, CheckSoftware, CheckWindows, CheckWindowsUpdate, CheckCorporateWifi };
    }

    void UpdateActionButtons() {
      scan.Enabled = !isScanning && operatorSession != null && operatorSession.Identity != null;
      logout.Enabled = !isScanning && operatorSession != null;
      copySummary.Enabled = !isScanning;
      evidence.Enabled = !isScanning && evidenceReady && Directory.Exists(evidenceFolder);
      openPdf.Enabled = !isScanning && evidenceReady && File.Exists(pdfPath);
      revalidate.Enabled = !isScanning && operatorSession != null && operatorSession.Identity != null && completeScan && ScanWorkflow.IsComplete(results) && results.Any(r => r.Status != "OK");
    }

    async Task RunRevalidation() {
      if (isScanning || !completeScan || !ScanWorkflow.IsComplete(results)) return;
      if (ScanWorkflow.PendingIndices(results).Count == 0) return;
      voice.Cancel();
      isScanning = true;
      UpdateActionButtons();
      SetLoading(true, "Preparando revalidación de controles pendientes...", 0);
      bool evaluated = false;
      try {
        await VerifyOperator(true);
        ScanWorkflow.EnsureIdle();
        byte[] currentBytes = SecurityPolicy.ReadBaseline(root);
        SecurityPolicy.VerifyBaseline(currentBytes, SecurityPolicy.ApprovedBaselineHash());
        string currentBaseline = Encoding.UTF8.GetString(currentBytes).TrimStart('\ufeff');
        Device currentDevice = await Task.Run(() => GetDevice());
        ScanWorkflow.ValidateRevalidationContext(baselineSnapshot, currentBaseline, device, currentDevice);
        device = currentDevice;
        DisplayDevice();
        SetFinal("REVALIDANDO PENDIENTES...", Color.DarkGoldenrod);
        evaluated = true;
        evidenceReady = false;
        await ScanWorkflow.RevalidateForDeliveryAsync(results, CreateChecks(), (index, count, total) => {
          selectedIndex = index;
          Bind();
          ShowDetails();
          SetLoading(true, "[" + count + " / " + total + "] Validación: " + GetControlShortName(index), count * 100 / total);
        }, baseline.ScanTimeoutSeconds);
        revalidations++;
        evidenceFolder = null;
        bool ready = ScanWorkflow.IsReady(results);
        SetFinal(ready ? "APTO PARA ENTREGA" : "NO APTO PARA ENTREGA", ready ? Color.FromArgb(22, 101, 52) : Color.FromArgb(180, 35, 24));
        await VerifyOperator(true);
        CreateEvidence();
        SetLoading(false, "Revalidación terminada. Reporte PDF y evidencia actualizados.", 100);
        voice.AnnounceResults(results);
      } catch (Exception ex) {
        SetLoading(false, "No se pudo completar la revalidación.", 0);
        if (evaluated) {
          SetFinal("EVIDENCIA PENDIENTE DE ACTUALIZACIÓN", Color.Firebrick);
          pdfPath = null;
        } else {
          completeScan = false;
          SetFinal("REQUIERE ESCANEO COMPLETO", Color.Firebrick);
        }
        Log("REVALIDATION ERROR: " + ex);
        MessageBox.Show(ex.Message, "Revalidación", MessageBoxButtons.OK, MessageBoxIcon.Information);
      } finally {
        isScanning = false;
        UpdateActionButtons();
      }
    }

    string GetControlShortName(int index) {
      switch (index) {
        case 0: return "Administradores locales";
        case 1: return "Cifrado BitLocker";
        case 2: return "Agentes de seguridad";
        case 3: return "Software base";
        case 4: return "Windows / Parches KB";
        case 5: return "Actualizaciones de Windows Update";
        case 6: return "Wi-Fi Corporativa";
        default: return "Control";
      }
    }

    void Bind() {
      if (grid.IsDisposed) return;
      grid.SuspendLayout();
      grid.Controls.Clear();
      int rowWidth = Math.Max(320, grid.ClientSize.Width - 20);

      for (int index = 0; index < results.Count; index++) {
        var r = results[index];
        int capture = index;
        bool isSelected = capture == selectedIndex;
        var row = new RoundedPanel {
          Width = rowWidth,
          Height = 44,
          Margin = new Padding(0, 0, 0, 6),
          BackColor = isSelected ? Color.FromArgb(239, 246, 255) : Color.White,
          BorderColor = isSelected ? Color.FromArgb(147, 197, 253) : Color.FromArgb(226, 232, 240),
          CornerRadius = 8,
          Cursor = Cursors.Hand
        };

        Color badgeFg = r.Status == "OK" ? Color.FromArgb(22, 101, 52) : r.Status == "FALLA" ? Color.FromArgb(153, 27, 27) : r.Status == "ADVERTENCIA" ? Color.FromArgb(146, 64, 14) : Color.FromArgb(71, 85, 105);
        Color badgeBg = r.Status == "OK" ? Color.FromArgb(240, 253, 244) : r.Status == "FALLA" ? Color.FromArgb(254, 242, 242) : r.Status == "ADVERTENCIA" ? Color.FromArgb(254, 243, 199) : Color.FromArgb(241, 245, 249);

        var badge = new Label {
          Text = r.Icon + " " + r.Status,
          Location = new Point(8, 10),
          Width = 95,
          Height = 24,
          Font = new Font("Segoe UI", 8f, FontStyle.Bold),
          ForeColor = badgeFg,
          BackColor = badgeBg,
          TextAlign = ContentAlignment.MiddleCenter
        };

        var name = new Label {
          Text = r.Name,
          Location = new Point(110, 12),
          Width = 190,
          Height = 22,
          Font = new Font("Segoe UI", 9, FontStyle.Bold),
          ForeColor = Color.FromArgb(15, 23, 42)
        };

        string detectedPreview = r.Detected.Replace("\r", "").Replace("\n", "  |  ");
        if (detectedPreview.Length > 45) detectedPreview = detectedPreview.Substring(0, 42) + "...";

        var status = new Label {
          Name = "lblDetectedPreview",
          Text = detectedPreview,
          Location = new Point(310, 12),
          Width = Math.Max(80, rowWidth - 415),
          Height = 22,
          Font = new Font("Segoe UI", 8),
          ForeColor = Color.FromArgb(100, 116, 139)
        };

        var eye = new RoundedButton {
          Text = "VER DETALLE",
          Location = new Point(Math.Max(240, rowWidth - 96), 8),
          Size = new Size(88, 26),
          Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
          BackColor = isSelected ? Color.FromArgb(37, 99, 235) : Color.FromArgb(241, 245, 249),
          ForeColor = isSelected ? Color.White : Color.FromArgb(30, 41, 59)
        };

        EventHandler select = (s, e) => { selectedIndex = capture; Bind(); ShowDetails(); };
        row.Click += select; badge.Click += select; name.Click += select; status.Click += select; eye.Click += select;
        row.Controls.Add(badge); row.Controls.Add(name); row.Controls.Add(status); row.Controls.Add(eye);
        grid.Controls.Add(row);
      }
      grid.ResumeLayout();
    }

    void ShowDetails() {
      if (selectedIndex < 0 || selectedIndex >= results.Count) return;
      details.SetResult(results[selectedIndex]);
    }

    void SetFinal(string text, Color color) { finalLabel.Text = text; finalLabel.ForeColor = color; }
    ScanResult Result(string name, string status, string expected, string detected, string problem, string action) { return new ScanResult { Name = name, Critical = true, Status = status, Expected = expected, Detected = detected, Problem = problem, Action = action }; }

    Device GetDevice() {
      var d = new Device {
        Hostname = Environment.MachineName,
        User = Environment.UserDomainName + "\\" + Environment.UserName,
        ValidationDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
      };

      int pcSystemType = 0;
      ushort[] chassisTypes = null;

      try {
        using (var s = new ManagementObjectSearcher("SELECT Manufacturer,Model,Domain,PCSystemType FROM Win32_ComputerSystem"))
          foreach (ManagementObject o in s.Get()) {
            d.Manufacturer = ("" + o["Manufacturer"]).Trim();
            d.Model = ("" + o["Model"]).Trim();
            d.Domain = ("" + o["Domain"]).Trim();
            if (o["PCSystemType"] != null) int.TryParse("" + o["PCSystemType"], out pcSystemType);
            break;
          }
      } catch { }

      try {
        using (var s = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BIOS"))
          foreach (ManagementObject o in s.Get()) {
            d.Serial = ("" + o["SerialNumber"]).Trim();
            break;
          }
      } catch { }

      try {
        using (var s = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure"))
          foreach (ManagementObject o in s.Get()) {
            if (o["ChassisTypes"] != null) chassisTypes = (ushort[])o["ChassisTypes"];
            break;
          }
      } catch { }

      d.SystemType = DetermineSystemType(d.Model, d.Manufacturer, pcSystemType, chassisTypes);

      try {
        using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) {
          if (k != null) {
            d.Windows = "" + k.GetValue("ProductName");
            d.Version = "" + k.GetValue("DisplayVersion");
            d.Build = "" + k.GetValue("CurrentBuildNumber");
            int.TryParse("" + k.GetValue("UBR"), out d.UBR);

            int build;
            if (int.TryParse(d.Build, out build) && build >= 22000 && d.Windows.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
              d.Windows = "Windows 11" + d.Windows.Substring("Windows 10".Length);
          }
        }
      } catch { }

      return d;
    }

    static string DetermineSystemType(string model, string manufacturer, int pcSystemType, ushort[] chassisTypes) {
      string text = ((manufacturer ?? "") + " " + (model ?? "")).ToLowerInvariant();

      if (Regex.IsMatch(text, @"\b(workstation|precision|thinkstation|zbook|z2|z4|z6|z8|celsius)\b"))
        return "Workstation";
      if (Regex.IsMatch(text, @"\b(nuc|micro|tiny|mini pc|chromebox)\b"))
        return "Mini PC";
      if (pcSystemType == 3)
        return "Workstation";
      if (pcSystemType == 2 || pcSystemType == 8)
        return "Laptop";

      if (chassisTypes != null) {
        foreach (ushort c in chassisTypes) {
          if (c == 8 || c == 9 || c == 10 || c == 11 || c == 14 || c == 30 || c == 31 || c == 32)
            return "Laptop";
          if (c == 15 || c == 34)
            return "Mini PC";
          if (c == 3 || c == 4 || c == 5 || c == 6 || c == 7 || c == 13 || c == 16 || c == 17)
            return "Desktop";
        }
      }

      return "Desktop";
    }

    ScanResult CheckAdmins() {
      try {
        var allowed = baseline.LocalAdministrators == null ? null : baseline.LocalAdministrators.AllowedMembers;
        string groupPath = null;
        using (var groups = new ManagementObjectSearcher("SELECT * FROM Win32_Group WHERE SID='S-1-5-32-544'"))
          foreach (ManagementObject g in groups.Get()) { groupPath = g.Path.RelativePath; break; }
        if (string.IsNullOrWhiteSpace(groupPath)) throw new Exception("No se encontró el grupo local con SID S-1-5-32-544.");
        var members = new List<string>();
        using (var s = new ManagementObjectSearcher("ASSOCIATORS OF {" + groupPath + "} WHERE AssocClass=Win32_GroupUser Role=GroupComponent"))
          foreach (ManagementObject o in s.Get()) members.Add((o["Domain"] ?? "") + "\\" + (o["Name"] ?? ""));
        List<string> localAdmins = new List<string>(), localUsers = new List<string>();
        using (var users = new ManagementObjectSearcher("SELECT Name,Disabled FROM Win32_UserAccount WHERE LocalAccount=True"))
          foreach (ManagementObject user in users.Get()) {
            string account = Environment.MachineName + "\\" + user["Name"];
            string text = "- " + account + (Convert.ToBoolean(user["Disabled"]) ? " (deshabilitado)" : "");
            if (members.Contains(account, StringComparer.OrdinalIgnoreCase)) localAdmins.Add(text); else localUsers.Add(text);
          }
        var detected = new List<string> { "CUENTAS LOCALES ADMINISTRADORAS:" };
        if (localAdmins.Any()) detected.AddRange(localAdmins); else detected.Add("- Ninguna");
        detected.Add(""); detected.Add("CUENTAS LOCALES SIN PRIVILEGIOS ADMINISTRATIVOS:");
        if (localUsers.Any()) detected.AddRange(localUsers); else detected.Add("- Ninguna");
        var nonLocalAdmins = members.Where(m => !m.StartsWith(Environment.MachineName + "\\", StringComparison.OrdinalIgnoreCase)).ToList();
        if (nonLocalAdmins.Any()) { detected.Add(""); detected.Add("MIEMBROS DE DOMINIO CON PRIVILEGIOS ADMINISTRATIVOS:"); foreach (string member in nonLocalAdmins) detected.Add("- " + member); }
        string details = string.Join("\r\n", detected);
        var check = SecurityPolicy.EvaluateAdmins(allowed, members, baseline.RequireCorporateStandard);
        string expected = allowed != null && allowed.Count > 0 ? "Solo: " + string.Join(", ", allowed) : "Inventariar administradores; comparación opcional salvo configuración estricta";
        return Result("Administradores locales", check.Status, expected, details + "\r\n\r\n" + check.Details,
          check.Status == "OK" ? "" : check.Details,
          check.Status == "OK" ? "" : check.Status == "ADVERTENCIA" ? "Defina AllowedMembers para el modo estricto y genere una nueva versión." : "Revise los miembros indicados y revalide.");
      } catch (Exception e) { return Result("Administradores locales", "NO EVALUADO", "Consultar grupo SID S-1-5-32-544", "", e.Message, "Ejecute como administrador y revalide."); }
    }

    ScanResult CheckBitLocker() {
      try {
        var rule = baseline.BitLocker;
        if (!rule.Required) return Result("BitLocker", "OK", "Control no requerido por el baseline", "Deshabilitado", "", "");
        var details = new List<string>(); var states = new List<string>();
        var fixedDrives = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name.TrimEnd('\\')).ToList();
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var search = new ManagementObjectSearcher(@"root\CIMV2\Security\MicrosoftVolumeEncryption", "SELECT * FROM Win32_EncryptableVolume")) {
          search.Options.Timeout = TimeSpan.FromSeconds(baseline.ScanTimeoutSeconds);
          foreach (ManagementObject volume in search.Get()) {
            using (volume) {
              string drive = Convert.ToString(volume["DriveLetter"]);
              if (!fixedDrives.Contains(drive, StringComparer.OrdinalIgnoreCase)) continue;
              found.Add(drive);
              using (var protection = volume.InvokeMethod("GetProtectionStatus", null, null))
              using (var conversion = volume.InvokeMethod("GetConversionStatus", null, null)) {
                if (protection == null || conversion == null || Convert.ToUInt32(protection["ReturnValue"]) != 0 || Convert.ToUInt32(conversion["ReturnValue"]) != 0)
                  throw new InvalidOperationException("No se pudo consultar el estado completo de BitLocker.");
                var check = SecurityPolicy.EvaluateBitLocker(rule, Convert.ToInt32(protection["ProtectionStatus"]), Convert.ToInt32(conversion["ConversionStatus"]), Convert.ToInt32(conversion["EncryptionPercentage"]));
                details.Add(drive + ": " + check.Details); states.Add(check.Status);
              }
            }
          }
        }
        foreach (string drive in fixedDrives.Where(d => !found.Contains(d))) { details.Add(drive + ": sin estado BitLocker disponible"); states.Add("NO EVALUADO"); }
        string status = states.Contains("FALLA") ? "FALLA" : states.Count == 0 || states.Contains("NO EVALUADO") ? "NO EVALUADO" : "OK";
        return Result("BitLocker", status, "Cifrado mínimo " + rule.MinimumEncryptionPercentage + "%; protección requerida: " + rule.RequireProtection,
          string.Join("\r\n", details), status == "OK" ? "" : "Cifrado incompleto, protección insuficiente o estado no disponible.", status == "OK" ? "" : "Revise BitLocker y vuelva a validar.");
      } catch (Exception e) { return Result("BitLocker", "NO EVALUADO", "Consultar cifrado y protección", "", e.Message, "Revise los permisos y la API de BitLocker."); }
    }

    ScanResult CheckAgents() {
      var inventory = AgentInspection.ReadSoftware(baseline.SecurityAgents);
      var services = AgentInspection.ReadServices(baseline.SecurityAgents);
      AgentInspection.AddServiceInstallations(inventory, services, baseline.SecurityAgents);
      var details = new List<string>(); var failures = new List<string>(); var unknown = new List<string>();
      foreach (var rule in baseline.SecurityAgents) {
        ProtectionCheck check;
        try {
        if (rule.DetectionKind == "Antivirus") check = NativeSecurityChecks.ReadAntivirus();
        else if (rule.DetectionKind == "Firewall") check = GetActiveFirewallInfo();
        else {
          string serviceDetail;
          string state = AgentInspection.ServiceState(rule, services, out serviceDetail);
          var installed = AgentInspection.FindAgentSoftware(inventory, rule);
          check = AgentInspection.Evaluate(rule, installed, state, inventory.Errors.Count > 0, baseline.RequireCorporateStandard);
          string source;
          check.Details += " | Registro: " + (installed != null && inventory.Sources.TryGetValue(installed, out source) ? source + " / " + installed.DisplayName : "No confirmado") + " | " + serviceDetail;
        }
        } catch { check = new ProtectionCheck("NO EVALUADO", "No se pudo completar la consulta de este agente."); }
        details.Add("[" + (rule.Required ? check.Status : "OPCIONAL") + "] " + rule.Name + ": " + check.Details);
        if (rule.Required && check.Status == "FALLA") failures.Add(rule.Name);
        if (rule.Required && check.Status != "OK" && check.Status != "FALLA") unknown.Add(rule.Name);
      }
      if (inventory.Errors.Count > 0) details.Add("Inventario parcial: " + string.Join("; ", inventory.Errors.Distinct().Take(10)));
      string status = failures.Any() ? "FALLA" : unknown.Any() ? "NO EVALUADO" : "OK";
      return Result("Agentes de seguridad", status, "Requisitos de SecurityAgents del baseline", string.Join("\r\n", details),
        string.Join(", ", failures.Concat(unknown)), status == "OK" ? "" : "Revise instalación, servicio y versión de los agentes indicados.");
    }

    static ProtectionCheck GetActiveFirewallInfo() {
      object policy = null;
      try {
        Type policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
        if (policyType == null) throw new InvalidOperationException("La API de firewall no está disponible.");
        policy = Activator.CreateInstance(policyType);
        int currentProfiles = Convert.ToInt32(ComProperty(policy, "CurrentProfileTypes"));
        var enabled = new Dictionary<int, bool>();
        foreach (int profile in new[] { 1, 2, 4 })
          if ((currentProfiles & profile) != 0)
            enabled[profile] = Convert.ToBoolean(ComIndexedProperty(policy, "FirewallEnabled", profile));
        return NativeSecurityChecks.EvaluateFirewall(currentProfiles, enabled);
      } catch (Exception e) {
        return new ProtectionCheck("NO EVALUADO", "No se pudo consultar el firewall: " + RootExceptionMessage(e));
      } finally {
        if (policy != null && System.Runtime.InteropServices.Marshal.IsComObject(policy))
          System.Runtime.InteropServices.Marshal.FinalReleaseComObject(policy);
      }
    }

    ScanResult CheckSoftware() {
      var list = baseline.RequiredSoftware ?? new List<Rule>();
      if (!list.Any()) return Result("Software base", "ADVERTENCIA", "Software definido en Baseline.json", "No hay software configurado.", "No se puede validar sin una lista.", "Configure RequiredSoftware.");

      var allInstalled = Installed();
      var d = new List<string>();
      var p = new List<string>();

      foreach (var r in list) {
        var found = FindMatchingSoftware(allInstalled, r);
        if (found == null) {
          d.Add("• " + r.Name + ": NO INSTALADO");
          if (r.Required) p.Add(r.Name + ": no instalado en el equipo");
        } else {
          string versionText = string.IsNullOrWhiteSpace(found.DisplayVersion) ? "Versión no detectada" : found.DisplayVersion;
          d.Add("• " + r.Name + ": INSTALADO (Versión " + versionText + ")");

          if (r.Required && !string.IsNullOrWhiteSpace(r.MinimumVersion)) {
            Version vInstalled, vMin;
            if (!System.Version.TryParse(found.DisplayVersion, out vInstalled) || !System.Version.TryParse(r.MinimumVersion, out vMin) || vInstalled < vMin) {
              p.Add(r.Name + ": versión instalada (" + versionText + ") es inferior a la mínima requerida (" + r.MinimumVersion + ")");
            }
          }
        }
      }

      string detected = string.Join("\r\n", d);
      return p.Any() ? Result("Software base", "FALLA", "Software base instalado y actualizado según baseline", detected, string.Join("\r\n", p), "Instale o actualice las aplicaciones indicadas y revalide.") : Result("Software base", "OK", "Software base instalado y actualizado según baseline", detected, "", "");
    }

    SoftwareInfo FindMatchingSoftware(List<SoftwareInfo> apps, Rule rule) {
      if (apps == null || rule == null) return null;
      // Literal product names and word boundaries; no substring or regex matching.
      return apps.Where(app => AgentInspection.MatchesSoftware(app, rule))
        .OrderByDescending(app => { System.Version version; return System.Version.TryParse(app.DisplayVersion, out version) ? version : new System.Version(0, 0); }).FirstOrDefault();
    }

    /// <summary>Lee el registro de Windows (HKLM y HKCU, 32 y 64 bits) sin utilizar cmd ni powershell.</summary>
    List<SoftwareInfo> Installed() {
      var x = new List<SoftwareInfo>();
      var keys = new List<Tuple<RegistryKey, string>> {
        Tuple.Create(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        Tuple.Create(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
        Tuple.Create(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        Tuple.Create(Registry.CurrentUser, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall")
      };

      foreach (var pair in keys) {
        try {
          using (var k = pair.Item1.OpenSubKey(pair.Item2)) {
            if (k == null) continue;
            foreach (var n in k.GetSubKeyNames()) {
              try {
                using (var a = k.OpenSubKey(n)) {
                  if (a == null) continue;
                  var name = "" + a.GetValue("DisplayName");
                  if (string.IsNullOrWhiteSpace(name)) continue;

                  var version = "" + a.GetValue("DisplayVersion");
                  var installLoc = "" + a.GetValue("InstallLocation");

                  x.Add(new SoftwareInfo {
                    DisplayName = name.Trim(),
                    DisplayVersion = (version ?? "").Trim(),
                    InstallLocation = (installLoc ?? "").Trim()
                  });
                }
              } catch { }
            }
          }
        } catch { }
      }
      return x;
    }

    ScanResult CheckWindows() {
      try {
        // Always collect the inventory; corporate thresholds are optional unless explicitly required.
        var kb = new List<string>();
        using (var search = new ManagementObjectSearcher("SELECT HotFixID FROM Win32_QuickFixEngineering")) {
          search.Options.Timeout = TimeSpan.FromSeconds(baseline.ScanTimeoutSeconds);
          foreach (ManagementObject item in search.Get()) {
            using (item) { string id = Convert.ToString(item["HotFixID"]); if (!string.IsNullOrWhiteSpace(id)) kb.Add(id); }
          }
        }
        var check = SecurityPolicy.EvaluateWindows(baseline.Windows, device, kb, baseline.RequireCorporateStandard);
        return Result("Windows / KB", check.Status, "Windows 10/11 y límites configurados de edición, build, UBR y KB (inventario QFE limitado)",
          SecurityPolicy.WindowsInventory(device, kb) + "\r\n\r\n" + check.Details, check.Status == "OK" ? "" : check.Details,
          check.Status == "ADVERTENCIA" ? "Revise las reglas de Windows del baseline y genere una nueva versión." : check.Status == "OK" ? "" : "Revise el inventario y los requisitos configurados; vuelva a validar.");
      } catch (Exception e) {
        return Result("Windows / KB", "NO EVALUADO", "Consultar Windows y KB", SecurityPolicy.WindowsInventory(device, null),
          e.Message, "Revise permisos y revalide.");
      }
    }

    ScanResult CheckWindowsUpdate() { return RunOnSta(CheckWindowsUpdateCore); }

    ScanResult CheckWindowsUpdateCore() {
      object session = null, searcher = null, searchResult = null, updates = null, systemInfo = null;
      try {
        var rule = baseline.WindowsUpdate;
        if (rule == null) return Result("Windows Update", "ADVERTENCIA", "Reglas de Windows Update definidas en Baseline.json", "No hay reglas configuradas.", "No se puede validar Windows Update sin la sección WindowsUpdate.", "Configure WindowsUpdate en Baseline.json.");
        if (!rule.Required) return Result("Windows Update", "OK", "Control Windows Update no requerido", "Control deshabilitado en Baseline.json.", "", "");
        Type sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
        Type systemInfoType = Type.GetTypeFromProgID("Microsoft.Update.SystemInfo");
        if (sessionType == null || systemInfoType == null) throw new Exception("La API de Windows Update no está disponible en este equipo.");
        session = Activator.CreateInstance(sessionType);
        searcher = ComMethod(session, "CreateUpdateSearcher");
        ComPropertySet(searcher, "Online", rule.Online);
        ComPropertySet(searcher, "ServerSelection", SecurityPolicy.UpdateServer(rule.UpdateSource));
        searchResult = ComMethod(searcher, "Search", "IsInstalled=0 and IsHidden=0");
        updates = ComProperty(searchResult, "Updates");
        int updateCount = Convert.ToInt32(ComProperty(updates, "Count"));
        int resultCode = Convert.ToInt32(ComProperty(searchResult, "ResultCode"));
        var pending = new List<PendingUpdateInfo>();
        for (int i = 0; i < updateCount; i++) {
          object update = null, kbIds = null;
          var entry = new PendingUpdateInfo();
          try {
            update = ComIndexedProperty(updates, "Item", i);
            try { entry.Title = Convert.ToString(ComProperty(update, "Title")); } catch { entry.Error = "No se pudo leer el título."; }
            try {
              kbIds = ComProperty(update, "KBArticleIDs");
              for (int k = 0; k < Convert.ToInt32(ComProperty(kbIds, "Count")); k++) entry.KBs.Add(Convert.ToString(ComIndexedProperty(kbIds, "Item", k)));
            } catch { entry.Error = (entry.Error ?? "") + " KB no disponibles."; }
            try { entry.Downloaded = Convert.ToBoolean(ComProperty(update, "IsDownloaded")); } catch { }
          } catch { entry.Error = "No se pudieron consultar los datos de esta actualización."; }
          finally { ReleaseCom(kbIds); ReleaseCom(update); }
          pending.Add(entry);
        }
        systemInfo = Activator.CreateInstance(systemInfoType);
        bool rebootRequired = Convert.ToBoolean(ComProperty(systemInfo, "RebootRequired"));
        var detected = new List<string> { WindowsUpdateDetails.CountText(updateCount) + (rule.Online ? "" : " en el catálogo local") + "; reinicio pendiente: " + (rebootRequired ? "Sí" : "No"), "Fuente: " + (rule.UpdateSource ?? "Default") + "; búsqueda en línea: " + rule.Online + (rule.Online ? "" : "; la consulta local no acredita vigencia del catálogo") };
        if (pending.Count > 0) { detected.Add(""); detected.Add("LISTA DE ACTUALIZACIONES PENDIENTES:"); detected.Add(WindowsUpdateDetails.List(pending)); }
        var check = SecurityPolicy.EvaluateUpdates(rule, resultCode, updateCount, rebootRequired);
        detected.Add(check.Details);
        string problem = check.Status == "OK" ? "" : check.Details;
        if (rule.RequireNoPendingUpdates && pending.Count > 0) problem += "\r\n\r\nActualizaciones que requieren atención:\r\n" + WindowsUpdateDetails.List(pending);
        return Result("Windows Update", check.Status, "Sin incumplimientos de Windows Update según el baseline.", string.Join("\r\n", detected),
          problem, check.Status == "OK" ? "" : "Revise las actualizaciones listadas y la fuente configurada; vuelva a validar.");
      } catch (Exception e) { return Result("Windows Update", "NO EVALUADO", "Consultar actualizaciones pendientes de Windows", "", RootExceptionMessage(e), "Compruebe el servicio Windows Update, la conectividad y vuelva a validar."); }
      finally { foreach (var value in new[] { systemInfo, updates, searchResult, searcher, session }) ReleaseCom(value); }
    }
    static void ReleaseCom(object value) { if (value != null && System.Runtime.InteropServices.Marshal.IsComObject(value)) System.Runtime.InteropServices.Marshal.ReleaseComObject(value); }

    static object ComProperty(object value, string name) { return value.GetType().InvokeMember(name, BindingFlags.GetProperty, null, value, null); }
    static object ComIndexedProperty(object value, string name, int index) { return value.GetType().InvokeMember(name, BindingFlags.GetProperty, null, value, new object[] { index }); }
    static void ComPropertySet(object value, string name, object propertyValue) { value.GetType().InvokeMember(name, BindingFlags.SetProperty, null, value, new[] { propertyValue }); }
    static object ComMethod(object value, string name, params object[] arguments) { return value.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, value, arguments); }
    static string RootExceptionMessage(Exception exception) { while (exception.InnerException != null) exception = exception.InnerException; return exception.Message; }
    static ScanResult RunOnSta(Func<ScanResult> action) {
      ScanResult result = null; Exception error = null;
      var thread = new Thread(() => { try { result = action(); } catch (Exception e) { error = e; } });
      thread.IsBackground = true; thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
      if (error != null) throw error;
      return result;
    }

    ScanResult CheckCorporateWifi() {
      try {
        var wifi = baseline.CorporateWifi;
        if (wifi != null && !wifi.Required)
          return Result("Wi-Fi corporativa", "OK", "Control Wi-Fi no requerido", "Control deshabilitado en Baseline.json.", "", "");
        var ssids = wifi == null ? new List<string>() :
          (string.IsNullOrWhiteSpace(wifi.Ssid) ? new List<string>() : new List<string> { wifi.Ssid }).Concat(wifi.AlternativeSsids ?? new List<string>()).Distinct(StringComparer.Ordinal).ToList();
        string configurationError = NativeSecurityChecks.WifiConfigurationError(ssids, wifi == null ? null : wifi.AllowUnencryptedSsids);
        if (configurationError != null)
          return Result("Wi-Fi corporativa", "ADVERTENCIA", "Redes y excepciones de cifrado válidas en Baseline.json", "Configuración Wi-Fi inválida.", configurationError, "Revise CorporateWifi.");
        var connections = NativeSecurityChecks.ReadWifi(requireNativeProfile: !string.IsNullOrWhiteSpace(wifi.ProfileName),
          requireSecurity: wifi.RequireSecurity, requireOneX: wifi.RequireOneX, allowUnencryptedSsids: wifi.AllowUnencryptedSsids);
        ProtectionCheck check = NativeSecurityChecks.EvaluateWifi(ssids, connections, wifi.RequireSecurity, wifi.RequireOneX, wifi.ProfileName, wifi.AllowUnencryptedSsids);
        bool denied = connections.Any(connection => connection.ErrorCode == 5);
        string accepted = string.Join(" / ", ssids);
        string encryption = wifi.RequireSecurity ? "Cifrado obligatorio" : "Cifrado no obligatorio";
        if (wifi.RequireSecurity && wifi.AllowUnencryptedSsids != null && wifi.AllowUnencryptedSsids.Count > 0)
          encryption += "; excepción permitida sin cifrado: " + string.Join(" / ", wifi.AllowUnencryptedSsids);
        return Result("Wi-Fi corporativa", check.Status, "SSID aceptados (cualquiera): " + accepted + ". " + encryption + "; 802.1X obligatorio: " + (wifi.RequireOneX ? "Sí" : "No") + "; perfil: " + (string.IsNullOrWhiteSpace(wifi.ProfileName) ? "sin requisito" : wifi.ProfileName) + ". No acredita VLAN ni identidad del servidor.", check.Details,
          check.Status == "OK" ? "" : check.Status == "NO EVALUADO" ? (denied ? "Windows denegó la lectura de la conexión (código 5); no fue posible verificar el SSID y su seguridad." : "No se pudo consultar la conexión Wi-Fi.") : "La conexión no cumple el SSID, la seguridad o el perfil configurados.",
          check.Status == "OK" ? "" : check.Status == "NO EVALUADO" ? "Abra Revisar permisos de ubicación: Configuración > Privacidad y seguridad > Ubicación. Revise servicios de ubicación y acceso de aplicaciones de escritorio para la cuenta Windows que ejecuta el escáner. Si está administrado por la organización, consulte al administrador. Después, revalide. Revise también WLAN AutoConfig." : "Conecte el equipo a una red aceptada: " + accepted + ", y vuelva a ejecutar el escaneo.");
      } catch (Exception e) {
        return Result("Wi-Fi corporativa", "NO EVALUADO", "Consultar la conexión Wi-Fi corporativa", "", e.Message,
          "Revise el servicio WLAN AutoConfig y los permisos de ubicación de Windows; vuelva a validar.");
      }
    }

    static int MatchInt(string s, string p) { var m = Regex.Match(s, p, RegexOptions.IgnoreCase); int n; return m.Success && int.TryParse(m.Groups[1].Value, out n) ? n : 0; }
    void CopySummaryToClipboard() {
      try {
        if (results == null || results.Count == 0 || device == null) {
          MessageBox.Show("Primero inicie el escaneo para generar el resumen.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
          return;
        }
        var sb = new StringBuilder();
        sb.AppendLine("=== RESUMEN DE AUDITORÍA ENDPOINT ===");
        sb.AppendLine("Equipo: " + device.Hostname);
        sb.AppendLine("Marca: " + device.Manufacturer + " | Modelo: " + device.Model);
        sb.AppendLine("Tipo: " + device.SystemType + " | Serial: " + device.Serial);
        sb.AppendLine("Usuario: " + device.User);
        sb.AppendLine("Fecha Validación: " + device.ValidationDate);
        sb.AppendLine("Resultado Final: " + finalLabel.Text);
        sb.AppendLine("------------------------------------");
        foreach (var r in results) {
          sb.AppendLine("[" + r.Status + "] " + r.Name + (string.IsNullOrWhiteSpace(r.Problem) ? "" : " - " + r.Problem));
        }
        Clipboard.SetText(sb.ToString());
        MessageBox.Show("¡Resumen copiado al portapapeles con éxito!", "Copiado", MessageBoxButtons.OK, MessageBoxIcon.Information);
      } catch (Exception ex) {
        MessageBox.Show("No se pudo copiar: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }

    async Task<OperatorIdentity> VerifyOperator(bool sameScan) {
      if (operatorSession == null) throw new InvalidOperationException("Debe iniciar sesión para realizar una revisión.");
      var identity = await operatorSession.Verify();
      if (sameScan && (scanOperator == null || scanOperator.UserId != identity.UserId))
        throw new InvalidOperationException("El operador no coincide con la revisión original. Inicie un escaneo completo.");
      return identity;
    }

    void CreateEvidence() {
      evidenceReady = false;
      Guid parsedScanId;
      if (scanOperator == null || !Guid.TryParse(scanId, out parsedScanId)) throw new InvalidOperationException("La evidencia requiere un operador identificado y un ID de revisión.");
      var now = DateTime.Now;
      string serial = Regex.Replace(device.Serial ?? "UNKNOWN", @"[^a-zA-Z0-9._-]", "_");
      if (evidenceFolder == null) evidenceFolder = EvidenceStore.NewRun(storageRoot, serial, now);
      EvidenceStore.RejectLinks(evidenceFolder);
      foreach (string name in new[] { "Resultado.json", "Resumen.txt", "Auditoria.log", "Reporte.pdf", "Integrity.json" })
        EvidenceStore.RejectLinks(Path.Combine(evidenceFolder, name));
      string final = ScanWorkflow.IsReady(results) ? "APTO PARA ENTREGA" : "NO APTO PARA ENTREGA";
      var data = new { ScanId = scanId, Operator = scanOperator, Scanner = new { Name = "Appta Scanner", Version, SHA256 = SecurityPolicy.Hash(File.ReadAllBytes(Application.ExecutablePath)) }, BaselineVersion = baseline.BaselineVersion, BaselineSHA256 = SecurityPolicy.ApprovedBaselineHash(), BaselineTrust = "EmbeddedReleasePin", Device = device, Execution = new { ExecutedBy = Environment.UserDomainName + "\\" + Environment.UserName, Date = started.ToString("yyyy-MM-dd"), Time = started.ToString("HH:mm:ss"), LastCompleted = now.ToString("o"), Revalidations = revalidations }, Results = results, FinalResult = final };
      File.WriteAllText(Path.Combine(evidenceFolder, "Resultado.json"), new JavaScriptSerializer().Serialize(data), Encoding.UTF8);
      File.WriteAllLines(Path.Combine(evidenceFolder, "Resumen.txt"), new[] { "Appta Scanner " + Version, "Equipo: " + device.Hostname, "Marca: " + device.Manufacturer, "Modelo: " + device.Model, "Tipo: " + device.SystemType, "Serial: " + device.Serial, "Cuenta de Windows: " + device.User, "Operador Appta Scanner: " + scanOperator.Name + " <" + scanOperator.Email + ">", "ID operador: " + scanOperator.UserId, "ID revisión: " + scanId, "Fecha Validación: " + device.ValidationDate, "Resultado: " + final, "" }.Concat(results.Select(r => "[" + r.Status + "] " + r.Name + " - " + r.Problem)), Encoding.UTF8);
      File.WriteAllText(Path.Combine(evidenceFolder, "Auditoria.log"), "ID revisión: " + scanId + "\r\nOperador Appta Scanner: " + scanOperator.Email + "\r\nID operador: " + scanOperator.UserId + "\r\nInicio: " + started.ToString("o") + "\r\nFin: " + DateTime.Now.ToString("s") + "\r\nResultado: " + final, Encoding.UTF8);
      pdfPath = Path.Combine(evidenceFolder, "Reporte.pdf");
      PdfReportWriter.Save(pdfPath, device, results, Version, baseline.BaselineVersion, started, now, revalidations, scanOperator, scanId);
      EvidenceStore.Seal(evidenceFolder, Application.ExecutablePath, SecurityPolicy.ApprovedBaselineHash(), baseline.BaselineVersion);
      evidenceReady = true;
      Log("Evidence created: " + evidenceFolder);
    }
    void Log(string text) { string folder = Path.Combine(storageRoot, "Logs"); EvidenceStore.PrivateDirectory(folder); string path = Path.Combine(folder, "Scanner.log"); EvidenceStore.RejectLinks(path); File.AppendAllText(path, DateTime.Now.ToString("s") + " " + text + Environment.NewLine); }
  }
}
