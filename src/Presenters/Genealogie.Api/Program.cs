using Genealogie.Api.Accounts;
using Genealogie.Api.Composition;
using Genealogie.Api.Genealogy;
using Genealogie.Api.Identification;
using Genealogie.Api.Invitations;
using Genealogie.Api.OAuth;
using Genealogie.Api.Sharing;

var builder = WebApplication.CreateBuilder(args);
builder.AddGenealogie();

var app = builder.Build();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Genealogy-Version"] = app.Configuration["Build:Commit"] ?? "local";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next(context);
});

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors(CompositionRoot.CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapAccountEndpoints();
app.MapOAuthEndpoints();
app.MapGenealogyEndpoints();
app.MapCommuneEndpoints();
app.MapSharingEndpoints();
app.MapIdentificationEndpoints();
app.MapInvitationEndpoints();
app.MapGet("/healthz", () => Results.Ok());
app.MapMcp("/mcp").RequireAuthorization(CompositionRoot.McpPolicy);

app.Run();
