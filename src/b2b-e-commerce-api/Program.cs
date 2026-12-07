using b2b_e_commerce_api;
using b2b_e_commerce_bll.JWT;
using b2b_e_commerce_models.Enum;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Load YAML Configuration
builder.Configuration.AddYamlFile("appSettings.yaml.token", optional: true, reloadOnChange: true).AddYamlFile("appSettings.yaml", optional: true, reloadOnChange: true).AddEnvironmentVariables();

// Register Controller services
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// API endpoint discovery
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddExceptionHandler<ManejadorDeExcepciones>();
builder.Services.AddProblemDetails();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<TransformadorSeguridadBearer>();
    options.CreateSchemaReferenceId = tipo => (Nullable.GetUnderlyingType(tipo.Type) ?? tipo.Type) == typeof(EstadoSolicitudPyme) ? null : OpenApiOptions.CreateDefaultSchemaReferenceId(tipo);
    options.AddSchemaTransformer((esquema, contexto, _) =>
    {
        if ((Nullable.GetUnderlyingType(contexto.JsonTypeInfo.Type) ?? contexto.JsonTypeInfo.Type) == typeof(EstadoSolicitudPyme))
        {
            esquema.Type = JsonSchemaType.String;
            esquema.Enum = esquema.Enum?.Where(valor => valor != null).ToList();
        }

        return Task.CompletedTask;
    });
});

// Registrar Dependencias
builder.Services.ConfigurarServicios(builder.Configuration);

var app = builder.Build();
app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "B2B E-Commerce API v1");
    });
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
