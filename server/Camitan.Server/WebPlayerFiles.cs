using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Camitan.Server;

/// <summary>Serves the Unity web player: pre-compressed files need their real type and encoding, or the browser cannot load them.</summary>
public static class WebPlayerFiles
{
    public static void UseWebPlayer(this WebApplication app, string folder)
    {
        var files = new PhysicalFileProvider(folder);
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            ContentTypeProvider = new UnityContentTypes(),
            OnPrepareResponse = context =>
            {
                var headers = context.Context.Response.Headers;
                if (context.File.Name.EndsWith(".gz", StringComparison.Ordinal)) headers.ContentEncoding = "gzip";
                // File names in Build/ are content hashes; everything else must be revalidated to pick up a new release.
                headers.CacheControl = context.Context.Request.Path.StartsWithSegments("/Build")
                    ? "public, max-age=31536000, immutable"
                    : "no-cache";
                headers.XContentTypeOptions = "nosniff";
            }
        });
    }

    private sealed class UnityContentTypes : IContentTypeProvider
    {
        private readonly FileExtensionContentTypeProvider _known = new();

        public bool TryGetContentType(string subpath, out string contentType)
        {
            var name = subpath.EndsWith(".gz", StringComparison.Ordinal) ? subpath[..^3] : subpath;
            if (!_known.TryGetContentType(name, out contentType!)) contentType = "application/octet-stream";
            return true;
        }
    }
}
