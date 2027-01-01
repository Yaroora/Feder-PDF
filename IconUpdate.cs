using System;
using System.Windows.Forms;

internal static class FederIconUpdate {
    [STAThread]
    static void Main() {
        try {
            PdfDocumentIcon.Apply(PdfDocumentIcon.InstalledApp);
            FederPrompt.Show("Das PDF-Symbol wurde aktualisiert. Die Standard-App und deine PDFs wurden nicht verändert.","Feder PDF",MessageBoxButtons.OK,MessageBoxIcon.Information);
        } catch(Exception e) {
            FederPrompt.Show(e.Message,"Symbol konnte nicht aktualisiert werden",MessageBoxButtons.OK,MessageBoxIcon.Error);
            Environment.ExitCode=1;
        }
    }
}
