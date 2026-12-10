using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace IM.Api.Auth;

// Declares the JWT bearer scheme in the OpenAPI document, so Swagger UI can send the token from POST /api/auth/login.
public sealed class BearerSecurityTransformer : IOpenApiDocumentTransformer
{
    private const string Scheme = "Bearer";

    public Task TransformAsync( OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken )
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[Scheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "The token from POST /api/auth/login."
        };

        // Every endpoint but sign-in needs the token, so the requirement is set once for the whole document.
        document.Security ??= [];
        document.Security.Add( new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference( Scheme, document )] = [] } );
        return Task.CompletedTask;
    }
}
