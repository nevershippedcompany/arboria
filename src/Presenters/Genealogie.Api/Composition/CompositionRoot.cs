using System.Threading.RateLimiting;
using Genealogie.Api.Accounts;
using Genealogie.Api.Authentication;
using Genealogie.Api.Genealogy;
using Genealogie.Api.Mcp;
using Genealogie.Api.OAuth;
using Genealogie.Application.Accounts;
using Genealogie.Application.Accounts.CompleteLogin;
using Genealogie.Application.Accounts.CompleteRegistration;
using Genealogie.Application.Accounts.GetAccount;
using Genealogie.Application.Accounts.RequestLogin;
using Genealogie.Application.Accounts.RequestRegistration;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Application.Identification.GetIdentification;
using Genealogie.Application.Identification.IdentifyAccount;
using Genealogie.Application.Identification.StartTree;
using Genealogie.Application.Identification.WithdrawIdentification;
using Genealogie.Application.Invitations;
using Genealogie.Application.Invitations.AcceptInvitation;
using Genealogie.Application.Invitations.EmailInvitation;
using Genealogie.Application.Invitations.InviteRelative;
using Genealogie.Application.Invitations.ListReceivedInvitations;
using Genealogie.Application.Invitations.ListSentInvitations;
using Genealogie.Application.Invitations.ReadFamilyTree;
using Genealogie.Application.Invitations.WithdrawInvitation;
using Genealogie.Application.Sharing;
using Genealogie.Application.Sharing.CreateShareLink;
using Genealogie.Application.Sharing.ListShareLinks;
using Genealogie.Application.Sharing.OpenShareLink;
using Genealogie.Application.Sharing.RevokeShareLink;
using Genealogie.Application.Verifications;
using Genealogie.Infrastructure.Accounts;
using Genealogie.Infrastructure.Common;
using Genealogie.Infrastructure.EventStore;
using Genealogie.Infrastructure.Genealogy;
using Genealogie.Infrastructure.Invitations;
using Genealogie.Infrastructure.Loops;
using Genealogie.Infrastructure.PersonalData;
using Genealogie.Infrastructure.Sharing;
using Genealogie.Infrastructure.Verifications;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Protocol;

namespace Genealogie.Api.Composition;

/// <summary>Wires every port to its implementation, per environment.</summary>
public static class CompositionRoot
{
    public const string CorsPolicy = "web";

    /// <summary>Lets in the access tokens issued for the MCP server, and only them.</summary>
    public const string McpPolicy = "mcp";

    private const int MinimumKeySize = 32;

    public static WebApplicationBuilder AddGenealogie(this WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment() && !builder.Configuration.GetValue("PersonalData:Encryption:Enabled", true))
        {
            throw new InvalidOperationException("Personal data encryption is required outside development.");
        }

