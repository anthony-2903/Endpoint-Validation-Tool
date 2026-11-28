using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EndpointReadinessScanner {

  // Vector icon stays sharp at different DPI and does not depend on emoji fonts.
  internal sealed class SoundToggleButton : RoundedButton {
    internal bool Muted { get; set; }
    internal SoundToggleButton() {
      DoubleBuffered = true;
      CornerRadius = 9;
      FlatAppearance.BorderSize = 0;
      Cursor = Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e) {
      base.OnPaint(e);
      var state = e.Graphics.Save();
      try {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = Math.Min(ClientSize.Width / 32f, ClientSize.Height / 28f);
        e.Graphics.TranslateTransform((ClientSize.Width - 24 * scale) / 2, (ClientSize.Height - 24 * scale) / 2);
        e.Graphics.ScaleTransform(scale, scale);
        using (var pen = new Pen(ForeColor, 1.8f)) {
          pen.LineJoin = LineJoin.Round;
          pen.StartCap = pen.EndCap = LineCap.Round;
          e.Graphics.DrawPolygon(pen, new[] { new PointF(3, 9), new PointF(7, 9), new PointF(12, 5),
            new PointF(12, 19), new PointF(7, 15), new PointF(3, 15) });
          if (Muted) {
            e.Graphics.DrawLine(pen, 16, 9, 22, 15);
            e.Graphics.DrawLine(pen, 16, 15, 22, 9);
          } else {
            e.Graphics.DrawArc(pen, 11, 7, 8, 10, -60, 120);
            e.Graphics.DrawArc(pen, 11, 3, 14, 18, -60, 120);
          }
        }
      } finally { e.Graphics.Restore(state); }
    }
  }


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


}
