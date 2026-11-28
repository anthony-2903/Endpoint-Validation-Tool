using System;
using System.Windows.Forms;

namespace EndpointReadinessScanner {
  static class Program {
    [STAThread]
    static void Main() {
      try {
        SupabaseAuthTransport.ConfigureTls();
        string accessDenied = StartupAccess.GetDenialReason();
        if (accessDenied != null) {
          MessageBox.Show(accessDenied, "Acceso denegado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
          return;
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var session = new OperatorSession(new SupabaseAuthTransport())) {
          using (var login = new OperatorLoginForm(session)) {
            if (login.ShowDialog() != DialogResult.OK) return;
          }
          Application.Run(new ScannerForm(session));
        }
      } catch (Exception ex) {
        DiagnosticLog.TryWrite(EvidenceStore.DefaultRoot(), "StartupErrors.log", "STARTUP ERROR: " + DiagnosticLog.Describe(ex));
        MessageBox.Show("No se pudo iniciar Appta Scanner. Revise Logs\\StartupErrors.log.\r\n\r\n" + ex.Message, "Error de inicio", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }
  }


}