        builder.Services
            .AddUseCases()
            .AddGenealogyStorage()
            .AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment())
            .AddJwtAuthentication()
            .AddOAuth()
            .AddMcp()
            .AddRateLimits()
            .AddCors(options => options.AddPolicy(CorsPolicy, policy => policy
                .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
                .AllowAnyHeader()
                .AllowAnyMethod()))
            .AddProblemDetails()
            .AddOpenApi();

        return builder;
    }

    private static IServiceCollection AddUseCases(this IServiceCollection services) =>
        services
            .AddScoped(typeof(OneTimeCodeVerification<>))
            .AddScoped<RequestRegistration>()
            .AddScoped<CompleteRegistration>()
            .AddScoped<RequestLogin>()
            .AddScoped<CompleteLogin>()
            .AddScoped<GetAccount>()
            .AddScoped<GenealogyJournal>()
            .AddScoped<RecordPerson>()
            .AddScoped<WithdrawPerson>()
            .AddScoped<MergePeople>()
            .AddScoped<RecordSource>()
            .AddScoped<AttachEvidence>()
            .AddScoped<WithdrawEvidence>()
            .AddScoped<RecordPlace>()
            .AddScoped<RecordLifeEvent>()
            .AddScoped<PreferLifeEvent>()
            .AddScoped<RuleOutLifeEvent>()
            .AddScoped<ReopenLifeEvent>()
            .AddScoped<WithdrawLifeEvent>()
            .AddScoped<RecordParticipant>()
            .AddScoped<WithdrawParticipant>()
            .AddScoped<RecordCertainty>()
            .AddScoped<PreserveReference>()
            .AddScoped<ApplyGenealogyBatch>()
            .AddScoped<ReadVocabulary>()
            .AddScoped<ReadTree>()
            .AddScoped<ReadDocument>()
            .AddScoped<StartTransfer>()
            .AddScoped<ReadTransfer>()
            .AddScoped<ReceiveTransfer>()
            .AddScoped<WithdrawDocument>()
            .AddScoped<CreateShareLink>()
            .AddScoped<RevokeShareLink>()
            .AddScoped<ListShareLinks>()
            .AddScoped<OpenShareLink>()
            .AddScoped<GetIdentification>()
            .AddScoped<IdentifyAccount>()
            .AddScoped<StartTree>()
            .AddScoped<SearchCommunes>()
            .AddScoped<WithdrawIdentification>()
            .AddScoped<InviteRelative>()
            .AddScoped<EmailInvitation>()
            .AddScoped<AcceptInvitation>()
            .AddScoped<WithdrawInvitation>()
            .AddScoped<ListSentInvitations>()
            .AddScoped<ListReceivedInvitations>()
            .AddScoped<ReadFamilyTree>();

    private static IServiceCollection AddGenealogyStorage(this IServiceCollection services)
    {
        services.AddOptions<DocumentStoreOptions>().BindConfiguration("Documents");
        return services
            .AddSingleton<ITransferStore, PrivateTransfers>()
            .AddSingleton<IDocumentMedia, DocumentMedia>()
            .AddSingleton<IDocumentStore, PrivateDocumentStore>();
    }

    private static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        ConfigurationManager configuration,
        bool development)
    {
        services
            .AddSingleton<IClock, SystemClock>()
            .AddSingleton<FileDataKeyStore>()
            .AddSingleton<IIdentifierGenerator, RandomIdentifierGenerator>()
            .AddSingleton<IOneTimeCodeGenerator, RandomOneTimeCodeGenerator>()
            .AddMemoryCache()
            .AddSingleton(typeof(IPendingVerificationStore<>), typeof(InMemoryPendingVerificationStore<>))
            .AddSingleton<IEventStore, FileEventStore>()
            .AddSingleton<IShareLinkSecrets, RandomShareLinkSecrets>()
            .AddSingleton<IInvitationSender, UnavailableInvitationSender>()
            .AddSingleton<IEmailAddressFingerprinter, HmacEmailAddressFingerprinter>();

        services.AddHttpClient<ICommuneDirectory, GeoApiCommuneDirectory>(http => http.Timeout = TimeSpan.FromSeconds(5));

        services.AddOptions<FileEventStoreOptions>().BindConfiguration(FileEventStoreOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<EmailFingerprintOptions>().BindConfiguration(EmailFingerprintOptions.Section)
            .ValidateDataAnnotations()
            .Validate(options => IsKey(options.Key), $"{EmailFingerprintOptions.Section}:Key must be a base64 key of at least {MinimumKeySize} bytes.")
            .ValidateOnStart();

        services.AddOptions<PersonalDataEncryptionOptions>().BindConfiguration(PersonalDataEncryptionOptions.Section)
            .ValidateDataAnnotations()
            .Validate(options => IsKey(options.MasterKey, exactSize: true), $"{PersonalDataEncryptionOptions.Section}:MasterKey must be a base64 key of {MinimumKeySize} bytes.")
            .ValidateOnStart();

        if (configuration.GetValue("PersonalData:Encryption:Enabled", defaultValue: true))
        {
            services.AddSingleton<IPersonalDataProtector, AesGcmPersonalDataProtector>();
        }
        else
        {
            services.AddSingleton<IPersonalDataProtector, PlaintextPersonalDataProtector>();
        }

        return configuration["OneTimeCodes:Sender"] switch
        {
            "Loops" => services.AddLoopsSender(),
            "File" => services.AddPrivateFileSender(),
            // Whoever reads the logs could log in as anyone, so the logs only carry codes on a developer's machine.
            "Log" when development => services.AddSingleton<IOneTimeCodeSender, LoggingOneTimeCodeSender>(),
            _ => throw new InvalidOperationException("Choose the File or Loops one-time code sender. Log is development-only."),
        };
    }

    private static IServiceCollection AddPrivateFileSender(this IServiceCollection services)
    {
        services.AddOptions<PrivateFileOneTimeCodeOptions>().BindConfiguration(PrivateFileOneTimeCodeOptions.Section);
        return services.AddSingleton<IOneTimeCodeSender, PrivateFileOneTimeCodeSender>();
    }

    private static IServiceCollection AddLoopsSender(this IServiceCollection services)
    {
        services.AddHttpClient<IOneTimeCodeSender, LoopsOneTimeCodeSender>();
        services.AddHttpClient<IInvitationSender, LoopsInvitationSender>();
        services.AddOptions<LoopsOptions>().BindConfiguration(LoopsOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        return services;
    }

    private static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services
            .AddSingleton<AccessTokenIssuer>()
            .AddSingleton<FileSessionStore>()
            .AddSingleton<Sessions>();
        services.AddOptions<FileSessionStoreOptions>().BindConfiguration(FileSessionStoreOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.Section)
            .ValidateDataAnnotations()
            .Validate(options => IsKey(options.SigningKey), $"{JwtOptions.Section}:SigningKey must be a base64 key of at least {MinimumKeySize} bytes.")
            .ValidateOnStart();

        // Access tokens are read by the JWT handler; a request without one is answered by the MCP handler, whose 401
        // tells an MCP client where to find the authorization server.
        services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = McpAuthenticationDefaults.AuthenticationScheme;
            })
            .AddJwtBearer()
            .AddMcp();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, IOptions<OAuthOptions>>((bearer, jwt, oauth) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    // Each audience opens only its own endpoints: see the authorization policies.
                    ValidAudiences = [jwt.Value.Audience, oauth.Value.McpResource],
                    IssuerSigningKey = AccessTokenIssuer.SigningKey(jwt.Value),
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        // An access token given to an assistant opens the MCP server and nothing else, and one of the web client or the
        // CLI does not open the MCP server.
        services.AddAuthorization();
        services.AddOptions<AuthorizationOptions>().Configure<IOptions<JwtOptions>, IOptions<OAuthOptions>>((authorization, jwt, oauth) =>
        {
            authorization.DefaultPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim(JwtRegisteredClaimNames.Aud, jwt.Value.Audience)
                .Build();
            authorization.AddPolicy(McpPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(JwtRegisteredClaimNames.Aud, oauth.Value.McpResource));
        });
        return services;
    }

    private static IServiceCollection AddOAuth(this IServiceCollection services)
    {
        services.AddSingleton<AuthorizationCodes>();
        services.AddOptions<OAuthOptions>().BindConfiguration(OAuthOptions.Section)
            .ValidateDataAnnotations()
            .Validate(
                options => Uri.TryCreate(options.PublicUrl, UriKind.Absolute, out var url) && url.Scheme is "http" or "https",
                $"{OAuthOptions.Section}:PublicUrl must be the absolute http(s) address Arboria is reached at.")
            .ValidateOnStart();
        return services;
    }

    private static IServiceCollection AddMcp(this IServiceCollection services)
    {
        services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = "genealogie", Title = "Arboria", Version = "1.0.0" };
                options.ServerInstructions = McpInstructions.Text;
            })
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .AddAuthorizationFilters()
            .WithTools([typeof(AccountTools), typeof(GenealogyTools)]);

        services.AddOptions<McpAuthenticationOptions>(McpAuthenticationDefaults.AuthenticationScheme)
            .Configure<IOptions<OAuthOptions>>((mcp, oauth) =>
            {
                mcp.ResourceMetadataUri = new Uri(oauth.Value.McpResourceMetadata);
                mcp.ResourceMetadata = OAuthEndpoints.McpResourceMetadata(oauth.Value);
            });
        return services;
    }

    // Each challenge allows only a few attempts; limiting how often challenges can be requested keeps an attacker
    // from simply asking for new ones, and stops the API from being used to flood a mailbox.
    private static IServiceCollection AddRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AccountEndpoints.OneTimeCodeRateLimit, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));

            // A public service answers these: one account must not use up what it grants the whole application.
            options.AddPolicy(CommuneEndpoints.SearchRateLimit, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
        });

    private static bool IsKey(string candidate, bool exactSize = false)
    {
        var buffer = new byte[candidate.Length];
        return Convert.TryFromBase64String(candidate, buffer, out var size)
            && (exactSize ? size == MinimumKeySize : size >= MinimumKeySize);
    }
}
