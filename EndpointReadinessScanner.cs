// APPTA v1.5.1. Native .NET Framework Windows Forms application.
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
    public bool Required { get; set; }
    public string MinimumVersion { get; set; }
  }

  /// <summary>Miembros permitidos del grupo local Administradores.</summary>
  public class AdminRule { public List<string> AllowedMembers { get; set; } }

  /// <summary>Parámetros esperados para BitLocker.</summary>
  public class BitLockerRule { public bool Required { get; set; } public int MinimumEncryptionPercentage { get; set; } public bool RequireProtection { get; set; } }

  /// <summary>Edición y nivel mínimo de Windows aprobado.</summary>
  public class WindowsRule { public string Edition { get; set; } public string MinimumBuild { get; set; } public int MinimumUBR { get; set; } public List<string> ApprovedKB { get; set; } }

  /// <summary>Determina si el equipo debe estar al día y sin reinicio pendiente.</summary>
  public class WindowsUpdateRule { public bool Required { get; set; } public bool RequireNoPendingUpdates { get; set; } public bool RequireNoReboot { get; set; } }

  /// <summary>Define la red Wi-Fi corporativa requerida.</summary>
  public class CorporateWifiRule { public bool Required { get; set; } public string Ssid { get; set; } }

  /// <summary>Archivo Baseline.json deserializado para el escaneo.</summary>
  public class Baseline {
    public string BaselineVersion { get; set; }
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
    private readonly Image indra = LoadLogo("Indra");
    private readonly Image chalco = LoadLogo("Chalco");
    private static Image LoadLogo(string name) {
      using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("EndpointReadinessScanner.Brand." + name + ".png")) {
        if (stream == null) throw new InvalidOperationException("Falta el logo integrado de " + name + ". Revise los recursos de compilación.");
        using (var source = Image.FromStream(stream)) return new Bitmap(source);
      }
    }
    public HeaderPanel() {
      DoubleBuffered = true;
      BackColor = Color.FromArgb(15, 23, 42);
    }
    protected override void OnPaint(PaintEventArgs e) {
      base.OnPaint(e);
      e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
      Rectangle rect = new Rectangle(0, 0, Width, Height);
      if (Width <= 0 || Height <= 0) return;
      using (LinearGradientBrush b = new LinearGradientBrush(rect, Color.FromArgb(15, 23, 42), Color.FromArgb(30, 58, 138), LinearGradientMode.Horizontal)) {
        e.Graphics.FillRectangle(b, rect);
      }
      using (Pen p = new Pen(Color.FromArgb(59, 130, 246), 2)) {
        e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1);
      }
      e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
      DrawLogo(e.Graphics, indra, new Rectangle(16, 12, 180, 62), new Rectangle(165, 145, 1010, 240));
      DrawLogo(e.Graphics, chalco, new Rectangle(Width - 88, 8, 72, 70), new Rectangle(0, 0, chalco.Width, chalco.Height));
    }
    private static void DrawLogo(Graphics graphics, Image logo, Rectangle card, Rectangle source) {
      // Capas redondeadas de opacidad creciente suavizan el borde sobre el azul.
      for (int inset = 0; inset <= 6; inset++) {
        Rectangle box = Rectangle.Inflate(card, -inset, -inset);
        int radius = Math.Max(3, 10 - inset);
        using (var path = new GraphicsPath()) {
          path.AddArc(box.Left, box.Top, radius * 2, radius * 2, 180, 90);
          path.AddArc(box.Right - radius * 2, box.Top, radius * 2, radius * 2, 270, 90);
          path.AddArc(box.Right - radius * 2, box.Bottom - radius * 2, radius * 2, radius * 2, 0, 90);
          path.AddArc(box.Left, box.Bottom - radius * 2, radius * 2, radius * 2, 90, 90);
          path.CloseFigure();
          using (var brush = new SolidBrush(Color.FromArgb(inset == 6 ? 255 : 20 + inset * 18, Color.White)))
            graphics.FillPath(brush, path);
        }
      }
      float scale = Math.Min((card.Width - 24f) / source.Width, (card.Height - 24f) / source.Height);
      float width = source.Width * scale, height = source.Height * scale;
      graphics.DrawImage(logo, new RectangleF(card.X + (card.Width - width) / 2, card.Y + (card.Height - height) / 2, width, height), source, GraphicsUnit.Pixel);
    }
    protected override void Dispose(bool disposing) {
      if (disposing) { indra.Dispose(); chalco.Dispose(); }
      base.Dispose(disposing);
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
      try {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new ScannerForm());
      } catch (Exception ex) {
        try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs", "StartupErrors.log"), DateTime.Now.ToString("s") + " " + ex + Environment.NewLine); } catch { }
        MessageBox.Show("No se pudo iniciar APPTA. Revise Logs\\StartupErrors.log.\r\n\r\n" + ex.Message, "Error de inicio", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }
  }

  public class ScannerForm : Form {
    private const string Version = "1.5.1";

    // Estado de la ejecución.
    private string root;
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

    public ScannerForm() {
      voice = new ScanVoiceAnnouncer(message => Log("VOZ: " + message));
      FormClosed += (s, e) => voice.Dispose();
      root = Path.GetDirectoryName(Application.ExecutablePath);
      Text = "APPTA v" + Version;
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
        Text = "APPTA",
        ForeColor = Color.White,
        BackColor = Color.Transparent,
        Font = new Font("Segoe UI", 18, FontStyle.Bold),
        AutoSize = true,
        Location = new Point(20, 8)
      };

      var subtitle = new Label {
        Text = "Validación automatizada de preparación de endpoints Windows",
        ForeColor = Color.FromArgb(203, 213, 225),
        BackColor = Color.Transparent,
        Font = new Font("Segoe UI", 9),
        AutoSize = true,
        Location = new Point(22, 38)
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
      Action arrangeHeader = () => {
        int center = 208 + Math.Max(0, header.ClientSize.Width - 312) / 2;
        productName.Location = new Point(center - productName.Width / 2, 8);
        subtitle.Location = new Point(center - subtitle.Width / 2, 39);
        versionBadge.Location = new Point(center - versionBadge.Width / 2, 59);
        header.Invalidate();
      };
      header.Resize += (s, e) => arrangeHeader();
      arrangeHeader();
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
      evidence.Click += (s, e) => { if (Directory.Exists(evidenceFolder)) Process.Start("explorer.exe", evidenceFolder); };
      actions.Controls.Add(evidence);

      bottom.Controls.Add(actions);
      bottom.Resize += (s, e) => {
        progressBar.Width = bottom.ClientSize.Width - 40;
        actions.Location = new Point(Math.Max(20, bottom.ClientSize.Width - actions.Width - 20), bottom.ClientSize.Height - actions.Height - 10);
      };
      actions.BringToFront();
      Controls.Add(bottom);

      // Organización Responsiva de Controles en Pantalla
      Action arrangeLayout = () => {
        int hHeader = 88, hInfo = 104, hFooter = 160;
        header.Bounds = new Rectangle(0, 0, ClientSize.Width, hHeader);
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

    void CreateMiniCards() {
      miniCards.Clear();
      info.Controls.Clear();

      var items = new Tuple<string, Label>[] {
        Tuple.Create("NOMBRE EQUIPO", deviceHost),
        Tuple.Create("MARCA", deviceManufacturer),
        Tuple.Create("MODELO", deviceModel),
        Tuple.Create("TIPO DE EQUIPO", deviceSystemType),
        Tuple.Create("USUARIO", deviceUser),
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
        ClearPreviousEvidence();
        results.Clear();
        Bind();
        started = DateTime.Now;
        SetFinal("ESCANEANDO EQUIPO...", Color.DarkGoldenrod);

        string path = Path.Combine(root, "Baseline.json");
        if (!File.Exists(path)) throw new Exception("No existe Baseline.json.");
        baselineSnapshot = File.ReadAllText(path);
        baseline = new JavaScriptSerializer().Deserialize<Baseline>(baselineSnapshot);

        device = await Task.Run(() => GetDevice());
        DisplayDevice();

        var checks = CreateChecks();

        for (int i = 0; i < checks.Length; i++) {
          int currentPercent = ((i + 1) * 100) / checks.Length;
          progressText.Text = "[" + (i + 1) + " / " + checks.Length + "] Validando: " + GetControlShortName(i) + "...";
          SetLoading(true, progressText.Text, currentPercent);

          ScanResult r = await ScanWorkflow.EvaluateAsync(i, checks[i]);
          results.Add(r);
          selectedIndex = results.Count - 1;
          Bind();
          ShowDetails();
          await Task.Delay(80);
        }

        completeScan = ScanWorkflow.IsComplete(results);
        var failing = results.Where(r => r.Critical && r.Status != "OK").ToList();
        SetFinal(failing.Count == 0 ? "APTO PARA ENTREGA" : "NO APTO PARA ENTREGA", failing.Count == 0 ? Color.FromArgb(22, 101, 52) : Color.FromArgb(180, 35, 24));
        CreateEvidence();
        SetLoading(false, "Validación terminada. Evidencia generada automáticamente.", 100);
        voice.AnnounceResults(results);
      } catch (Exception ex) {
        results.Add(Result("Baseline / inicialización", "NO EVALUADO", "Baseline.json válido", "", ex.Message, "Revise Baseline.json y vuelva a ejecutar."));
        Bind();
        SetFinal("NO APTO PARA ENTREGA", Color.Firebrick);
        SetLoading(false, "Error de inicialización. Revise Logs\\Scanner.log.", 0);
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
      scan.Enabled = !isScanning;
      copySummary.Enabled = !isScanning;
      evidence.Enabled = !isScanning && evidenceReady && Directory.Exists(evidenceFolder);
      openPdf.Enabled = !isScanning && evidenceReady && File.Exists(pdfPath);
      revalidate.Enabled = !isScanning && completeScan && ScanWorkflow.IsComplete(results) && results.Any(r => r.Status != "OK");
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
        string currentBaseline = File.ReadAllText(Path.Combine(root, "Baseline.json"));
        Device currentDevice = await Task.Run(() => GetDevice());
        ScanWorkflow.ValidateRevalidationContext(baselineSnapshot, currentBaseline, device, currentDevice);
        device = currentDevice;
        DisplayDevice();
        SetFinal("REVALIDANDO PENDIENTES...", Color.DarkGoldenrod);
        evaluated = true;
        evidenceReady = false;
        await ScanWorkflow.RevalidateAsync(results, CreateChecks(), (index, count, total) => {
          selectedIndex = index;
          Bind();
          ShowDetails();
          SetLoading(true, "[" + count + " / " + total + "] Revalidado: " + GetControlShortName(index), count * 100 / total);
        });
        revalidations++;
        bool ready = ScanWorkflow.IsReady(results);
        SetFinal(ready ? "APTO PARA ENTREGA" : "NO APTO PARA ENTREGA", ready ? Color.FromArgb(22, 101, 52) : Color.FromArgb(180, 35, 24));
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
        case 2: return "Agentes de seguridad (10 Controles)";
        case 3: return "Software base (14 Apps)";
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
        if (allowed == null || allowed.Count == 0) return Result("Administradores locales", "ADVERTENCIA", "Miembros autorizados definidos en Baseline.json", details, "No se puede comparar sin una lista autorizada.", "Configure LocalAdministrators.AllowedMembers.");
        var bad = members.Where(m => !allowed.Contains(m, StringComparer.OrdinalIgnoreCase)).ToList();
        return bad.Count > 0 ? Result("Administradores locales", "FALLA", "Solo: " + string.Join(", ", allowed), details, "Miembros no autorizados: " + string.Join(", ", bad), "Retire los miembros no autorizados y revalide.") : Result("Administradores locales", "OK", "Solo: " + string.Join(", ", allowed), details, "", "");
      } catch (Exception e) { return Result("Administradores locales", "NO EVALUADO", "Consultar grupo SID S-1-5-32-544", "", e.Message, "Ejecute como administrador y revalide."); }
    }

    /// <summary>Verifica BitLocker usando WMI nativo en C# (sin cmd/powershell), con fallback a manage-bde si es necesario.</summary>
    ScanResult CheckBitLocker() {
      try {
        var statuses = new List<string>();
        int active = 0, inactive = 0, unknown = 0;

        try {
          using (var s = new ManagementObjectSearcher(@"root\CIMV2\Security\MicrosoftVolumeEncryption", "SELECT DriveLetter, ProtectionStatus FROM Win32_EncryptableVolume")) {
            foreach (ManagementObject o in s.Get()) {
              string driveLetter = ("" + o["DriveLetter"]).Trim();
              if (string.IsNullOrEmpty(driveLetter)) continue;
              int protection = Convert.ToInt32(o["ProtectionStatus"]);
              if (protection == 1) {
                statuses.Add(driveLetter + "  —  ACTIVO");
                active++;
              } else {
                statuses.Add(driveLetter + "  —  DESACTIVADO");
                inactive++;
              }
            }
          }
        } catch { }

        if (statuses.Count == 0) {
          foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)) {
            string output = RunRaw("manage-bde.exe", "-status " + drive.Name.TrimEnd('\\'));
            bool isActive = Regex.IsMatch(output, @"Protection\s+On|Protecci.n\s+activad|Protecci.n\s+habilitad", RegexOptions.IgnoreCase);
            bool isInactive = Regex.IsMatch(output, @"Protection\s+Off|Protecci.n\s+desactivad|not BitLocker protected|no est. protegido por BitLocker|no est. cifrado con BitLocker", RegexOptions.IgnoreCase);
            if (isActive) { statuses.Add(drive.Name + "  —  ACTIVO"); active++; }
            else if (isInactive) { statuses.Add(drive.Name + "  —  DESACTIVADO"); inactive++; }
            else {
              var statusLine = Regex.Match(output, @"(?im)^\s*(?:Protection Status|Estado de protecci.n)\s*:\s*(.+)$");
              statuses.Add(drive.Name + "  —  NO EVALUADO" + (statusLine.Success ? " (" + statusLine.Groups[1].Value.Trim() + ")" : ""));
              unknown++;
            }
          }
        }

        if (statuses.Count == 0) return Result("BitLocker", "NO EVALUADO", "BitLocker activo en las unidades fijas.", "No se encontraron unidades fijas.", "No hay unidades para consultar.", "Revise las unidades del equipo.");
        string detected = string.Join("\r\n", statuses);
        if (inactive == 0 && unknown == 0) return Result("BitLocker", "OK", "BitLocker activo en todas las unidades fijas.", detected, "", "");
        if (inactive > 0) return Result("BitLocker", "FALLA", "BitLocker activo en todas las unidades fijas.", detected, "Hay una o más unidades sin BitLocker activo.", "Active BitLocker en las unidades indicadas antes de entregar el equipo.");
        return Result("BitLocker", "NO EVALUADO", "BitLocker activo en las unidades fijas.", detected, "No se pudo obtener el estado de una o más unidades.", "Revise los permisos administrativos y vuelva a validar.");
      } catch (Exception e) { return Result("BitLocker", "NO EVALUADO", "BitLocker activo en las unidades fijas.", "", e.Message, "Ejecute como administrador y vuelva a validar."); }
    }

    /// <summary>Auditoría exhaustiva de los 10 agentes de seguridad y servicios de protección solicitados.</summary>
    ScanResult CheckAgents() {
      var allInstalled = Installed();
      var d = new List<string>();
      var p = new List<string>();

      bool isHpDevice = device != null && !string.IsNullOrWhiteSpace(device.Manufacturer) &&
                        Regex.IsMatch(device.Manufacturer, @"\b(HP|Hewlett-Packard)\b", RegexOptions.IgnoreCase);

      // 1. Cortex XDR
      var cortexApp = FindMatchingSoftware(allInstalled, "Cortex");
      string cortexService = CheckServicesStatus(new[] { "pmpsys", "cortex", "cpm", "cyveraservice" });
      if (cortexApp != null || cortexService.Contains("Running")) {
        string ver = cortexApp != null && !string.IsNullOrWhiteSpace(cortexApp.DisplayVersion) ? " v" + cortexApp.DisplayVersion : "";
        d.Add("• Cortex XDR: INSTALADO" + ver + " | Servicio: " + cortexService);
        if (cortexService.Contains("Stopped") || cortexService.Contains("No instalado")) {
          p.Add("Cortex XDR: Servicio detenido o inactivo");
        }
      } else {
        d.Add("• Cortex XDR: NO INSTALADO");
        p.Add("Cortex XDR: No instalado en el equipo");
      }

      // 2. GlobalProtect
      var gpApp = FindMatchingSoftware(allInstalled, "GlobalProtect");
      string gpService = CheckServicesStatus(new[] { "PanGPS" });
      if (gpApp != null || gpService.Contains("Running")) {
        string ver = gpApp != null && !string.IsNullOrWhiteSpace(gpApp.DisplayVersion) ? " v" + gpApp.DisplayVersion : "";
        d.Add("• GlobalProtect: INSTALADO" + ver + " | Servicio: " + gpService);
        if (gpService.Contains("Stopped") || gpService.Contains("No instalado")) {
          p.Add("GlobalProtect: Servicio PanGPS detenido o no instalado");
        }
      } else {
        d.Add("• GlobalProtect: NO INSTALADO");
        p.Add("GlobalProtect: No instalado en el equipo");
      }

      // 3. Endpoint Central
      var ecApp = FindMatchingSoftware(allInstalled, "Endpoint Central") ?? FindMatchingSoftware(allInstalled, "Desktop Central");
      string ecService = CheckServicesStatus(new[] { "DesktopCentralAgent", "MEDCProcessHost" });
      if (ecApp != null || ecService.Contains("Running")) {
        string ver = ecApp != null && !string.IsNullOrWhiteSpace(ecApp.DisplayVersion) ? " v" + ecApp.DisplayVersion : "";
        d.Add("• Endpoint Central: INSTALADO" + ver + " | Servicio: " + ecService);
      } else {
        d.Add("• Endpoint Central: NO INSTALADO");
        p.Add("Endpoint Central: No instalado en el equipo");
      }

      // 4. Intel EMA
      var emaApp = FindMatchingSoftware(allInstalled, "Intel EMA") ?? FindMatchingSoftware(allInstalled, "EMA Agent");
      string emaService = CheckServicesStatus(new[] { "EMAService", "IntelEMA" });
      if (emaApp != null || emaService.Contains("Running")) {
        string ver = emaApp != null && !string.IsNullOrWhiteSpace(emaApp.DisplayVersion) ? " v" + emaApp.DisplayVersion : "";
        d.Add("• Intel EMA: INSTALADO" + ver + " | Servicio: " + emaService);
      } else {
        d.Add("• Intel EMA: NO INSTALADO");
        p.Add("Intel EMA: No instalado en el equipo");
      }

      // 5. Qualys Cloud Agent (Opcional según baseline)
      var qualysApp = FindMatchingSoftware(allInstalled, "Qualys");
      string qualysService = CheckServicesStatus(new[] { "QualysAgent" });
      if (qualysApp != null || qualysService.Contains("Running")) {
        string ver = qualysApp != null && !string.IsNullOrWhiteSpace(qualysApp.DisplayVersion) ? " v" + qualysApp.DisplayVersion : "";
        d.Add("• Qualys Cloud Agent: INSTALADO" + ver + " | Servicio: " + qualysService);
      } else {
        d.Add("• Qualys Cloud Agent: NO INSTALADO (Opcional)");
      }

      // 6. ADSelfService Plus (Opcional según baseline)
      var adspApp = FindMatchingSoftware(allInstalled, "ADSelfService");
      string adspService = CheckServicesStatus(new[] { "ADSelfServicePlusAgent", "ADSSPAgent" });
      if (adspApp != null || adspService.Contains("Running")) {
        string ver = adspApp != null && !string.IsNullOrWhiteSpace(adspApp.DisplayVersion) ? " v" + adspApp.DisplayVersion : "";
        d.Add("• ADSelfService Plus: INSTALADO" + ver + " | Servicio: " + adspService);
      } else {
        d.Add("• ADSelfService Plus: NO INSTALADO (Opcional)");
      }

      // 7. HP Image Assistant (Solo equipos HP)
      if (isHpDevice) {
        var hpiaApp = FindMatchingSoftware(allInstalled, "HP Image Assistant") ?? FindMatchingSoftware(allInstalled, "HPIA");
        if (hpiaApp != null) {
          string ver = !string.IsNullOrWhiteSpace(hpiaApp.DisplayVersion) ? " v" + hpiaApp.DisplayVersion : "";
          d.Add("• HP Image Assistant: INSTALADO" + ver);
        } else {
          d.Add("• HP Image Assistant: NO INSTALADO (Requerido para HP)");
          p.Add("HP Image Assistant: No instalado en equipo HP");
        }
      } else {
        d.Add("• HP Image Assistant: No aplica (Equipo " + (device.Manufacturer ?? "No HP") + ")");
      }

      // 8. HP Insight (Solo modelos HP correspondientes)
      if (isHpDevice) {
        var hpiApp = FindMatchingSoftware(allInstalled, "HP Insight") ?? FindMatchingSoftware(allInstalled, "HP System Health");
        string hpiService = CheckServicesStatus(new[] { "HPAgent", "HPAppHelper", "HPHealthCheck" });
        if (hpiApp != null || hpiService.Contains("Running")) {
          string ver = hpiApp != null && !string.IsNullOrWhiteSpace(hpiApp.DisplayVersion) ? " v" + hpiApp.DisplayVersion : "";
          d.Add("• HP Insight: INSTALADO" + ver + " | Servicio: " + hpiService);
        } else {
          d.Add("• HP Insight: NO INSTALADO (Opcional para HP)");
        }
      } else {
        d.Add("• HP Insight: No aplica (Equipo " + (device.Manufacturer ?? "No HP") + ")");
      }

      // 9 y 10. Estados explícitos; nunca inferir protección de un servicio iniciado.
      bool agentFailure = p.Any();
      ProtectionCheck av = NativeSecurityChecks.ReadAntivirus();
      ProtectionCheck fw = GetActiveFirewallInfo();
      d.Add("Antivirus: " + av.Details);
      d.Add("Firewall: " + fw.Details);
      if (av.Status != "OK") p.Add("Antivirus: " + av.Details);
      if (fw.Status != "OK") p.Add("Firewall: " + fw.Details);
      bool knownFailure = agentFailure || av.Status == "FALLA" || fw.Status == "FALLA";
      string status = knownFailure ? "FALLA" : p.Any() ? "NO EVALUADO" : "OK";
      return Result("Agentes de seguridad", status, "Agentes de seguridad y protección instalados y activos",
        string.Join("\r\n", d), string.Join("\r\n", p),
        status == "OK" ? "" : "Revise los agentes requeridos, el Centro de seguridad y los perfiles de firewall en uso; vuelva a validar.");
    }

    static string CheckServicesStatus(string[] serviceNames) {
      if (serviceNames == null || serviceNames.Length == 0) return "No especificado";
      foreach (string sName in serviceNames) {
        try {
          using (var s = new ServiceController(sName)) {
            var st = s.Status.ToString();
            if (st == "Running") return "ACTIVO (Running)";
            return "DETENIDO (" + st + ")";
          }
        } catch { }
      }
      return "No instalado como servicio";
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
        var found = FindMatchingSoftware(allInstalled, r.Name);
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

    SoftwareInfo FindMatchingSoftware(List<SoftwareInfo> installedList, string targetName) {
      if (installedList == null || string.IsNullOrWhiteSpace(targetName)) return null;
      var patterns = GetSoftwarePatterns(targetName);
      foreach (var app in installedList) {
        if (string.IsNullOrWhiteSpace(app.DisplayName)) continue;
        foreach (var pattern in patterns) {
          if (Regex.IsMatch(app.DisplayName, pattern, RegexOptions.IgnoreCase)) return app;
        }
      }
      return null;
    }

    List<string> GetSoftwarePatterns(string name) {
      var list = new List<string>();
      string clean = name.Trim();

      if (clean.IndexOf("Adobe Acrobat Reader", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Adobe Acrobat Reader"); list.Add(@"Adobe Reader"); list.Add(@"Acrobat Reader");
      } else if (clean.IndexOf("Adobe AIR", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Adobe AIR");
      } else if (clean.IndexOf("Office", StringComparison.OrdinalIgnoreCase) >= 0 || clean.IndexOf("Microsoft 365", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Microsoft 365"); list.Add(@"Microsoft Office"); list.Add(@"Office 16"); list.Add(@"Office 201"); list.Add(@"Office 202");
      } else if (clean.IndexOf("SketchUp Viewer", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"SketchUp Viewer"); list.Add(@"Trimble SketchUp Viewer");
      } else if (clean.IndexOf("Autodesk DWG TrueView", StringComparison.OrdinalIgnoreCase) >= 0 || clean.IndexOf("DWG TrueView", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Autodesk DWG TrueView"); list.Add(@"DWG TrueView");
      } else if (clean.IndexOf("K-Lite", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"K-Lite Codec Pack"); list.Add(@"K-Lite Mega"); list.Add(@"K-Lite");
      } else if (clean.IndexOf("IdeaShare", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Huawei IdeaShare"); list.Add(@"IdeaShare");
      } else if (clean.IndexOf("Google Chrome", StringComparison.OrdinalIgnoreCase) >= 0 || clean.Equals("Chrome", StringComparison.OrdinalIgnoreCase)) {
        list.Add(@"Google Chrome");
      } else if (clean.IndexOf("Google Earth", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Google Earth Pro"); list.Add(@"Google Earth");
      } else if (clean.IndexOf("Teams", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Microsoft Teams"); list.Add(@"MSTeams");
      } else if (clean.IndexOf("Zoom", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Zoom Workplace"); list.Add(@"Zoom Meetings"); list.Add(@"Zoom");
      } else if (clean.IndexOf("Webex", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Cisco Webex"); list.Add(@"Webex Meetings"); list.Add(@"Webex");
      } else if (clean.IndexOf("Power BI", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Microsoft Power BI Desktop"); list.Add(@"Power BI Desktop"); list.Add(@"Power BI");
      } else if (clean.IndexOf("Citrix Workspace", StringComparison.OrdinalIgnoreCase) >= 0 || clean.IndexOf("Citrix", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Citrix Workspace"); list.Add(@"Citrix Receiver");
      } else if (clean.IndexOf("Xerox Workplace", StringComparison.OrdinalIgnoreCase) >= 0 || clean.IndexOf("Xerox", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Xerox Workplace Cloud Client"); list.Add(@"Xerox Workplace"); list.Add(@"Xerox Print");
      } else if (clean.IndexOf("Cortex", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Cortex XDR"); list.Add(@"Cortex"); list.Add(@"Palo Alto Networks Cortex"); list.Add(@"Cyvera");
      } else if (clean.IndexOf("GlobalProtect", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"GlobalProtect"); list.Add(@"Palo Alto Networks GlobalProtect");
      } else if (clean.IndexOf("Endpoint Central", StringComparison.OrdinalIgnoreCase) >= 0 || clean.IndexOf("Desktop Central", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"ManageEngine Endpoint Central"); list.Add(@"Endpoint Central"); list.Add(@"Desktop Central Agent");
      } else if (clean.IndexOf("Intel EMA", StringComparison.OrdinalIgnoreCase) >= 0 || clean.IndexOf("EMA", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Intel\(R\) Endpoint Management Assistant"); list.Add(@"Intel EMA"); list.Add(@"EMA Agent");
      } else if (clean.IndexOf("Qualys", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"Qualys Cloud Agent"); list.Add(@"Qualys");
      } else if (clean.IndexOf("ADSelfService", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"ManageEngine ADSelfService Plus"); list.Add(@"ADSelfService Plus"); list.Add(@"ADSSPAgent");
      } else if (clean.IndexOf("HP Image Assistant", StringComparison.OrdinalIgnoreCase) >= 0 || clean.Equals("HPIA", StringComparison.OrdinalIgnoreCase)) {
        list.Add(@"HP Image Assistant"); list.Add(@"HPIA");
      } else if (clean.IndexOf("HP Insight", StringComparison.OrdinalIgnoreCase) >= 0) {
        list.Add(@"HP Insight Diagnostics"); list.Add(@"HP Insight"); list.Add(@"HP System Health");
      } else {
        list.Add(Regex.Escape(clean));
      }
      return list;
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

                  if (string.IsNullOrWhiteSpace(version) && !string.IsNullOrWhiteSpace(installLoc) && Directory.Exists(installLoc)) {
                    try {
                      foreach (var exe in Directory.GetFiles(installLoc, "*.exe", SearchOption.TopDirectoryOnly)) {
                        var fi = FileVersionInfo.GetVersionInfo(exe);
                        if (!string.IsNullOrWhiteSpace(fi.FileVersion)) { version = fi.FileVersion; break; }
                        if (!string.IsNullOrWhiteSpace(fi.ProductVersion)) { version = fi.ProductVersion; break; }
                      }
                    } catch { }
                  }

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
        var w = baseline.Windows;
        if (w == null) return Result("Windows / KB", "NO EVALUADO", "Configuración Windows", "", "Falta la sección Windows.", "Complete Baseline.json.");
        var issues = new List<string>();
        if (!string.IsNullOrWhiteSpace(w.Edition) && device.Windows.IndexOf(w.Edition, StringComparison.OrdinalIgnoreCase) < 0) issues.Add("Edición requerida: " + w.Edition);
        int mb; if (int.TryParse(w.MinimumBuild, out mb) && int.Parse(device.Build) < mb) issues.Add("Build mínimo: " + mb);
        if (w.MinimumUBR > 0 && device.UBR < w.MinimumUBR) issues.Add("UBR mínimo: " + w.MinimumUBR);
        var kb = new List<string>();
        using (var s = new ManagementObjectSearcher("SELECT HotFixID FROM Win32_QuickFixEngineering"))
          foreach (ManagementObject o in s.Get()) kb.Add("" + o["HotFixID"]);
        foreach (var k in w.ApprovedKB ?? new List<string>()) if (!kb.Contains(k, StringComparer.OrdinalIgnoreCase)) issues.Add("KB faltante: " + k);
        string det = "Edición: " + device.Windows + "\r\nBuild: " + device.Build + "." + device.UBR + "\r\nKB instaladas: " + string.Join(", ", kb);
        return issues.Any() ? Result("Windows / KB", "FALLA", "Edición, build, UBR y KB según baseline", det, string.Join("\r\n", issues), "Instale las actualizaciones aprobadas y revalide.") : Result("Windows / KB", "OK", "Edición, build, UBR y KB según baseline", det, "", "");
      } catch (Exception e) { return Result("Windows / KB", "NO EVALUADO", "Consultar Windows y KB", "", e.Message, "Revise permisos y revalide."); }
    }

    ScanResult CheckWindowsUpdate() { return RunOnSta(CheckWindowsUpdateCore); }

    ScanResult CheckWindowsUpdateCore() {
      try {
        var rule = baseline.WindowsUpdate;
        if (rule == null) return Result("Windows Update", "ADVERTENCIA", "Reglas de Windows Update definidas en Baseline.json", "No hay reglas configuradas.", "No se puede validar Windows Update sin la sección WindowsUpdate.", "Configure WindowsUpdate en Baseline.json.");
        if (!rule.Required) return Result("Windows Update", "OK", "Control Windows Update no requerido", "Control deshabilitado en Baseline.json.", "", "");
        Type sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
        Type systemInfoType = Type.GetTypeFromProgID("Microsoft.Update.SystemInfo");
        if (sessionType == null || systemInfoType == null) throw new Exception("La API de Windows Update no está disponible en este equipo.");
        object session = Activator.CreateInstance(sessionType);
        object searcher = ComMethod(session, "CreateUpdateSearcher");
        ComPropertySet(searcher, "Online", true);
        ComPropertySet(searcher, "ServerSelection", 2);
        object searchResult = ComMethod(searcher, "Search", "IsInstalled=0 and IsHidden=0");
        object updates = ComProperty(searchResult, "Updates");
        int updateCount = Convert.ToInt32(ComProperty(updates, "Count"));
        var titles = new List<string>();
        for (int i = 0; i < Math.Min(updateCount, 10); i++) { object update = ComIndexedProperty(updates, "Item", i); titles.Add("- " + Convert.ToString(ComProperty(update, "Title"))); }
        object systemInfo = Activator.CreateInstance(systemInfoType);
        bool rebootRequired = Convert.ToBoolean(ComProperty(systemInfo, "RebootRequired"));
        var detected = new List<string> { "Actualizaciones pendientes: " + updateCount, "Reinicio pendiente: " + (rebootRequired ? "Sí" : "No") };
        if (titles.Any()) { detected.Add(""); detected.Add("ACTUALIZACIONES DEL SISTEMA PENDIENTES (REQUIERE ATENCIÓN):"); detected.AddRange(titles); if (updateCount > titles.Count) detected.Add("- y " + (updateCount - titles.Count) + " más"); }
        var problems = new List<string>();
        if (rule.RequireNoPendingUpdates && updateCount > 0) problems.Add(updateCount + " actualización(es) pendiente(s).");
        if (rule.RequireNoReboot && rebootRequired) problems.Add("Hay un reinicio pendiente para completar actualizaciones.");
        return problems.Any() ? Result("Windows Update", "ADVERTENCIA", "Sin actualizaciones ni reinicios pendientes.", string.Join("\r\n", detected), string.Join("\r\n", problems), "Instale las actualizaciones indicadas, reinicie si se solicita y vuelva a ejecutar el escaneo.") : Result("Windows Update", "OK", "Sin actualizaciones ni reinicios pendientes.", string.Join("\r\n", detected), "", "");
      } catch (Exception e) { return Result("Windows Update", "NO EVALUADO", "Consultar actualizaciones pendientes de Windows", "", RootExceptionMessage(e), "Compruebe el servicio Windows Update, la conectividad y vuelva a validar."); }
    }

    static object ComProperty(object value, string name) { return value.GetType().InvokeMember(name, BindingFlags.GetProperty, null, value, null); }
    static object ComIndexedProperty(object value, string name, int index) { return value.GetType().InvokeMember(name, BindingFlags.GetProperty, null, value, new object[] { index }); }
    static void ComPropertySet(object value, string name, object propertyValue) { value.GetType().InvokeMember(name, BindingFlags.SetProperty, null, value, new[] { propertyValue }); }
    static object ComMethod(object value, string name, params object[] arguments) { return value.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, value, arguments); }
    static string RootExceptionMessage(Exception exception) { while (exception.InnerException != null) exception = exception.InnerException; return exception.Message; }
    static ScanResult RunOnSta(Func<ScanResult> action) {
      ScanResult result = null; Exception error = null;
      var thread = new Thread(() => { try { result = action(); } catch (Exception e) { error = e; } });
      thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
      if (error != null) throw error;
      return result;
    }

    ScanResult CheckCorporateWifi() {
      try {
        var wifi = baseline.CorporateWifi;
        if (wifi != null && !wifi.Required)
          return Result("Wi-Fi corporativa", "OK", "Control Wi-Fi no requerido", "Control deshabilitado en Baseline.json.", "", "");
        if (wifi == null || string.IsNullOrWhiteSpace(wifi.Ssid) || Encoding.UTF8.GetByteCount(wifi.Ssid) > 32)
          return Result("Wi-Fi corporativa", "ADVERTENCIA", "SSID corporativo válido definido en Baseline.json", "SSID ausente o inválido.", "Configure un SSID de hasta 32 bytes.", "Revise CorporateWifi.Ssid.");
        ProtectionCheck check = NativeSecurityChecks.EvaluateWifi(wifi.Ssid, NativeSecurityChecks.ReadWifi());
        return Result("Wi-Fi corporativa", check.Status, "Conexión activa al SSID: " + wifi.Ssid, check.Details,
          check.Status == "OK" ? "" : check.Status == "NO EVALUADO" ? "No se pudo consultar la conexión Wi-Fi." : "El equipo no tiene una conexión activa al SSID corporativo requerido.",
          check.Status == "OK" ? "" : check.Status == "NO EVALUADO" ? "Revise el servicio WLAN AutoConfig y los permisos de ubicación de Windows; vuelva a validar." : "Conecte el equipo a " + wifi.Ssid + " y vuelva a ejecutar el escaneo.");
      } catch (Exception e) {
        return Result("Wi-Fi corporativa", "NO EVALUADO", "Consultar la conexión Wi-Fi corporativa", "", e.Message,
          "Revise el servicio WLAN AutoConfig y los permisos de ubicación de Windows; vuelva a validar.");
      }
    }

    static int MatchInt(string s, string p) { var m = Regex.Match(s, p, RegexOptions.IgnoreCase); int n; return m.Success && int.TryParse(m.Groups[1].Value, out n) ? n : 0; }
    static string Run(string file, string args) { var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true }); string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(); if (p.ExitCode != 0) throw new Exception(o); return o; }
    static string RunRaw(string file, string args) { var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true }); string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(); return o; }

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

    void ClearPreviousEvidence() {
      string evidenceRoot = Path.Combine(root, "Evidence");
      Directory.CreateDirectory(evidenceRoot);
      foreach (string item in Directory.GetFileSystemEntries(evidenceRoot)) RemovePreviousEvidenceItem(item);
      evidenceFolder = null;
      evidenceReady = false;
      Log("Previous temporary evidence cleanup completed. Locked files are retried on the next full scan.");
    }

    void RemovePreviousEvidenceItem(string item) {
      try {
        if (Directory.Exists(item)) {
          foreach (string child in Directory.GetFileSystemEntries(item)) RemovePreviousEvidenceItem(child);
          if (Directory.GetFileSystemEntries(item).Length == 0) Directory.Delete(item);
        } else File.Delete(item);
      } catch (IOException ex) { Log("EVIDENCE CLEANUP PENDING: " + item + " | " + ex.Message); }
      catch (UnauthorizedAccessException ex) { Log("EVIDENCE CLEANUP PENDING: " + item + " | " + ex.Message); }
    }
    void CreateEvidence() {
      evidenceReady = false;
      var now = DateTime.Now;
      string serial = Regex.Replace(device.Serial ?? "UNKNOWN", @"[^a-zA-Z0-9._-]", "_");
      if (evidenceFolder == null) evidenceFolder = Path.Combine(root, "Evidence", now.ToString("yyyy"), now.ToString("MM"), serial + "_" + now.ToString("yyyyMMdd_HHmmss"));
      Directory.CreateDirectory(evidenceFolder);
      string final = ScanWorkflow.IsReady(results) ? "APTO PARA ENTREGA" : "NO APTO PARA ENTREGA";
      var data = new { Scanner = new { Name = "APPTA", Version }, BaselineVersion = baseline.BaselineVersion, Device = device, Execution = new { Date = started.ToString("yyyy-MM-dd"), Time = started.ToString("HH:mm:ss"), LastCompleted = now.ToString("s"), Revalidations = revalidations }, Results = results, FinalResult = final };
      File.WriteAllText(Path.Combine(evidenceFolder, "Resultado.json"), new JavaScriptSerializer().Serialize(data), Encoding.UTF8);
      File.WriteAllLines(Path.Combine(evidenceFolder, "Resumen.txt"), new[] { "APPTA " + Version, "Equipo: " + device.Hostname, "Marca: " + device.Manufacturer, "Modelo: " + device.Model, "Tipo: " + device.SystemType, "Serial: " + device.Serial, "Usuario: " + device.User, "Fecha Validación: " + device.ValidationDate, "Resultado: " + final, "" }.Concat(results.Select(r => "[" + r.Status + "] " + r.Name + " - " + r.Problem)), Encoding.UTF8);
      File.WriteAllText(Path.Combine(evidenceFolder, "Auditoria.log"), "Inicio: " + started.ToString("s") + "\r\nFin: " + DateTime.Now.ToString("s") + "\r\nResultado: " + final, Encoding.UTF8);
      pdfPath = Path.Combine(evidenceFolder, "Reporte.pdf");
      PdfReportWriter.Save(pdfPath, device, results, Version, baseline.BaselineVersion, started, now, revalidations);
      evidenceReady = true;
      Log("Evidence created: " + evidenceFolder);
    }
    void Log(string text) { Directory.CreateDirectory(Path.Combine(root, "Logs")); File.AppendAllText(Path.Combine(root, "Logs", "Scanner.log"), DateTime.Now.ToString("s") + " " + text + Environment.NewLine); }
  }
}
