using System.Text.Json.Serialization;
using ConcursoDev.Data;
using ConcursoDev.Jobs;
using ConcursoDev.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Configuration.AddEnvironmentVariables();
var portaLocal = builder.Configuration.GetValue("PortaLocal", 5137);
builder.WebHost.UseUrls($"http://localhost:{portaLocal}");
builder.Services.AddDbContext<ConcursosDb>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Concursos")));
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
    options.MultipartBodyLengthLimit = DownloadPublico.LimitePdf + 65536);
builder.Services.AddHttpClient<OpenAi>();
builder.Services.AddSingleton<DownloadPublico>();
builder.Services.AddScoped<FonteIfro>();
builder.Services.AddScoped<AnaliseEdital>();
builder.Services.AddSingleton<Atualizacao>();
builder.Services.AddHostedService<Agenda>();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<ConcursosDb>().Database.EnsureCreatedAsync();

app.Use(async (context, next) =>
{
    var host = context.Request.Host.Host;
    if (host is not ("localhost" or "127.0.0.1" or "[::1]") ||
        (context.Request.Headers.TryGetValue("Origin", out var origin) &&
         context.Request.Method is "POST" or "PUT" or "PATCH" &&
         !string.Equals(origin.ToString(), $"http://{context.Request.Host}", StringComparison.OrdinalIgnoreCase)))
    {
        context.Response.StatusCode = 403;
        return;
    }
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
app.Run();
