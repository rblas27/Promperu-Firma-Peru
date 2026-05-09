using FIRMA.Domain.Interfaces;
using FIRMA.Application.Services;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.Http.Features;

try 
{
    var builder = WebApplication.CreateBuilder(args);

    // Configuración de límites de subida para archivos pesados
    builder.Services.Configure<FormOptions>(options =>
    {
        options.ValueLengthLimit = int.MaxValue;
        options.MultipartBodyLengthLimit = int.MaxValue;
        options.MemoryBufferThreshold = int.MaxValue;
    });

    builder.WebHost.ConfigureKestrel(serverOptions =>
    {
        serverOptions.Limits.MaxRequestBodySize = int.MaxValue;
    });

    // Configuración de Controladores y JSON
    builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            // Importante: Mantiene el case-sensitive para compatibilidad con el firmador (RENIEC)
            options.JsonSerializerOptions.PropertyNamingPolicy = null; 
        });

    builder.Services.AddHttpClient();
    builder.Services.AddScoped<IFirmaService, FirmaService>();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();

    // CORS: Configuración robusta para desarrollo y producción
    var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? new string[] { "*" };
    
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AllowAll",
            policy =>
            {
                if (corsOrigins.Length == 0 || corsOrigins.Contains("*"))
                {
                    policy.AllowAnyOrigin()
                          .AllowAnyHeader()
                          .AllowAnyMethod();
                }
                else
                {
                    policy.WithOrigins(corsOrigins)
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .AllowCredentials();
                }

                policy.SetPreflightMaxAge(TimeSpan.FromMinutes(10));
            });
    });

    var app = builder.Build();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseCors("AllowAll");
    
    // Configuración dinámica de rutas físicas desde appsettings.json
    var rutaDocs = builder.Configuration["files:ruta"] ?? throw new Exception("Falta 'files:ruta' en appsettings.json");
    var rutaFinal = builder.Configuration["files:ruta_final"] ?? throw new Exception("Falta 'files:ruta_final' en appsettings.json");
    var rutaImagenes = builder.Configuration["files:ruta_imagenes"] ?? throw new Exception("Falta 'files:ruta_imagenes' en appsettings.json");
    
    // Asegurar existencia de directorios de trabajo
    if (!Directory.Exists(rutaDocs)) Directory.CreateDirectory(rutaDocs);
    if (!Directory.Exists(rutaFinal)) Directory.CreateDirectory(rutaFinal);
    if (!Directory.Exists(rutaImagenes)) Directory.CreateDirectory(rutaImagenes);

    // Servidor de archivos estáticos para Documentos
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(rutaDocs),
        RequestPath = "/files/doc"
    });

    // Servidor de archivos estáticos para Imágenes (Sellos)
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(rutaImagenes),
        RequestPath = "/files/imagenes"
    });

    app.UseAuthorization();
    app.MapControllers();

    app.Lifetime.ApplicationStopping.Register(() => {
        Console.WriteLine("Finalizando el servicio de firma...");
    });

    app.Run();
}
catch (Exception ex)
{
    Console.WriteLine("FALLO CRITICO EN STARTUP:");
    Console.WriteLine(ex.Message);
}
