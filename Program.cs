using System;
using System.Windows.Forms;
using System.Reflection;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace FC_Truss_Creator
{
    static class Program
    {
        /// <summary>
        /// Ponto de entrada principal para o aplicativo.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // IMPORTANTE: Setup assembly resolver para carregar DLLs do Tekla dinamicamente
            // Isso permite que o aplicativo funcione como STANDALONE EXTERNO
            AppDomain.CurrentDomain.AssemblyResolve += CurrentDomain_AssemblyResolve;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Verificação de licença antes de mostrar MainForm
            LicenseManager.UsuarioTekla validatedUser = null;
            bool fromRegistration = false;

            try
            {
                validatedUser = Task.Run(async () =>
                {
                    await LicenseManager.Initialize();
                    var hwid = LicenseManager.GetHWID();
                    return await LicenseManager.GetUserAsync(hwid);
                }).GetAwaiter().GetResult();

                if (validatedUser == null)
                {
                    using (var regForm = new RegistrationForm())
                    {
                        if (regForm.ShowDialog() == DialogResult.OK)
                        {
                            validatedUser = Task.Run(async () =>
                            {
                                return await LicenseManager.GetUserAsync(LicenseManager.GetHWID());
                            }).GetAwaiter().GetResult();
                            fromRegistration = true;
                        }
                        else
                        {
                            return; // User cancelled
                        }
                    }
                }

                if (validatedUser != null)
                {
                    var remaining = validatedUser.ExpiraEm - DateTime.UtcNow;
                    string type = validatedUser.TipoLicenca?.ToLower() ?? "trial";

                    if (remaining.TotalSeconds <= 0)
                    {
                        using (var trialForm = new TrialNotificationForm(0, true, type))
                        {
                            trialForm.ShowDialog();
                        }
                        return; // Exit if expired
                    }
                    else if (!fromRegistration)
                    {
                        int days = (validatedUser.ExpiraEm.Date - DateTime.UtcNow.Date).Days;
                        bool showPopup = (type == "trial") || (days <= 7);

                        if (showPopup && ShouldShowPopupToday())
                        {
                            using (var trialForm = new TrialNotificationForm(days, false, type))
                            {
                                trialForm.ShowDialog();
                                UpdateLastPopupDate();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível validar a licença: " + ex.Message, "Erro de Conexão", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                // Isolate MainForm instantiation to prevent premature JIT compilation
                // trying to load Tekla DLLs before the resolver is hooked
                RunApp(validatedUser);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro fatal na aplicacao:\n\n" + ex.ToString(), "Erro Critico", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Separate method to defer JIT compilation of methods using Tekla types
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void RunApp(LicenseManager.UsuarioTekla user)
        {
            Application.Run(new MainForm(user));
        }

        private static bool ShouldShowPopupToday()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\FC_Truss_Creator_2025"))
                {
                    if (key != null)
                    {
                        object lastDate = key.GetValue("LastPopupDate");
                        if (lastDate != null && lastDate.ToString() == DateTime.UtcNow.ToString("yyyy-MM-dd"))
                        {
                            return false;
                        }
                    }
                }
            }
            catch { }
            return true;
        }

        private static void UpdateLastPopupDate()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\FC_Truss_Creator_2025"))
                {
                    key.SetValue("LastPopupDate", DateTime.UtcNow.ToString("yyyy-MM-dd"));
                }
            }
            catch { }
        }

        /// <summary>
        /// Handler para resolver assemblies do Tekla dinamicamente
        /// Tenta encontrar a versão correta baseada no processo ativo do Tekla ou varredura do registro
        /// </summary>
        private static Assembly CurrentDomain_AssemblyResolve(object sender, ResolveEventArgs args)
        {
            if (string.IsNullOrEmpty(args.Name)) return null;

            string assemblyName = new AssemblyName(args.Name).Name + ".dll";

            // 1. Tenta identificar o diretório bin do Tekla Structures rodando atualmente
            try
            {
                var teklaProcess = System.Diagnostics.Process.GetProcessesByName("TeklaStructures");
                if (teklaProcess.Length > 0 && teklaProcess[0].MainModule != null)
                {
                    string driverPath = teklaProcess[0].MainModule.FileName;
                    // Ex: C:\TeklaStructures\2017\nt\bin\TeklaStructures.exe
                    // Precisamos chegar em ...\nt\bin\ ou ...\bin\
                    string binPath = Path.GetDirectoryName(driverPath);

                    // Em versões antigas pode estar em 'nt\bin', nas novas apenas 'bin'
                    // Vamos verificar se a DLL existe lá
                    string targetFile = Path.Combine(binPath, assemblyName);
                    if (File.Exists(targetFile)) return Assembly.LoadFrom(targetFile);

                    // Se não estiver direto no bin, pode estar em 'applications' ou 'plugins' (improvável para TSM, mas possível)
                }
            }
            catch { /* Ignora erros de permissão ou acesso ao processo */ }

            // 2. Se não achou pelo processo, tenta varrer versões conhecidas (Registro e Pastas)
            // Ordem: Do mais recente para o mais antigo, ou o inverso?
            // Geralmente queremos a versão instalada. Vamos varrer de 2025 até 2016.
            // Incluindo versoes sem ".0" para compatibilidade com 2017-2019
            string[] years = new string[] {
                "2025.0", "2024.0", "2023.0", "2022.0", "2021.0", "2020.0",
                "2019.1", "2019.0", "2019",
                "2018i", "2018.0", "2018",
                "2017i", "2017.0", "2017",
                "2016i", "2016.0", "2016"
            };

            foreach (var year in years)
            {
                // A. Verificar Registro
                string[] registryKeys = new string[]
                {
                    $@"SOFTWARE\Tekla\Structures\{year}\Setup",
                    $@"SOFTWARE\Trimble\Tekla Structures\{year}\Setup",
                    $@"SOFTWARE\Tekla\Structures\{year}\Settings"
                };

                foreach (var regKey in registryKeys)
                {
                    try
                    {
                        using (var key = Registry.LocalMachine.OpenSubKey(regKey))
                        {
                            if (key != null)
                            {
                                string installDir = (key.GetValue("InstallPath") as string) ?? (key.GetValue("INSTALLDIR") as string);
                                if (!string.IsNullOrEmpty(installDir))
                                {
                                    string fullPath = Path.Combine(installDir, "bin", assemblyName);

                                    // Hack para versões antigas que usam pasta 'nt/bin'
                                    if (!File.Exists(fullPath))
                                        fullPath = Path.Combine(installDir, "nt", "bin", assemblyName);

                                    if (File.Exists(fullPath)) return Assembly.LoadFrom(fullPath);
                                }
                            }
                        }
                    }
                    catch { }
                }

                // B. Verificar Pastas Comuns (Hardcoded)
                string[] commonRoots = new string[]
                {
                   @"C:\TeklaStructures\",
                   @"C:\Program Files\Tekla Structures\",
                   @"C:\Program Files (x86)\Tekla Structures\",
                   @"D:\TeklaStructures\"
                };

                foreach (string root in commonRoots)
                {
                    string searchPath = Path.Combine(root, year, "bin");
                    string fullPath = Path.Combine(searchPath, assemblyName);
                    if (File.Exists(fullPath)) return Assembly.LoadFrom(fullPath);

                    // Check nt/bin for older versions
                    string searchPathNt = Path.Combine(root, year, "nt", "bin");
                    string fullPathNt = Path.Combine(searchPathNt, assemblyName);
                    if (File.Exists(fullPathNt)) return Assembly.LoadFrom(fullPathNt);
                }
            }

            return null;
        }
    }
}
