using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using VaultSharp;
using VaultSharp.V1.AuthMethods.Token;
using VaultSharp.V1.Commons;
using MongoDB.Driver;
using MemberService.Repositories;
using MemberService.Messaging;
using NLog;
using NLog.Web;

// Initialize NLog
var logger = NLog.LogManager.Setup()
    .LoadConfigurationFromAppSettings()
    .GetCurrentClassLogger();

logger.Info("Starting MemberService");

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Configure NLog
    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    // Connect to Vault
    string vaultToken = builder.Configuration["VAULT_TOKEN"]
        ?? throw new InvalidOperationException("VAULT_TOKEN is missing");

    string vaultAddr = builder.Configuration["VAULT_ADDR"]
        ?? throw new InvalidOperationException("VAULT_ADDR is missing");

    var authMethod = new TokenAuthMethodInfo(vaultToken);

    var httpClientHandler = new HttpClientHandler();
    httpClientHandler.ServerCertificateCustomValidationCallback =
        (message, cert, chain, errors) => true;

    var vaultSettings = new VaultClientSettings(vaultAddr, authMethod)
    {
        MyHttpClientProviderFunc = handler => new HttpClient(httpClientHandler)
    };

    IVaultClient vaultClient = new VaultClient(vaultSettings);

    // Get Issuer and Secret from Vault
    Secret<SecretData> jwtSecret =
        await vaultClient.V1.Secrets.KeyValue.V2.ReadSecretAsync(
            path: "jwt",
            mountPoint: "secret");

    string myIssuer = jwtSecret.Data.Data["Issuer"].ToString()!;
    string mySecret = jwtSecret.Data.Data["Secret"].ToString()!;

    // Configure JWT authentication
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = myIssuer,
                ValidAudience = "fitlife-api",

                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(mySecret))
            };
        });

    // Add services to the container
    builder.Services.AddAuthorization();

    builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.Converters.Add(
                new System.Text.Json.Serialization.JsonStringEnumConverter(
                    allowIntegerValues: false));
        });

    builder.Services.AddOpenApi();

    // Configure MongoDB connection
    builder.Services.AddSingleton<IMongoClient>(_ =>
        new MongoClient(
            builder.Configuration["MongoDB:ConnectionString"]
            ?? throw new InvalidOperationException(
                "MongoDB connection string is missing.")));

    // Register MemberDb database
    builder.Services.AddSingleton<IMongoDatabase>(sp =>
        sp.GetRequiredService<IMongoClient>()
            .GetDatabase("MemberDb"));

    // Register member repository
    builder.Services.AddScoped<IMemberRepository, MemberRepository>();

    // Register RabbitMQ event publisher
    builder.Services.AddScoped<
        IMemberEventPublisher, MemberEventPublisher>();

    var app = builder.Build();

    // Configure the HTTP request pipeline
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    app.UseHttpsRedirection();

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();

    // Health endpoint
    app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));

    app.Run();
}
catch (Exception ex)
{
    // Log unexpected application failures
    logger.Error(ex, "MemberService stopped unexpectedly");
    throw;
}
finally
{
    // Flush logs and release NLog resources
    NLog.LogManager.Shutdown();
}