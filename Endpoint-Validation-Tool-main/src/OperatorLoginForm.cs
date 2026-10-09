using System;
using System.Drawing;
using System.Windows.Forms;

namespace EndpointReadinessScanner {
  internal sealed class OperatorLoginForm : Form {
    readonly OperatorSession session;
    readonly TextBox email = new TextBox(), password = new TextBox();
    readonly Button login = new Button(), cancel = new Button();
    readonly Label status = new Label();
    bool busy;
    internal OperatorLoginForm(OperatorSession session) {
      this.session = session;
      Text = "Appta Scanner | Identificación del operador";
      ClientSize = new Size(480, 430); FormBorderStyle = FormBorderStyle.FixedDialog;
      MaximizeBox = false; MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen;
      Font = new Font("Segoe UI", 10); BackColor = Color.FromArgb(15, 23, 42);
      using (var stream = typeof(ScannerForm).Assembly.GetManifestResourceStream("EndpointReadinessScanner.AppIcon.ico")) {
        using (var icon = new Icon(stream)) Icon = (Icon)icon.Clone();
      }
      Controls.Add(new Label { Text = "Appta Scanner · Acceso al escáner", ForeColor = Color.White, Font = new Font("Segoe UI", 19, FontStyle.Bold), Bounds = new Rectangle(28, 24, 430, 40) });
      Controls.Add(new Label { Text = "Su cuenta identifica al responsable de la revisión.\nUtilice las mismas credenciales de la web.", ForeColor = Color.LightSteelBlue, Bounds = new Rectangle(30, 72, 415, 48) });
      Controls.Add(new Label { Text = "Correo electrónico", ForeColor = Color.White, Bounds = new Rectangle(30, 133, 410, 25) });
      email.Bounds = new Rectangle(30, 161, 420, 28); email.MaxLength = 254;
      Controls.Add(email);
      Controls.Add(new Label { Text = "Contraseña", ForeColor = Color.White, Bounds = new Rectangle(30, 205, 410, 25) });
      password.Bounds = new Rectangle(30, 233, 420, 28); password.UseSystemPasswordChar = true; password.MaxLength = 256;
      Controls.Add(password);
      status.ForeColor = Color.LightSteelBlue; status.Bounds = new Rectangle(30, 276, 420, 65); Controls.Add(status);
      login.Text = "Iniciar sesión"; login.Bounds = new Rectangle(30, 354, 268, 40);
      login.BackColor = Color.FromArgb(37, 99, 235); login.ForeColor = Color.White; login.FlatStyle = FlatStyle.Flat;
      login.Click += async (s, e) => {
        if (busy) return;
        if (string.IsNullOrWhiteSpace(email.Text) || password.Text.Length == 0) { status.Text = "Ingrese correo y contraseña."; return; }
        busy = true; login.Enabled = cancel.Enabled = email.Enabled = password.Enabled = false;
        status.Text = "Verificando identidad y acceso…";
        try {
          await session.SignIn(email.Text, password.Text);
          DialogResult = DialogResult.OK;
          Close();
        } catch (Exception error) { status.Text = error.Message; }
        finally { password.Clear(); busy = false; login.Enabled = cancel.Enabled = email.Enabled = password.Enabled = true; }
      };
      cancel.Text = "Salir"; cancel.Bounds = new Rectangle(310, 354, 140, 40); cancel.DialogResult = DialogResult.Cancel;
      Controls.Add(login); Controls.Add(cancel); AcceptButton = login; CancelButton = cancel;
      FormClosing += (s, e) => { if (busy && DialogResult != DialogResult.OK) e.Cancel = true; else password.Clear(); };
    }
    protected override void Dispose(bool disposing) { if (disposing && Icon != null) Icon.Dispose(); base.Dispose(disposing); }
  }
}
