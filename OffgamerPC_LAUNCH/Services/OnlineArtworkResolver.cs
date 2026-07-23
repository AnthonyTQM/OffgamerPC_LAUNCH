using System;
using System.Net.Http;
using System.Threading;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Descarga portadas remotas cuando no existen assets locales suficientes.
    /// </summary>
    public class OnlineArtworkResolver : IOnlineArtworkResolver
    {
        private static readonly HttpClient HttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(4)
        };

        private readonly IArtworkCacheService _artworkCacheService;
        private readonly object _connectivitySync = new();
        private DateTime _lastConnectivityCheckUtc = DateTime.MinValue;
        private bool _lastConnectivityState;

        /// <summary>
        /// Inicializa el resolver con acceso al cache local de artwork.
        /// </summary>
        /// <param name="artworkCacheService">Cache donde se persistiran las descargas exitosas.</param>
        public OnlineArtworkResolver(IArtworkCacheService artworkCacheService)
        {
            _artworkCacheService = artworkCacheService;
        }

        /// <summary>
        /// Intenta descargar una portada remota para el AppId indicado.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="log">Callback para trazas operativas.</param>
        /// <returns>Ruta local de la portada descargada o cadena vacia.</returns>
        public string DownloadCover(string appId, Action<string> log)
        {
            if (string.IsNullOrWhiteSpace(appId) || !HasConnectivity(log))
            {
                return string.Empty;
            }

            foreach (var candidateUrl in BuildCandidateUrls(appId))
            {
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, candidateUrl);
                    using var response = HttpClient.Send(request);
                    if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType?.StartsWith("image", StringComparison.OrdinalIgnoreCase) != true)
                    {
                        continue;
                    }

                    var content = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                    var extension = GetExtension(candidateUrl, response.Content.Headers.ContentType?.MediaType);
                    var cachedPath = _artworkCacheService.StoreCoverFromBytes(appId, content, extension);
                    log($"Artwork descargado desde Steam CDN: {candidateUrl}");
                    return cachedPath;
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                }
            }

            return string.Empty;
        }

        private bool HasConnectivity(Action<string> log)
        {
            lock (_connectivitySync)
            {
                if (DateTime.UtcNow - _lastConnectivityCheckUtc < TimeSpan.FromMinutes(5))
                {
                    return _lastConnectivityState;
                }

                _lastConnectivityCheckUtc = DateTime.UtcNow;
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    using var request = new HttpRequestMessage(HttpMethod.Head, "https://steamcdn-a.akamaihd.net/steam/apps/10/header.jpg");
                    using var response = HttpClient.Send(request, cts.Token);
                    _lastConnectivityState = response.IsSuccessStatusCode;
                }
                catch
                {
                    _lastConnectivityState = false;
                }

                if (!_lastConnectivityState)
                {
                    log("Sin conectividad utilizable para descarga de carátulas. Se omite resolución online.");
                }

                return _lastConnectivityState;
            }
        }

        private static string[] BuildCandidateUrls(string appId)
        {
            return
            [
                $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/library_header.jpg",
                $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/header.jpg",
                $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/capsule_616x353.jpg",
                $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/library_hero.jpg",
                $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/library_600x900_2x.jpg",
                $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/library_600x900.jpg",
                $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/library_600x900_2x.png",
                $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/library_600x900.png",
                $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/library_header.jpg",
                $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/header.jpg",
                $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/capsule_616x353.jpg",
                $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/library_600x900_2x.jpg",
                $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/library_600x900.jpg"
            ];
        }

        private static string GetExtension(string url, string? mediaType)
        {
            if (!string.IsNullOrWhiteSpace(mediaType))
            {
                if (mediaType.Contains("png", StringComparison.OrdinalIgnoreCase))
                {
                    return ".png";
                }

                if (mediaType.Contains("webp", StringComparison.OrdinalIgnoreCase))
                {
                    return ".webp";
                }
            }

            return url.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? ".png" : ".jpg";
        }
    }
}
