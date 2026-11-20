using b2b_e_commerce_api;
using b2b_e_commerce_bll.JWT;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Load YAML Configuration
builder.Configuration
    .AddYamlFile("appSettings.yaml.token", optional: true, reloadOnChange: true)
    .AddYamlFile("appSettings.yaml", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables();

// Register Controller services
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
}).ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = contexto =>
    {
        var claves = contexto.ModelState.Where(e => e.Value?.Errors.Count > 0).Select(e => e.Key).ToList();

        if (claves.Contains(""))
        {
            return new BadRequestObjectResult("El cuerpo de la solicitud es requerido.");
        }

        if (claves.Any(c => c.StartsWith('$')))
        {
            claves = claves.Where(c => c.StartsWith('$')).ToList();
        }

        var campos = claves.Select(c => c.TrimStart('$', '.')).Distinct();

        return new BadRequestObjectResult($"Los siguientes campos no son válidos: {string.Join(", ", campos)}.");
    };
});

// API endpoint discovery
builder.Services.AddEndpointsApiExplorer();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<TransformadorSeguridadBearer>();
});

// Registrar Dependencias
builder.Services.ConfigurarServicios(builder.Configuration);

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "B2B E-Commerce API v1"
        );
    });
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();