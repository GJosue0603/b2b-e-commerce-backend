using b2b_e_commerce_bll;
using b2b_e_commerce_bll.Proxies;
using b2b_e_commerce_bll.JWT;
using b2b_e_commerce_models;
using b2b_e_commerce_repository;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Driver;
using Amazon.SQS;
using Amazon.S3;
using Amazon.Runtime;
using b2b_e_commerce_bll.Mensajeria;
using System.Text;
using b2b_e_commerce_utilities;
using MongoDB.Bson;

namespace b2b_e_commerce_api
{
    public static class ConfiguracionDeServicios
    {
        public static IServiceCollection ConfigurarServicios(this IServiceCollection servicios, IConfiguration configuracion)
        {
            #region JWT
            // Servicios de JWT
            var secreto = configuracion["Jwt:Secreto"];
            var emisor = configuracion["Jwt:Emisor"];
            var audiencia = configuracion["Jwt:Audiencia"];
            var expiracion = configuracion.GetValue<int>("Jwt:ExpiracionEnMinutos");

            if (string.IsNullOrWhiteSpace(secreto) || secreto.StartsWith("__") || Encoding.UTF8.GetByteCount(secreto) < 32)
            {
                throw new InvalidOperationException("Jwt:Secreto debe contener una clave válida de al menos 32 bytes.");
            }

            if (string.IsNullOrWhiteSpace(emisor) || string.IsNullOrWhiteSpace(audiencia) || emisor.StartsWith("__") || audiencia.StartsWith("__"))
            {
                throw new InvalidOperationException("Jwt:Emisor y Jwt:Audiencia deben estar configurados.");
            }

            if (expiracion <= 0)
            {
                throw new InvalidOperationException("Jwt:ExpiracionEnMinutos debe ser mayor que cero.");
            }

            servicios.AddAuthorization();
            servicios.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
            {
                options.RequireHttpsMetadata = false;
                options.IncludeErrorDetails = false;
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async contexto =>
                    {
                        if (contexto.Principal is null || !ObjectId.TryParse(UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(contexto.Principal), out var id))
                        {
                            contexto.Fail("El JWT no identifica a un usuario válido.");
                            return;
                        }

                        var usuarios = contexto.HttpContext.RequestServices.GetRequiredService<IRepositorioDeUsuarios>();
                        var usuario = await usuarios.ObtenerUsuarioPorId(id.ToString());
                        if (usuario?.Activo != true || !contexto.Principal.IsInRole(usuario.Rol))
                        {
                            contexto.Fail("La cuenta no está activa o su rol cambió.");
                        }
                    }
                };
                options.TokenValidationParameters =
                    new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = emisor,
                        ValidAudience = audiencia,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secreto)),
                        ClockSkew = TimeSpan.Zero,
                        RoleClaimType = Constantes.ROL_CLAIM
                    };
            });
            servicios.AddSingleton<IProveedorDeTokens, ProveedorDeTokens>();
            #endregion

            #region SQS
            servicios.AddSingleton<IAmazonSQS>(sp =>
            {
                var serviceUrl = configuracion["AWS:ServiceURL"];
                var region = configuracion["AWS:Region"];

                if (string.IsNullOrWhiteSpace(serviceUrl) || string.IsNullOrWhiteSpace(region))
                {
                    throw new InvalidOperationException("La configuración de Amazon SQS está incompleta.");
                }

                var sqsConfig = new AmazonSQSConfig
                {
                    ServiceURL = serviceUrl,
                    AuthenticationRegion = region
                };

                return new AmazonSQSClient(new BasicAWSCredentials("test", "test"), sqsConfig);
            });
            servicios.AddScoped<IServicioDeColaCorreos, ServicioDeColaCorreos>();
            #endregion

            servicios.AddSingleton<IAmazonS3>(_ =>
            {
                var region = configuracion["AWS:Region"];
                var serviceUrl = configuracion["AWS:ServiceURL"];
                if (string.IsNullOrWhiteSpace(region) || !Uri.TryCreate(serviceUrl, UriKind.Absolute, out var endpoint) || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps) || (!endpoint.IsLoopback && endpoint.Host != "localstack"))
                {
                    throw new InvalidOperationException("AWS:ServiceURL debe apuntar a LocalStack y AWS:Region debe estar configurada.");
                }

                var s3Config = new AmazonS3Config
                {
                    ServiceURL = endpoint.AbsoluteUri,
                    AuthenticationRegion = region,
                    ForcePathStyle = true
                };

                return new AmazonS3Client(new BasicAWSCredentials("test", "test"), s3Config);
            });

            // Servicios
            servicios.AddScoped<IServicioDeUsuarios, ServicioDeUsuarios>();
            servicios.AddScoped<IServicioDeAutenticacion, ServicioDeAutenticacion>();
            servicios.AddScoped<IServicioDeProductos, ServicioDeProductos>();
            servicios.AddScoped<IServicioDeImagenesDeProductos, ServicioDeImagenesDeProductos>();
            servicios.AddScoped<IServicioDeCategorias, ServicioDeCategorias>();
            servicios.AddScoped<IServicioDeCarrito, ServicioDeCarrito>();
            servicios.AddScoped<IServicioDeSolicitudesPyme, ServicioDeSolicitudesPyme>();
            servicios.AddScoped<IServicioDeAcreditacionesPyme, ServicioDeAcreditacionesPyme>();
            servicios.AddScoped<IServicioDeValidacionDeUsuarios, ServicioDeValidacionDeUsuarios>();
            servicios.AddScoped<IServicioDePagos, ServicioDePagos>();
            servicios.AddScoped<IServicioDePedidos, ServicioDePedidos>();
            servicios.AddHttpClient<IClienteDeTipoDeCambio, ClienteDeTipoDeCambio>(cliente =>
            {
                cliente.BaseAddress = new Uri("https://api.hacienda.go.cr/");
                cliente.Timeout = TimeSpan.FromSeconds(10);
            });
            servicios.AddHttpClient<IClienteDePayPal, ClienteDePayPal>(cliente =>
            {
                cliente.BaseAddress = new Uri("https://api-m.sandbox.paypal.com/");
                cliente.Timeout = TimeSpan.FromSeconds(20);
            }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(new[] { "Authorization" });

            // Repositorios
            var mongoConnectionString = configuracion["Mongo:ConnectionString"];
            if (string.IsNullOrWhiteSpace(mongoConnectionString) || mongoConnectionString.StartsWith("__"))
            {
                throw new InvalidOperationException("Mongo:ConnectionString no está configurada.");
            }

            servicios.AddSingleton<IMongoClient>(_ => new MongoClient(mongoConnectionString));
            servicios.AddScoped<IRepositorioDeUsuarios, RepositorioDeUsuarios>();
            servicios.AddScoped<IRepositorioDeRegistrosPendientes, RepositorioDeRegistrosPendientes>();
            servicios.AddScoped<IRepositorioDeProductos, RepositorioDeProductos>();
            servicios.AddScoped<IRepositorioDeCategorias, RepositorioDeCategorias>();
            servicios.AddScoped<IRepositorioDeCarritos, RepositorioDeCarritos>();
            servicios.AddScoped<IRepositorioDeSolicitudesPyme, RepositorioDeSolicitudesPyme>();
            servicios.AddScoped<IRepositorioDeAcreditacionesPyme, RepositorioDeAcreditacionesPyme>();
            servicios.AddScoped<IRepositorioDePagos, RepositorioDePagos>();
            servicios.AddScoped<IRepositorioDePedidos, RepositorioDePedidos>();

            return servicios;
        }
    }
}
