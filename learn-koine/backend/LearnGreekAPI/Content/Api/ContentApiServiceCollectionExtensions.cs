using System.IO.Compression;
using LearnGreekAPI.Content.Queries;
using LearnGreekAPI.Controllers.Content;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LearnGreekAPI.Content.Api;

/// <summary>Where the content API is plugged into the host: three calls in <c>Program.cs</c> (content-api.md 7.1).</summary>
public static class ContentApiServiceCollectionExtensions
{
    /// <summary>
    /// Services: snapshot store, JSON encoder, content model-state errors, <c>PublicContent</c> CORS policy,
    /// <c>content</c> rate-limit policy and response compression. Call after <c>AddControllers</c>.
    /// </summary>
    public static IServiceCollection AddContentApi(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ContentSnapshotStore>();
        services.AddSingleton(sp => ContentRateLimitSettings.From(sp.GetRequiredService<IConfiguration>()));

        // 10.7: Greek, ˚, ʼ and ｜ unescaped in every MVC JSON response (auth and score responses are ASCII).
        services.Configure<JsonOptions>(o => o.JsonSerializerOptions.Encoder = ContentProblems.JsonEncoder);

        // 10.5: [ApiController]'s automatic 400 becomes invalid-parameter for content controllers only.
        services.PostConfigure<ApiBehaviorOptions>(o =>
        {
            var defaultFactory = o.InvalidModelStateResponseFactory;
            o.InvalidModelStateResponseFactory = context =>
                context.ActionDescriptor is ControllerActionDescriptor action
                && typeof(ContentControllerBase).IsAssignableFrom(action.ControllerTypeInfo)
                    ? ContentProblems.ToResult(ContentProblems.InvalidParameters(
                        context.ModelState
                            .Where(e => e.Value is { Errors.Count: > 0 })
                            .ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => x.ErrorMessage).ToArray())))
                    : defaultFactory(context);
        });

        // 10.3: any origin, GET only, no credentials. Endpoint metadata wins over the global AllowFrontend.
        services.AddCors(o => o.AddPolicy(CorsPolicies.PublicContent, policy => policy
            .AllowAnyOrigin()
            .WithMethods("GET")
            .AllowAnyHeader()
            .WithExposedHeaders("ETag", "Retry-After")
            .SetPreflightMaxAge(TimeSpan.FromDays(1))));

        // 10.2: the content policy beside the auth one; problem bodies for rejections under /api/v1.
        services.Configure<RateLimiterOptions>(o =>
        {
            o.AddPolicy(RateLimitPolicies.Content, ContentRateLimiting.Partition);
            o.OnRejected = ContentRateLimiting.OnRejectedAsync;
        });

        // 10.1: Brotli then gzip, fastest level; applied to /api/v1 only by UseContentApi.
        services.AddResponseCompression(o =>
        {
            o.EnableForHttps = true;
            o.Providers.Add<BrotliCompressionProvider>();
            o.Providers.Add<GzipCompressionProvider>();
            o.MimeTypes = ["application/json", ContentProblems.ContentType];
        });
        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

        // Query services (content-api.md 7.1), one per area, scoped like AppDbContext.
        services.AddScoped<WordListQueries>();
        services.AddScoped<Queries.VerseQueries>();

        return services;
    }

    /// <summary>
    /// Middleware for <c>/api/v1</c> only: unhandled exceptions become 500 <c>internal-error</c>, and responses are
    /// compressed. Call right after <c>UseForwardedHeaders</c>.
    /// </summary>
    public static IApplicationBuilder UseContentApi(this IApplicationBuilder app)
        => app.UseWhen(ContentApiPaths.IsContentPath, branch =>
        {
            branch.UseExceptionHandler(new ExceptionHandlerOptions
            {
                ExceptionHandler = context => ContentProblems.WriteAsync(context, ContentProblems.InternalError()),
            });
            branch.UseResponseCompression();
        });

    /// <summary>
    /// Any request under <c>/api/v1</c> that no endpoint serves: 404 <c>not-found</c> for a GET, 405
    /// <c>method-not-allowed</c> with <c>Allow: GET</c> for any other method (the content API is GET-only; without
    /// this, a POST to an existing path would land here too and wrongly say 404). Same policies as the content
    /// controllers, so CORS preflights for unknown paths are answered. Call after <c>MapControllers</c>.
    /// </summary>
    public static IEndpointConventionBuilder MapContentApiFallback(this IEndpointRouteBuilder endpoints)
        => endpoints
            .MapFallback(ContentApiPaths.Prefix + "/{**path}", context =>
            {
                if (HttpMethods.IsGet(context.Request.Method))
                {
                    return ContentProblems.WriteAsync(context, ContentProblems.NotFound(context.Request.Path.Value ?? ContentApiPaths.Prefix));
                }

                context.Response.Headers.Allow = "GET";
                return ContentProblems.WriteAsync(context, ContentProblems.MethodNotAllowed(context.Request.Method));
            })
            .RequireRateLimiting(RateLimitPolicies.Content)
            .RequireCors(CorsPolicies.PublicContent)
            .AllowAnonymous()
            .WithDisplayName("Content API fallback");
}

public static class ContentApiPaths
{
    public const string Prefix = "/api/v1";

    public static bool IsContentPath(HttpContext context) => context.Request.Path.StartsWithSegments(Prefix);
}
