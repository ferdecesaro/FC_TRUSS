using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
using Postgrest.Attributes;
using Postgrest.Models;
using Supabase;

namespace FC_Truss_Creator
{
    public class UpdateManager
    {
        // Acessa a versao do LicenseManager para comparacao
        public const string CURRENT_VERSION = "1.0.1";

        public static async Task CheckForUpdatesAsync(bool silent = true)
        {
            try
            {
                await LicenseManager.Initialize();
                var supabase = LicenseManager.GetClient();

                var response = await supabase.From<Release>()
                    .Order("created_at", Postgrest.Constants.Ordering.Descending)
                    .Limit(1)
                    .Get();

                var latestRelease = response.Models.FirstOrDefault();

                if (latestRelease != null && IsNewerVersion(latestRelease.VersionNumber, CURRENT_VERSION))
                {
                    string msg = $"Uma nova versão ({latestRelease.VersionNumber}) está disponível!\n\n" +
                                 $"Notas: {latestRelease.ReleaseNotes}\n\n" +
                                 "Deseja atualizar agora? (O aplicativo será fechado)";

                    var result = MessageBox.Show(msg, "Atualização Disponível", MessageBoxButtons.YesNo, MessageBoxIcon.Information);

                    if (result == DialogResult.Yes)
                    {
                        await DownloadAndInstallUpdate(latestRelease.DownloadUrl, latestRelease.VersionNumber);
                    }
                }
                else if (!silent)
                {
                    MessageBox.Show("Você já está usando a versão mais recente.", "Auto-Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                if (!silent)
                    MessageBox.Show("Erro ao verificar atualizações: " + ex.Message);
            }
        }

        private static bool IsNewerVersion(string newVersion, string currentVersion)
        {
            try
            {
                Version vNew = new Version(newVersion);
                Version vCurr = new Version(currentVersion);
                return vNew > vCurr;
            }
            catch { return false; }
        }

        private static async Task DownloadAndInstallUpdate(string url, string version)
        {
            string tempZip = Path.Combine(Path.GetTempPath(), $"FC_Truss_Update_{version}.zip");
            string updateTempFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "_update_temp");
            string extractPath = AppDomain.CurrentDomain.BaseDirectory;

            try
            {
                // Garante protocolos de seguranca modernos para o download
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

                using (WebClient wc = new WebClient())
                {
                    // Alguns servidores (como o do Supabase/Cloudflare) podem retornar 400/403 sem um User-Agent
                    wc.Headers.Add("user-agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/91.0.4472.124 Safari/537.36");
                    await wc.DownloadFileTaskAsync(url, tempZip);
                }

                // Limpa pasta temporaria de extracao se existir
                if (Directory.Exists(updateTempFolder)) Directory.Delete(updateTempFolder, true);
                Directory.CreateDirectory(updateTempFolder);

                // EXTRAÇÃO USANDO A BIBLIOTECA SYSTEM.IO.COMPRESSION
                ZipFile.ExtractToDirectory(tempZip, updateTempFolder);

                // Cria um script .bat para fazer a troca final dos arquivos apos o fechamento do app
                string batchScript = Path.Combine(Path.GetTempPath(), "fc_truss_updater.bat");

                string batContent = $@"
@echo off
echo Aguardando fechamento do FC_Truss_Creator para substituir arquivos...
timeout /t 2 /nobreak > nul
taskkill /F /IM FC_Truss_Creator.exe > nul 2>&1

echo Movendo novos arquivos para a pasta principal...
xcopy /E /Y /Q ""{updateTempFolder}\*"" ""{extractPath}""

echo Removendo arquivos temporarios...
rd /S /Q ""{updateTempFolder}""
del ""{tempZip}""

echo Atualizacao concluida! Reiniciando aplicativo...
start """" ""{Path.Combine(extractPath, "FC_Truss_Creator.exe")}""
del ""%~f0""
";

                File.WriteAllText(batchScript, batContent);

                // Inicia o script e fecha o app atual
                Process.Start(new ProcessStartInfo
                {
                    FileName = batchScript,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });

                Application.Exit();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao instalar atualização: " + ex.Message);
            }
        }

        [Table("releases")]
        public class Release : BaseModel
        {
            [Column("version_number")]
            public string VersionNumber { get; set; }

            [Column("download_url")]
            public string DownloadUrl { get; set; }

            [Column("is_mandatory")]
            public bool IsMandatory { get; set; }

            [Column("release_notes")]
            public string ReleaseNotes { get; set; }

            [Column("created_at")]
            public DateTime CreatedAt { get; set; }
        }
    }
}
