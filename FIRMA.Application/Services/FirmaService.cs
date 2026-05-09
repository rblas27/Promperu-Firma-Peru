using FIRMA.Domain.Interfaces;
using FIRMA.Domain.Models;
using Microsoft.Extensions.Configuration;
using System.Text;
using System.Text.Json;

namespace FIRMA.Application.Services
{
    public class FirmaService : IFirmaService
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;

        public FirmaService(IConfiguration configuration, IHttpClientFactory httpClientFactory)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<string> GetFirmaPeruTokenAsync()
        {
            try
            {
                var client = _httpClientFactory.CreateClient();
                var clientId = _configuration["ApiSettings:client_id"] ?? throw new Exception("Falta client_id en ApiSettings");
                var clientSecret = _configuration["ApiSettings:client_secret"] ?? throw new Exception("Falta client_secret en ApiSettings");
                var tokenUrl = _configuration["ApiSettings:FirmaPeruApiTokenUrl"] ?? throw new Exception("Falta FirmaPeruApiTokenUrl en ApiSettings");

                var dict = new Dictionary<string, string>
                {
                    { "client_id", clientId },
                    { "client_secret", clientSecret }
                };
                
                var request = new HttpRequestMessage(HttpMethod.Post, tokenUrl)
                {
                    Content = new FormUrlEncodedContent(dict)
                };

                // User-Agent para evitar bloqueos
                request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

                var response = await client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    var token = await response.Content.ReadAsStringAsync();
                    return token.Trim();
                }
                
                throw new Exception($"Error al obtener token de RENIEC: {response.StatusCode}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"FALLO CRITICO TOKEN: {ex.Message}");
                return "";
            }
        }

        public SignatureParameters GetParameters(string name, string token, string? projectId = null)
        {
            // Obligamos a que la URL base venga del appsettings
            var host = _configuration["Host:Url"] ?? throw new Exception("Configuración 'Host:Url' faltante en appsettings.json");
            var section = _configuration.GetSection("FirmaPeruSettings");
            
            // Codificamos el nombre del archivo para máxima compatibilidad
            string encodedName = Uri.EscapeDataString(name);

            // Construimos la URL del documento base y la de respuesta incluyendo el projectId si existe
            var querySuffix = string.IsNullOrEmpty(projectId) ? "" : $"?projectId={projectId}";
            
            return new SignatureParameters
            {
                signatureFormat = section["SignatureFormat"],
                signatureLevel = section["SignatureLevel"],
                signaturePackaging = section["SignaturePackaging"],
                documentToSign = $"{host}/files/doc/{encodedName}{querySuffix}",
                certificateFilter = section["CertificateFilter"],
                webTsa = section["WebTsa"],
                userTsa = section["UserTsa"],
                passwordTsa = section["PasswordTsa"],
                theme = section["Theme"],
                visiblePosition = bool.Parse(section["VisiblePosition"] ?? "false"),
                contactInfo = section["ContactInfo"],
                signatureReason = section["SignatureReason"],
                bachtOperation = bool.Parse(section["BachtOperation"] ?? "false"),
                oneByOne = bool.Parse(section["OneByOne"] ?? "false"),
                signatureStyle = int.Parse(section["SignatureStyle"] ?? "0"),
                imageToStamp = $"{host}/files/imagenes/stamp.png",
                stampTextSize = int.Parse(section["StampTextSize"] ?? "0"),
                stampWordWrap = int.Parse(section["StampWordWrap"] ?? "0"),
                role = section["Role"],
                stampPage = int.Parse(section["StampPage"] ?? "0"),
                positionx = int.Parse(section["PositionX"] ?? "0"),
                positiony = int.Parse(section["PositionY"] ?? "0"),
                uploadDocumentSigned = $"{host}/api/firma/upload_firma/{encodedName}{querySuffix}",
                certificationSignature = bool.Parse(section["CertificationSignature"] ?? "false"),
                token = token
            };
        }

        public async Task<bool> SaveSignedDocumentAsync(string id, Stream fileStream, string? projectId = null)
        {
            try
            {
                var rutaBase = _configuration["files:ruta_final"] ?? throw new Exception("Falta ruta_final en files");
                var rutaDestino = string.IsNullOrEmpty(projectId) ? rutaBase : Path.Combine(rutaBase, projectId);
                
                // Aseguramos que el archivo firmado tenga el sufijo [R]
                var fileNameWithR = id;
                if (id.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    fileNameWithR = id.Insert(id.Length - 4, "[R]");
                }
                else
                {
                    fileNameWithR = id + "[R]";
                }

                var filePath = Path.Combine(rutaDestino, fileNameWithR);
                using (var file = new FileStream(filePath, FileMode.Create))
                {
                    await fileStream.CopyToAsync(file);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        public string GetDownloadUrl(string fileName, string? projectId = null)
        {
            var rutaBase = _configuration["files:ruta_final"];
            if (string.IsNullOrEmpty(rutaBase)) return "";
            var rutaDestino = string.IsNullOrEmpty(projectId) ? rutaBase : Path.Combine(rutaBase, projectId);
            
            // Buscamos la versión con [R]
            var fileNameWithR = fileName;
            if (fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                fileNameWithR = fileName.Insert(fileName.Length - 4, "[R]");
            else
                fileNameWithR = fileName + "[R]";

            return Path.Combine(rutaDestino, fileNameWithR);
        }
    }
}
