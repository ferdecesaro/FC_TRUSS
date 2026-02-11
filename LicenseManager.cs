using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Net;
using System.Threading.Tasks;
using Supabase;
using Postgrest.Attributes;
using Postgrest.Models;
using Newtonsoft.Json;

namespace FC_Truss_Creator
{
    public class LicenseManager
    {
        // Identificador unico deste aplicativo para licenciamento independente
        private const string PLUGIN_NAME = "FC_Truss_Creator";
        private const string CURRENT_VERSION = "1.0.1";

        public static string _supabaseUrl = "https://kmjgznjanzmwmylusrso.supabase.co";
        public static string _supabaseKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6Imttamd6bmphbnptd215bHVzcnNvIiwicm9sZSI6ImFub24iLCJpYXQiOjE3NzA0NDkzMTIsImV4cCI6MjA4NjAyNTMxMn0.stgyTjyd3TxYcRBF60XxOUNLAwX1hl22F3Zp3XKpFYI";

        private static Client _supabase;

        public static Client GetClient() => _supabase;

        public static async Task Initialize()
        {
            if (_supabase == null)
            {
                // Ensure TLS 1.2 for modern API connections in .NET 4.8
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

                var options = new SupabaseOptions
                {
                    AutoConnectRealtime = false
                };
                _supabase = new Client(_supabaseUrl, _supabaseKey, options);
                await _supabase.InitializeAsync();
            }
        }

        public static string GetHWID()
        {
            string hwid = "";
            try
            {
                // 1. Processor ID
                using (ManagementObjectSearcher mbs = new ManagementObjectSearcher("Select ProcessorId From Win32_Processor"))
                {
                    foreach (ManagementObject mo in mbs.Get())
                    {
                        hwid += mo["ProcessorId"]?.ToString();
                        break;
                    }
                }

                // 2. Motherboard Serial
                using (ManagementObjectSearcher mbs = new ManagementObjectSearcher("Select SerialNumber From Win32_BaseBoard"))
                {
                    foreach (ManagementObject mo in mbs.Get())
                    {
                        string sn = mo["SerialNumber"]?.ToString();
                        if (!string.IsNullOrEmpty(sn) && sn != "Default string")
                            hwid += sn;
                        break;
                    }
                }
            }
            catch { }

            if (string.IsNullOrWhiteSpace(hwid))
            {
                try
                {
                    // Fallback: UUID
                    using (ManagementObjectSearcher mbs = new ManagementObjectSearcher("Select UUID From Win32_ComputerSystemProduct"))
                    {
                        foreach (ManagementObject mo in mbs.Get())
                        {
                            hwid = mo["UUID"]?.ToString();
                            break;
                        }
                    }
                }
                catch { }
            }

            return string.IsNullOrWhiteSpace(hwid) ? "UNKNOWN-" + Environment.MachineName : hwid.Trim();
        }

        public static async Task<bool> CheckIfUserExists(string hwid)
        {
            try
            {
                // Filtra apenas por HWID + PLUGIN_NAME (independente de versão)
                var response = await _supabase.From<UsuarioTekla>()
                    .Where(x => x.HWID == hwid && x.PluginName == PLUGIN_NAME)
                    .Get();

                return response.Models.Any();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("CheckIfUserExists Error: " + ex.Message);
                return false;
            }
        }

        public static async Task<UsuarioTekla> GetUserAsync(string hwid)
        {
            try
            {
                // Filtra apenas por HWID + PLUGIN_NAME
                var response = await _supabase.From<UsuarioTekla>()
                    .Where(x => x.HWID == hwid && x.PluginName == PLUGIN_NAME)
                    .Get();

                return response.Models.FirstOrDefault();
            }
            catch (Exception ex)
            {
                throw new Exception("Falha ao comunicar com o servidor de licenca: " + ex.Message, ex);
            }
        }

        public static async Task<bool> RegisterUserAsync(string nome, string email, string telefone)
        {
            try
            {
                var hwid = GetHWID();
                var now = DateTime.UtcNow;
                var newUser = new UsuarioTekla
                {
                    Id = Guid.NewGuid(), // Manually generate ID since DB doesn't have a default
                    HWID = hwid,
                    Nome = nome,
                    Email = email,
                    Telefone = telefone,
                    CriadoEm = now,
                    TrialStartedAt = now,
                    ExpiraEm = now.Date.AddDays(7).Add(new TimeSpan(23, 59, 59)),
                    Status = "active",
                    PluginName = PLUGIN_NAME,
                    CurrentVersion = CURRENT_VERSION,
                    TipoLicenca = "trial"
                };

                await _supabase.From<UsuarioTekla>().Insert(newUser);
                return true;
            }
            catch (Exception ex)
            {
                // Re-throw to allow RegistrationForm to capture and display the error
                throw new Exception("Falha no Insert: " + ex.Message, ex);
            }
        }

        [Table("usuarios_tekla")]
        public class UsuarioTekla : BaseModel
        {
            [PrimaryKey("id", false)] // Setting to false so client-side Guid is sent
            public Guid? Id { get; set; }

            [Column("hwid")]
            public string HWID { get; set; }

            [Column("nome")]
            public string Nome { get; set; }

            [Column("email")]
            public string Email { get; set; }

            [Column("telefone")]
            public string Telefone { get; set; }

            [Column("criado_em")]
            public DateTime CriadoEm { get; set; }

            [Column("expira_em")]
            public DateTime ExpiraEm { get; set; }

            [Column("status")]
            public string Status { get; set; }

            [Column("plugin_name")]
            public string PluginName { get; set; }

            [Column("current_version")]
            public string CurrentVersion { get; set; }

            [Column("trial_started_at")]
            public DateTime? TrialStartedAt { get; set; }

            [Column("tipo_licenca")]
            public string TipoLicenca { get; set; }
        }
    }
}
