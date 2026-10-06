using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EndpointReadinessScanner {
  // Only the selected-control dossier. The surrounding scanner layout stays unchanged.
  internal sealed class ControlDetailsView : UserControl {
    readonly Panel content = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
    readonly Label title = new Label();
    readonly Label caption = new Label();
    readonly Label status = new Label();
    readonly DetailIcon statusIcon = new DetailIcon();
    readonly DetailSection[] sections;
    readonly Button locationSettings = new Button { Text = "Revisar permisos de ubicación", Visible = false };
    bool arranging;

    internal ControlDetailsView() {
      BackColor = Color.White;
      Font = new Font("Segoe UI", 9f);
      content.BackColor = Color.White;
      Controls.Add(content);
      title.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
      title.ForeColor = Color.FromArgb(15, 23, 42);
      title.UseMnemonic = false;
      caption.Font = new Font("Segoe UI", 8.5f);
      caption.ForeColor = Color.FromArgb(100, 116, 139);
      status.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
      status.TextAlign = ContentAlignment.MiddleLeft;
      content.Controls.Add(title);
      content.Controls.Add(caption);
      content.Controls.Add(statusIcon);
      content.Controls.Add(status);
      sections = new[] {
        new DetailSection("Requisito esperado", DetailIconKind.Clipboard),
        new DetailSection("Valores detectados", DetailIconKind.Search),
        new DetailSection("Problemas o desviaciones", DetailIconKind.Alert),
        new DetailSection("Acción recomendada", DetailIconKind.Arrow)
      };
      foreach (var section in sections) content.Controls.Add(section);
      locationSettings.Height = 44;
      locationSettings.BackColor = Color.FromArgb(239, 246, 255);
      locationSettings.ForeColor = Color.FromArgb(37, 99, 235);
      locationSettings.Click += (s, e) => {
        try { DesktopLauncher.OpenLocationSettings(); }
        catch (Exception error) { MessageBox.Show(error.Message, "Permisos de Wi-Fi", MessageBoxButtons.OK, MessageBoxIcon.Information); }
      };
      content.Controls.Add(locationSettings);
      content.Resize += (s, e) => ArrangeContent();
      SetResult(null);
    }

    internal void SetResult(ScanResult result) {
      locationSettings.Visible = result != null && result.Name == "Wi-Fi corporativa" && result.Status == "NO EVALUADO";
      content.SuspendLayout();
      content.AutoScrollPosition = Point.Empty;
      title.Text = result == null ? "Detalle del control" : result.Name;
      caption.Text = result == null ? "Seleccione un control para revisar su expediente." :
        result.Critical ? "Control crítico · Resultado de la validación" : "Resultado de la validación";
      string state = result == null ? "NO EVALUADO" : result.Status;
      Color accent = state == "OK" ? Color.FromArgb(22, 101, 52) : state == "FALLA" ?
        Color.FromArgb(153, 27, 27) : state == "ADVERTENCIA" ? Color.FromArgb(146, 64, 14) : Color.FromArgb(71, 85, 105);
      status.Text = state;
      status.ForeColor = accent;
      statusIcon.ForeColor = accent;
      statusIcon.Kind = state == "OK" ? DetailIconKind.Check : state == "FALLA" ?
        DetailIconKind.Cross : state == "ADVERTENCIA" ? DetailIconKind.Alert : DetailIconKind.Clock;
      statusIcon.Invalidate();
      sections[0].SetText(result == null ? "Pendiente de selección." : result.Expected, false);
      sections[1].SetText(result == null ? "Sin datos disponibles." : result.Detected, false);
      sections[2].SetText(result == null ? "Pendiente de evaluación." : string.IsNullOrWhiteSpace(result.Problem) ?
        (state == "OK" ? "Sin desviaciones. El control cumple el requisito." : "No se registraron desviaciones; revise el estado de evaluación.") : result.Problem, state == "FALLA" || state == "ADVERTENCIA");
      sections[3].SetText(result == null ? "Seleccione un control de la lista." : string.IsNullOrWhiteSpace(result.Action) ?
        "Ninguna acción requerida." : result.Action, false);
      content.ResumeLayout();
      ArrangeContent();
    }

    int Px(int value) { return (int)Math.Round(value * Font.Size / 9f); }

    void ArrangeContent() {
      if (arranging || sections == null || content.ClientSize.Width < 60) return;
      arranging = true;
      try {
        // Reserve the scrollbar gutter so long content never needs horizontal scrolling.
        int left = Px(16);
        int gutter = content.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth;
        int width = Math.Max(40, content.ClientSize.Width - left * 2 - gutter);
        Point scroll = content.AutoScrollPosition;
        int y = Px(16);
        int height = title.GetPreferredSize(new Size(width, 0)).Height;
        title.Bounds = new Rectangle(left + scroll.X, y + scroll.Y, width, height);
        y += height + Px(5);
        height = caption.GetPreferredSize(new Size(width, 0)).Height;
        caption.Bounds = new Rectangle(left + scroll.X, y + scroll.Y, width, height);
        y += height + Px(10);
        statusIcon.Bounds = new Rectangle(left + scroll.X, y + scroll.Y, Px(20), Px(20));
        status.Bounds = new Rectangle(left + Px(28) + scroll.X, y + scroll.Y, width - Px(28), Px(20));
        y += Px(36);
        foreach (var section in sections) {
          height = section.MeasureHeight(width);
          section.Bounds = new Rectangle(left + scroll.X, y + scroll.Y, width, height);
          y += height + Px(12);
        }
        if (locationSettings.Visible) { locationSettings.Bounds = new Rectangle(left + scroll.X, y + scroll.Y, Math.Min(width, Px(300)), Px(44)); y += Px(56); }
        content.AutoScrollMinSize = new Size(0, y + Px(4));
      } finally { arranging = false; }
    }
  }

  internal sealed class DetailSection : RoundedPanel {
    readonly Label heading = new Label();
    readonly Label value = new Label();
    readonly DetailIcon icon = new DetailIcon();

    internal DetailSection(string text, DetailIconKind kind) {
      BackColor = Color.FromArgb(248, 250, 252);
      BorderColor = Color.FromArgb(226, 232, 240);
      CornerRadius = 8;
      Font = new Font("Segoe UI", 9f);
      heading.Text = text;
      heading.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
      heading.ForeColor = Color.FromArgb(30, 41, 59);
      heading.UseMnemonic = false;
      value.Font = new Font("Segoe UI", 9.25f);
      value.ForeColor = Color.FromArgb(51, 65, 85);
      value.UseMnemonic = false;
      icon.Kind = kind;
      icon.ForeColor = Color.FromArgb(37, 99, 235);
      Controls.Add(icon);
      Controls.Add(heading);
      Controls.Add(value);
    }

    internal void SetText(string text, bool problem) {
      value.Text = string.IsNullOrWhiteSpace(text) ? "Sin información disponible." : text;
      BorderColor = problem ? Color.FromArgb(254, 202, 202) : Color.FromArgb(226, 232, 240);
      BackColor = problem ? Color.FromArgb(255, 251, 251) : Color.FromArgb(248, 250, 252);
      Invalidate();
    }
    int Px(int value) { return (int)Math.Round(value * Font.Size / 9f); }
    internal int MeasureHeight(int width) {
      int textWidth = Math.Max(20, width - Px(28));
      int headingHeight = Math.Max(Px(22), heading.GetPreferredSize(new Size(Math.Max(20, textWidth - Px(30)), 0)).Height);
      return Px(14) + headingHeight + Px(10) + value.GetPreferredSize(new Size(textWidth, 0)).Height + Px(16);
    }
    protected override void OnLayout(LayoutEventArgs e) {
      base.OnLayout(e);
      if (heading == null) return;
      int width = Math.Max(20, ClientSize.Width - Px(28));
      int height = Math.Max(Px(22), heading.GetPreferredSize(new Size(Math.Max(20, width - Px(30)), 0)).Height);
      icon.Bounds = new Rectangle(Px(14), Px(14), Px(20), Px(20));
      heading.Bounds = new Rectangle(Px(44), Px(14), Math.Max(20, width - Px(30)), height);
      value.Bounds = new Rectangle(Px(14), Px(14) + height + Px(10), width,
        value.GetPreferredSize(new Size(width, 0)).Height);
    }
  }

  internal enum DetailIconKind { Clipboard, Search, Alert, Arrow, Check, Cross, Clock }

  // Vector icons stay crisp and do not depend on emoji or icon fonts being installed.
  internal sealed class DetailIcon : Control {
    internal DetailIconKind Kind;
    internal DetailIcon() { SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
      ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Color.Transparent; TabStop = false; }
    protected override void OnPaint(PaintEventArgs e) {
      base.OnPaint(e);
      e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
      e.Graphics.ScaleTransform(Width / 24f, Height / 24f);
      using (var pen = new Pen(ForeColor, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
        switch (Kind) {
          case DetailIconKind.Clipboard:
            e.Graphics.DrawRectangle(pen, 5, 5, 14, 16); e.Graphics.DrawRectangle(pen, 9, 3, 6, 4);
            e.Graphics.DrawLine(pen, 9, 12, 15, 12); e.Graphics.DrawLine(pen, 9, 16, 15, 16); break;
          case DetailIconKind.Search:
            e.Graphics.DrawEllipse(pen, 3, 3, 13, 13); e.Graphics.DrawLine(pen, 15, 15, 21, 21); break;
          case DetailIconKind.Alert:
            e.Graphics.DrawPolygon(pen, new[] { new Point(12, 3), new Point(22, 21), new Point(2, 21) });
            e.Graphics.DrawLine(pen, 12, 9, 12, 14); e.Graphics.DrawLine(pen, 12, 17, 12, 17.3f); break;
          case DetailIconKind.Arrow:
            e.Graphics.DrawLine(pen, 4, 12, 20, 12); e.Graphics.DrawLine(pen, 14, 6, 20, 12); e.Graphics.DrawLine(pen, 14, 18, 20, 12); break;
          default:
            e.Graphics.DrawEllipse(pen, 2, 2, 20, 20);
            if (Kind == DetailIconKind.Check) e.Graphics.DrawLines(pen, new[] { new Point(7, 12), new Point(10, 15), new Point(17, 8) });
            else if (Kind == DetailIconKind.Cross) { e.Graphics.DrawLine(pen, 8, 8, 16, 16); e.Graphics.DrawLine(pen, 16, 8, 8, 16); }
            else { e.Graphics.DrawLine(pen, 12, 6, 12, 12); e.Graphics.DrawLine(pen, 12, 12, 16, 14); }
            break;
        }
      }
    }
  }
}
