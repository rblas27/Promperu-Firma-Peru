using FIRMA.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Text;
using Microsoft.AspNetCore.Cors;

namespace FIRMA.Servicios.WebApi.Controllers
{
    /// <summary>
    /// Modelo para recibir la petición de Base64 desde el integrador.
    /// </summary>
    public class Base64Request
    {
        public string? url { get; set; }
        public string? param_token { get; set; }
        public string? name { get; set; } // Agregado para compatibilidad
        public string? projectId { get; set; }
    }

    [Route("")]
    [ApiController]
    public class FirmaController : ControllerBase
    {
        private readonly IFirmaService _firmaService;
        private readonly IConfiguration _configuration;

        public FirmaController(IFirmaService firmaService, IConfiguration configuration)
        {
            _firmaService = firmaService;
            _configuration = configuration;
        }

        #region 1. upload
        [HttpPost("upload/{name}")]
        public async Task<IActionResult> Upload(string name, IFormFile file, string? projectId = null)
        {
            try
            {
                if (file == null || file.Length == 0) return BadRequest("Archivo vacío.");
                
                var logsDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
                if (!Directory.Exists(logsDir)) Directory.CreateDirectory(logsDir);
                var logPath = Path.Combine(logsDir, $"log_{DateTime.Now:yyyy-MM-dd}.txt");

                var rutaBase = _configuration["files:ruta"];
                if (string.IsNullOrEmpty(rutaBase)) return StatusCode(500, "Configuración de ruta faltante.");
                
                var finalFileName = file.FileName;
                var rutaFinal = string.IsNullOrEmpty(projectId) ? rutaBase : Path.Combine(rutaBase, projectId);
                if (!Directory.Exists(rutaFinal)) Directory.CreateDirectory(rutaFinal);

                var filePath = Path.Combine(rutaFinal, finalFileName);
                System.IO.File.AppendAllText(logPath, $"[{DateTime.Now}] Guardando en: {filePath}\n");

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                return Ok(new { status = 200, message = "Archivo subido correctamente.", fileName = finalFileName, project = projectId });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Error al subir: {ex.Message}");
            }
        }
        #endregion

        #region 2. Convertibase64
        /// <summary>
        /// Acepta datos tanto de Form como de JSON para evitar errores 400.
        /// </summary>
        [HttpPost("Convertibase64")]
        public async Task<IActionResult> ConvertiBase64()
        {
            try
            {
                // 1. Intentar obtener de la URL (Query String) - Como en tu Postman
                string finalUrl = Request.Query["url"].ToString();
                string finalToken = Request.Query["name"].ToString();
                if (string.IsNullOrEmpty(finalToken)) finalToken = Request.Query["param_token"].ToString();
                string finalProject = Request.Query["projectId"].ToString();

                // 2. Intentar obtener del Formulario (application/x-www-form-urlencoded) - Como en tu Tabla
                if (Request.HasFormContentType)
                {
                    if (string.IsNullOrEmpty(finalUrl)) finalUrl = Request.Form["url"].ToString();
                    if (string.IsNullOrEmpty(finalToken)) 
                    {
                        finalToken = Request.Form["name"].ToString();
                        if (string.IsNullOrEmpty(finalToken)) finalToken = Request.Form["param_token"].ToString();
                    }
                    if (string.IsNullOrEmpty(finalProject)) finalProject = Request.Form["projectId"].ToString();
                }

                // 3. Intentar obtener del Body (JSON) - Para compatibilidad con otros proyectos
                if (string.IsNullOrEmpty(finalUrl) || string.IsNullOrEmpty(finalToken))
                {
                    try 
                    {
                        Request.EnableBuffering();
                        using var reader = new StreamReader(Request.Body, leaveOpen: true);
                        var bodyStr = await reader.ReadToEndAsync();
                        Request.Body.Position = 0; // Reset para no romper otras lecturas

                        if (!string.IsNullOrEmpty(bodyStr))
                        {
                            var bodyJson = JsonSerializer.Deserialize<Base64Request>(bodyStr);
                            if (string.IsNullOrEmpty(finalUrl)) finalUrl = bodyJson?.url;
                            if (string.IsNullOrEmpty(finalToken)) finalToken = bodyJson?.name ?? bodyJson?.param_token;
                            if (string.IsNullOrEmpty(finalProject)) finalProject = bodyJson?.projectId;
                        }
                    } catch { /* Ignorar si no es JSON */ }
                }

                if (string.IsNullOrEmpty(finalUrl) || string.IsNullOrEmpty(finalToken))
                    return BadRequest(new { status = 400, message = "Faltan parámetros: 'url' y 'name' son requeridos." });

                var querySuffix = string.IsNullOrEmpty(finalProject) ? "" : (finalUrl.Contains("?") ? $"&projectId={finalProject}" : $"?projectId={finalProject}");
                
                var jsonParaIntegrador = new
                {
                    param_url = finalUrl.Contains("projectId") ? finalUrl : $"{finalUrl}{querySuffix}",
                    param_token = finalToken,
                    document_extension = "pdf"
                };

                var jsonString = JsonSerializer.Serialize(jsonParaIntegrador);
                var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(jsonString));

                return Ok(new { status = 200, result = base64 });
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }
        #endregion

