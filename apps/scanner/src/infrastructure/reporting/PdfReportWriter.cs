using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace EndpointReadinessScanner {
  // Portable, searchable PDF 1.4 using standard fonts. No printer, shell, or external runtime.
  internal sealed class PdfReportWriter : IDisposable {
    const float Width = 595.28f, Height = 841.89f, Margin = 42, Bottom = 781;
    static readonly Color Ink = Color.FromArgb(15, 23, 42), Muted = Color.FromArgb(100, 116, 139), Blue = Color.FromArgb(37, 99, 235);
    readonly List<StringBuilder> pages = new List<StringBuilder>();
    readonly Bitmap measurement = new Bitmap(1, 1);
    readonly Graphics graphics;
    readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
    readonly string hostname;
    StringBuilder page;
    float y;
    string currentControl;

    PdfReportWriter(string hostname) { this.hostname = Clean(hostname); graphics = Graphics.FromImage(measurement); }

    internal static void Save(string path, Device device, IList<ScanResult> results, string scannerVersion,
      string baselineVersion, DateTime started, DateTime completed, int revalidations, OperatorIdentity operatorIdentity, string scanId) {
      if (device == null || !ScanWorkflow.IsComplete(results)) throw new ArgumentException("El PDF requiere un equipo y los siete controles evaluados.");
      Guid id;
      if (operatorIdentity == null || !Guid.TryParse(scanId, out id)) throw new ArgumentException("El PDF requiere un operador identificado y un ID de revisión.");
      using (var report = new PdfReportWriter(device.Hostname)) {
        report.Build(device, results, scannerVersion, baselineVersion, started, completed, revalidations, operatorIdentity, scanId);
        File.WriteAllBytes(path, report.Serialize());
      }
    }

    void Build(Device d, IList<ScanResult> results, string version, string baseline, DateTime started, DateTime completed, int revalidations, OperatorIdentity operatorIdentity, string scanId) {
      NewPage(true);
      Text(Margin, 30, "Validación de entrega", 21, true, Color.White);
      Text(Margin, 62, "Appta Scanner · v" + version, 10, false, Color.FromArgb(203, 213, 225));
      y = 116;
      Text(Margin, y, "RESULTADO DE LA VALIDACIÓN", 8, true, Muted); y += 18;
      bool ready = ScanWorkflow.IsReady(results);
      Text(Margin, y, ready ? "APTO PARA ENTREGA" : "NO APTO PARA ENTREGA", 18, true, StatusColor(ready ? "OK" : "FALLA")); y += 30;
      Text(Margin, y, results.Count(r => r.Status == "OK") + " de " + results.Count + " controles completos · Baseline " + Clean(baseline), 10, false, Muted); y += 32;
      InfoPair("EQUIPO", d.Hostname, "NÚMERO DE SERIE", d.Serial);
      InfoPair("FABRICANTE / MODELO", Join(d.Manufacturer, d.Model), "TIPO DE EQUIPO", d.SystemType);
      InfoPair("CUENTA DE WINDOWS", d.User, "DOMINIO", d.Domain);
      InfoPair("SISTEMA OPERATIVO", Join(d.Windows, d.Version), "BUILD / UBR", (d.Build ?? "") + "." + d.UBR);
      InfoPair("ESCANEO INICIAL", started.ToString("dd/MM/yyyy HH:mm:ss"), "ÚLTIMA VALIDACIÓN", completed.ToString("dd/MM/yyyy HH:mm:ss"));
      InfoPair("OPERADOR APPTA SCANNER (PERFIL)", operatorIdentity.Name, "CORREO DE LA CUENTA", operatorIdentity.Email);
      InfoPair("ID DEL OPERADOR / ROL", operatorIdentity.UserId + " / " + operatorIdentity.Role, "ID DE LA REVISIÓN", scanId);
      InfoPair("ACCESO VERIFICADO (UTC)", operatorIdentity.VerifiedAtUtc, "ZONA HORARIA DEL EQUIPO", TimeZoneInfo.Local.Id);
      Text(Margin, y + 3, "Revalidaciones realizadas: " + revalidations + ". Se repiten todos los controles antes del APTO final.", 8, false, Muted); y += 29;
      Ensure(60 + results.Sum(r => Math.Max(31, Wrap(r.Name, 9, false, 247).Count * 12 + 14)));
      SummaryHeader(false);
      foreach (var r in results) {
        var name = Wrap(r.Name, 9, false, 247);
        float height = Math.Max(31, name.Count * 12 + 14);
        if (y + height > Bottom) { NewPage(false); SummaryHeader(true); }
        Line(Margin, y + height, Width - Margin, Color.FromArgb(226, 232, 240));
        for (int i = 0; i < name.Count; i++) Text(Margin + 10, y + 9 + i * 12, name[i], 9, false, Ink);
        Text(307, y + 10, r.Status, 8, true, StatusColor(r.Status));
        Text(407, y + 10, string.IsNullOrWhiteSpace(r.EvaluatedAt) ? "No disponible" : r.EvaluatedAt, 7.5f, false, Muted);
        y += height;
      }
      y += 18;
      Block("Alcance", "El reporte refleja los estados consultados al momento indicado. La revalidación empieza por los controles pendientes y repite los siete controles antes de emitir APTO. Los resultados pueden cambiar después de la revisión.");
      NewPage(false);
      foreach (var r in results) {
        currentControl = r.Name;
        float controlHeight = 72;
        foreach (string value in new[] { r.Expected, r.Detected, string.IsNullOrWhiteSpace(r.Problem) ? "Sin desviaciones registradas." : r.Problem,
          string.IsNullOrWhiteSpace(r.Action) ? "Ninguna acción requerida." : r.Action })
          controlHeight += 29 + Wrap(value, 9, false, Width - Margin * 2 - 12).Count * 13;
        if (controlHeight <= Bottom - 84) Ensure(controlHeight);
        var heading = Wrap(r.Name, 13, true, 350);
        Ensure(heading.Count * 18 + 70);
        for (int i = 0; i < heading.Count; i++) Text(Margin, y + i * 18, heading[i], 13, true, Ink);
        Text(438, y + 3, r.Status, 9, true, StatusColor(r.Status));
        y += heading.Count * 18 + 8;
        Text(Margin, y, "Última revisión: " + Clean(r.EvaluatedAt) + " · " + (r.Critical ? "Control crítico" : "Control opcional"), 8, false, Muted); y += 22;
        Block("Requisito esperado", r.Expected);
        Block("Valores detectados", r.Detected);
        Block("Problemas o desviaciones", string.IsNullOrWhiteSpace(r.Problem) ? "Sin desviaciones registradas." : r.Problem);
        Block("Acción recomendada", string.IsNullOrWhiteSpace(r.Action) ? "Ninguna acción requerida." : r.Action);
        if (y + 18 <= Bottom) Line(Margin, y, Width - Margin, Color.FromArgb(226, 232, 240)); y += 24;
      }
      for (int i = 0; i < pages.Count; i++) {
        page = pages[i];
        Line(Margin, 798, Width - Margin, Color.FromArgb(226, 232, 240));
        Text(Margin, 810, Fit("Appta Scanner | ID " + scanId + " | " + hostname, 7.5f, 410), 7.5f, false, Muted);
        Text(477, 810, "Página " + (i + 1) + " de " + pages.Count, 7.5f, false, Muted);
      }
    }

    void NewPage(bool first) {
      page = new StringBuilder(); pages.Add(page);
      Rect(0, 0, Width, first ? 90 : 64, Color.FromArgb(15, 23, 42));
      if (!first) {
        Text(Margin, 19, "REPORTE DE VALIDACIÓN", 11, true, Color.White);
        Text(Margin, 39, Fit(hostname, 8, Width - Margin * 2), 8, false, Color.FromArgb(203, 213, 225));
      }
      y = first ? 110 : 84;
    }

    void Ensure(float height) { if (y + height > Bottom) NewPage(false); }

    void InfoPair(string leftTitle, string leftValue, string rightTitle, string rightValue) {
      var left = Wrap(leftValue, 9, false, 236); var right = Wrap(rightValue, 9, false, 236);
      int count = Math.Max(left.Count, right.Count), offset = 0;
      while (offset < count) {
        Ensure(48);
        int lines = Math.Min(count - offset, Math.Max(1, (int)((Bottom - y - 27) / 12)));
        float height = 27 + lines * 12;
        Rect(Margin, y, Width - Margin * 2, height, Color.FromArgb(248, 250, 252));
        Text(Margin + 10, y + 7, leftTitle + (offset > 0 ? " (CONT.)" : ""), 7.5f, true, Muted);
        Text(308, y + 7, rightTitle + (offset > 0 ? " (CONT.)" : ""), 7.5f, true, Muted);
        for (int i = 0; i < lines; i++) {
          if (offset + i < left.Count) Text(Margin + 10, y + 21 + i * 12, left[offset + i], 9, false, Ink);
          if (offset + i < right.Count) Text(308, y + 21 + i * 12, right[offset + i], 9, false, Ink);
        }
        offset += lines; y += height + 5;
      }
    }

    void SummaryHeader(bool continuation) {
      Ensure(65); Text(Margin, y, "RESUMEN DE CONTROLES" + (continuation ? " (CONTINUACIÓN)" : ""), 11, true, Ink); y += 24;
      Rect(Margin, y, Width - Margin * 2, 25, Color.FromArgb(241, 245, 249));
      Text(Margin + 10, y + 8, "CONTROL", 8, true, Muted);
      Text(307, y + 8, "ESTADO", 8, true, Muted);
      Text(407, y + 8, "ÚLTIMA REVISIÓN", 8, true, Muted); y += 25;
    }

    void Block(string title, string text) {
      var lines = Wrap(text, 9, false, Width - Margin * 2 - 12);
      if (y + 37 > Bottom) {
        NewPage(false);
        if (currentControl != null) { Text(Margin, y, currentControl + " (continuación)", 10, true, Ink); y += 22; }
      }
      Text(Margin, y, title, 9, true, Blue); y += 17;
      foreach (string line in lines) {
        if (y + 13 > Bottom) {
          NewPage(false);
          foreach (string heading in Wrap((currentControl == null ? "" : currentControl + " · ") + title + " (continuación)", 10, true, Width - Margin * 2)) {
            Text(Margin, y, heading, 10, true, Blue); y += 15;
          }
          y += 4;
        }
        Text(Margin + 6, y, line, 9, false, Ink); y += 13;
      }
      y += 12;
    }

    List<string> Wrap(string value, float size, bool bold, float width) {
      var lines = new List<string>();
      foreach (string raw in Clean(value).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')) {
        string remaining = raw.Trim();
        if (remaining.Length == 0) { lines.Add(""); continue; }
        while (remaining.Length > 0) {
          int end = remaining.Length;
          if (Measure(remaining, size, bold) > width) {
            int low = 1, high = remaining.Length;
            while (low < high) { int mid = (low + high + 1) / 2; if (Measure(remaining.Substring(0, mid), size, bold) <= width) low = mid; else high = mid - 1; }
            end = low;
            int space = remaining.LastIndexOf(' ', end - 1, end);
            if (space > 0) end = space;
          }
          lines.Add(remaining.Substring(0, end).TrimEnd());
          remaining = remaining.Substring(end).TrimStart();
        }
      }
      return lines;
    }

    float Measure(string value, float size, bool bold) {
      string key = size.ToString(CultureInfo.InvariantCulture) + bold;
      Font font;
      if (!fonts.TryGetValue(key, out font)) { font = new Font("Arial", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point); fonts.Add(key, font); }
      return graphics.MeasureString(value, font, int.MaxValue, StringFormat.GenericTypographic).Width * 72 / graphics.DpiX;
    }

    string Fit(string value, float size, float width) {
      if (Measure(value, size, false) <= width) return value;
      return Wrap(value, size, false, width - 10)[0] + "...";
    }

    static string Join(string first, string second) { return string.Join(" / ", new[] { first, second }.Where(s => !string.IsNullOrWhiteSpace(s))); }
    static string Clean(string text) {
      if (string.IsNullOrWhiteSpace(text)) return "No disponible";
      return new string(text.Replace('\t', ' ').Where(c => c >= ' ' || c == '\n' || c == '\r').ToArray());
    }
    static Color StatusColor(string status) { return status == "OK" ? Color.FromArgb(22, 101, 52) : status == "FALLA" ? Color.FromArgb(153, 27, 27) : status == "ADVERTENCIA" ? Color.FromArgb(146, 64, 14) : Muted; }
    static string N(float value) { return value.ToString("0.###", CultureInfo.InvariantCulture); }
    static string Rgb(Color color) { return N(color.R / 255f) + " " + N(color.G / 255f) + " " + N(color.B / 255f); }
    static string Escape(string text) {
      var result = new StringBuilder();
      foreach (byte value in Encoding.GetEncoding(1252).GetBytes(Clean(text))) {
        if (value == '(' || value == ')' || value == '\\') result.Append('\\').Append((char)value);
        else if (value < 32 || value > 126) result.Append('\\').Append(Convert.ToString(value, 8).PadLeft(3, '0'));
        else result.Append((char)value);
      }
      return result.ToString();
    }
    void Text(float x, float top, string text, float size, bool bold, Color color) {
      if (string.IsNullOrEmpty(text)) return;
      page.Append("BT /").Append(bold ? "F2" : "F1").Append(' ').Append(N(size)).Append(" Tf ").Append(Rgb(color)).Append(" rg 1 0 0 1 ")
        .Append(N(x)).Append(' ').Append(N(Height - top - size)).Append(" Tm (").Append(Escape(text)).Append(") Tj ET\n");
    }
    void Rect(float x, float top, float width, float height, Color color) {
      page.Append(Rgb(color)).Append(" rg ").Append(N(x)).Append(' ').Append(N(Height - top - height)).Append(' ').Append(N(width)).Append(' ').Append(N(height)).Append(" re f\n");
    }
    void Line(float left, float top, float right, Color color) {
      page.Append(Rgb(color)).Append(" RG 0.5 w ").Append(N(left)).Append(' ').Append(N(Height - top)).Append(" m ")
        .Append(N(right)).Append(' ').Append(N(Height - top)).Append(" l S\n");
    }

    byte[] Serialize() {
      var objects = new List<string> { "", "", "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>" };
      var kids = new List<string>();
      foreach (var content in pages) {
        int pageNumber = objects.Count + 1, streamNumber = pageNumber + 1;
        kids.Add(pageNumber + " 0 R");
        objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + N(Width) + " " + N(Height) + "] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents " + streamNumber + " 0 R >>");
        string commands = content.ToString();
        objects.Add("<< /Length " + Encoding.ASCII.GetByteCount(commands) + " >>\nstream\n" + commands + "endstream");
      }
      objects[0] = "<< /Type /Catalog /Pages 2 0 R >>";
      objects[1] = "<< /Type /Pages /Kids [" + string.Join(" ", kids) + "] /Count " + pages.Count + " >>";
      using (var output = new MemoryStream()) {
        var offsets = new List<long>();
        Action<string> write = text => { byte[] bytes = Encoding.ASCII.GetBytes(text); output.Write(bytes, 0, bytes.Length); };
        write("%PDF-1.4\n");
        for (int i = 0; i < objects.Count; i++) { offsets.Add(output.Position); write((i + 1) + " 0 obj\n" + objects[i] + "\nendobj\n"); }
        long xref = output.Position;
        write("xref\n0 " + (objects.Count + 1) + "\n0000000000 65535 f \n");
        foreach (long offset in offsets) write(offset.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
        write("trailer\n<< /Size " + (objects.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + xref.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
        return output.ToArray();
      }
    }

    public void Dispose() { foreach (var font in fonts.Values) font.Dispose(); graphics.Dispose(); measurement.Dispose(); }
  }
}
