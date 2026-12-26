using Genealogie.Web;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOptions<ClientConfiguration>()
    .BindConfiguration(ClientConfiguration.Section)
    .PostConfigure<IConfiguration>((client, configuration) => client.PinSourceTo(configuration["Build:Commit"]))
    .ValidateDataAnnotations()
    .ValidateOnStart();

var relayApi = ApiRelay.IsEnabled(builder.Configuration);
if (relayApi)
{
    builder.Services.AddApiRelay(builder.Configuration);
}

var app = builder.Build();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    if (!app.Environment.IsDevelopment())
    {
        context.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; style-src 'self' 'unsafe-inline'";
    }
    context.Response.OnStarting(() =>
    {
        context.Response.Headers["X-Genealogy-Version"] = app.Configuration["Build:Commit"] ?? "local";
        return Task.CompletedTask;
    });
    await next(context);
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseFormerAddressRedirection();
app.UseStaticFiles();
app.MapGet("/config.json", (IOptions<ClientConfiguration> configuration) => Results.Ok(configuration.Value));
if (relayApi)
{
    app.MapReverseProxy();
}

app.MapFallbackToFile("index.html");

app.Run();