        #region 3. param
        [HttpPost("param")]
        [EnableCors("AllowAll")]
        public async Task<IActionResult> Firmar([FromForm] string? param, [FromForm] string? param_token, [FromForm] string? name, [FromForm] string? projectId = null)
        {
            // Fallback para projectId
            if (string.IsNullOrEmpty(projectId)) projectId = Request.Form["projectId"].ToString();
            if (string.IsNullOrEmpty(projectId)) projectId = Request.Query["projectId"].ToString();

            var fileName = param ?? param_token ?? name;
            if (string.IsNullOrEmpty(fileName)) fileName = Request.Form["param"].ToString();
            if (string.IsNullOrEmpty(fileName)) fileName = Request.Form["param_token"].ToString();

            try
            {
                var token = await _firmaService.GetFirmaPeruTokenAsync();
                var parameters = _firmaService.GetParameters(fileName ?? "", token, projectId);
                
                var host = _configuration["Host:Url"];
                var querySuffix = string.IsNullOrEmpty(projectId) ? "" : $"?projectId={projectId}";
                parameters.uploadDocumentSigned = $"{host}/callback-firma/{Uri.EscapeDataString(fileName ?? "")}{querySuffix}";

                var options = new JsonSerializerOptions { PropertyNamingPolicy = null };
                string json = JsonSerializer.Serialize(parameters, options);
                string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
                
                return Ok(base64);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }
        #endregion


                #region 4. download
        [HttpPost("donwload")]
        
        public IActionResult Download(string? archivo, string? projectId = null)
        {
            // Buscamos el archivo en: Parámetro > Formulario > QueryString
            var finalArchivo = (archivo ?? "").Trim();
            if (string.IsNullOrEmpty(finalArchivo) && Request.HasFormContentType) finalArchivo = Request.Form["archivo"].ToString();
            if (string.IsNullOrEmpty(finalArchivo)) finalArchivo = Request.Query["archivo"].ToString();
            finalArchivo = finalArchivo.Trim();

            // Buscamos el projectId en: Parámetro > Formulario > QueryString
            var finalProject = (projectId ?? "").Trim();
            if (string.IsNullOrEmpty(finalProject) && Request.HasFormContentType) finalProject = Request.Form["projectId"].ToString();
            if (string.IsNullOrEmpty(finalProject)) finalProject = Request.Query["projectId"].ToString();
            finalProject = finalProject.Trim();

            try
            {
                if (string.IsNullOrEmpty(finalArchivo)) return BadRequest("El nombre del archivo es obligatorio.");

                // Obtenemos la ruta física (el servicio ya pone el [F])
                var path = _firmaService.GetDownloadUrl(finalArchivo, finalProject);
                
                // Fallback: Si no existe en el proyecto, buscamos en la raíz
                if (!System.IO.File.Exists(path) && !string.IsNullOrEmpty(finalProject))
                {
                    path = _firmaService.GetDownloadUrl(finalArchivo, null);
                }

                WriteLog($"DOWNLOAD -> Buscando en: {path}");

                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
                {
                    WriteLog($"DOWNLOAD -> NO ENCONTRADO en ninguna ruta.");
                    return NotFound($"No se encuentra el archivo '{finalArchivo}' con sufijo [F] en el sistema.");
                }

                // Forzamos el nombre de descarga para que el navegador lo vea con [F]
                string downloadName = Path.GetFileName(path);
                var fileBytes = System.IO.File.ReadAllBytes(path);
                
                return File(fileBytes, "application/pdf", downloadName);
            }
            catch (Exception ex)
            {
                WriteLog($"DOWNLOAD -> ERROR: {ex.Message}");
                return StatusCode(500, "Error interno al procesar la descarga.");
            }
        }
        #endregion
        
        #region 4. download (Legacy)
        /*
        [HttpGet("download")]
        [HttpPost("donwload")] // Mantenemos el error de dedo por compatibilidad
        public IActionResult Download(string archivo, string? projectId = null)
        {
            if (string.IsNullOrEmpty(projectId)) projectId = Request.Query["projectId"].ToString();
            try
            {
                var path = _firmaService.GetDownloadUrl(archivo, projectId);
                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) 
                    return NotFound("El archivo no existe.");

                var fileBytes = System.IO.File.ReadAllBytes(path);
                return File(fileBytes, "application/pdf", Path.GetFileName(path));
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }
        */
        #endregion

        #region 5. callback-firma
        [HttpPost("callback-firma/{id}")]
        public async Task<IActionResult> CallbackFirma(string id, IFormFile signed_file, string? projectId = null)
        {
            try
            {
                if (signed_file == null) return BadRequest("No se recibió el archivo.");
                using var stream = signed_file.OpenReadStream();
                var success = await _firmaService.SaveSignedDocumentAsync(id, stream, projectId);
                if (success) return Ok(new { status = 200, id, message = "OK" });
                return StatusCode(500, "Error al guardar.");
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }
        #endregion

        private void WriteLog(string message)
        {
            try
            {
                var logsDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
                if (!Directory.Exists(logsDir)) Directory.CreateDirectory(logsDir);
                var logPath = Path.Combine(logsDir, $"log_{DateTime.Now:yyyy-MM-dd}.txt");
                System.IO.File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss}] {message}\n");
            }
            catch { /* Ignorar errores de log */ }
        }
    }
}
