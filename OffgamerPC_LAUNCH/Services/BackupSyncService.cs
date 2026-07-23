using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    public class BackupSyncService : IBackupSyncService
    {
        public const string DefaultClientId = "1087405232938-h34sqjqbspcl5cch2v7a6skp6b0g1mfs.apps.googleusercontent.com";

        private readonly LauncherSettingsService _settingsService;
        private readonly ILauncherLogService _logService;
        private readonly HttpClient _httpClient;

        public BackupSyncService(LauncherSettingsService settingsService, ILauncherLogService logService, HttpClient httpClient = null)
        {
            _settingsService = settingsService;
            _logService = logService;
            _httpClient = httpClient ?? new HttpClient();
        }

        public async Task SyncSteamVdfBackupAsync(string timestamp)
        {
            var settings = _settingsService.Load();
            if (!settings.BackupSyncEnabled)
            {
                return;
            }

            var tempDir = Path.Combine(LauncherPaths.CacheRoot, "TempBackups");
            Directory.CreateDirectory(tempDir);
            var zipPath = Path.Combine(tempDir, $"steam_vdf_{timestamp}.zip");

            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }

            var loginUsers = Path.Combine(LauncherPaths.SteamVdfBackupsRoot, $"loginusers_{timestamp}.vdf");
            var config = Path.Combine(LauncherPaths.SteamVdfBackupsRoot, $"config_{timestamp}.vdf");

            if (!File.Exists(loginUsers) && !File.Exists(config))
            {
                _logService.Log("backup-sync", $"No VDF backup files found for timestamp {timestamp}. Skipping sync.");
                return;
            }

            using (var zipStream = new FileStream(zipPath, FileMode.Create))
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
            {
                if (File.Exists(loginUsers))
                {
                    archive.CreateEntryFromFile(loginUsers, "loginusers.vdf");
                }
                if (File.Exists(config))
                {
                    archive.CreateEntryFromFile(config, "config.vdf");
                }
            }

            await SyncFileAsync(zipPath, $"steam_vdf_{timestamp}.zip", settings);
        }

        public async Task SyncGameUserDataAsync(string steamId, string appId)
        {
            var settings = _settingsService.Load();
            if (!settings.BackupSyncEnabled)
            {
                return;
            }

            var steamId32 = TryConvertToSteamId32(steamId);
            var sourceDir = Path.Combine(LauncherPaths.UserDataBackupsRoot, steamId32, appId, "latest");

            if (!Directory.Exists(sourceDir))
            {
                _logService.Log("backup-sync", $"Game Userdata directory {sourceDir} does not exist. Skipping sync.");
                return;
            }

            var tempDir = Path.Combine(LauncherPaths.CacheRoot, "TempBackups");
            Directory.CreateDirectory(tempDir);
            var zipPath = Path.Combine(tempDir, $"userdata_{steamId32}_{appId}.zip");

            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }

            ZipFile.CreateFromDirectory(sourceDir, zipPath, CompressionLevel.Optimal, includeBaseDirectory: false);

            await SyncFileAsync(zipPath, $"userdata_{steamId32}_{appId}.zip", settings);
        }

        public async Task<string> TestConnectionAsync()
        {
            var settings = _settingsService.Load();
            var fileName = "test_connection.txt";
            var tempDir = Path.Combine(LauncherPaths.CacheRoot, "TempBackups");
            Directory.CreateDirectory(tempDir);
            var filePath = Path.Combine(tempDir, fileName);
            await File.WriteAllTextAsync(filePath, "Connection test successful - " + DateTime.Now.ToString());

            try
            {
                if (settings.BackupSyncProvider == "local_nas")
                {
                    if (string.IsNullOrWhiteSpace(settings.BackupSyncLocalPath))
                    {
                        return "FAIL: Local path is not configured.";
                    }
                    var destPath = Path.Combine(settings.BackupSyncLocalPath, fileName);
                    Directory.CreateDirectory(settings.BackupSyncLocalPath);
                    File.Copy(filePath, destPath, overwrite: true);
                    return "SUCCESS: Successfully wrote test file to local/NAS path.";
                }
                else if (settings.BackupSyncProvider == "gdrive")
                {
                    var clientId = !string.IsNullOrEmpty(settings.BackupSyncClientId) ? settings.BackupSyncClientId : DefaultClientId;
                    var clientSecret = settings.BackupSyncClientSecret;

                    if (string.IsNullOrWhiteSpace(clientId) ||
                        string.IsNullOrWhiteSpace(clientSecret) ||
                        string.IsNullOrWhiteSpace(settings.BackupSyncRefreshToken))
                    {
                        return "FAIL: Google Drive credentials (Client ID, Client Secret, or Refresh Token) are missing.";
                    }

                    var token = await GetGDriveAccessTokenAsync(settings);
                    var folderId = await ResolveFolderIdAsync(token, settings.BackupSyncFolderId);

                    // Step 1: Metadata POST
                    var metadataRequest = new HttpRequestMessage(HttpMethod.Post, "https://www.googleapis.com/drive/v3/files");
                    metadataRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    var metadataBody = new JObject
                    {
                        ["name"] = fileName
                    };
                    if (!string.IsNullOrEmpty(folderId))
                    {
                        metadataBody["parents"] = new JArray { folderId };
                    }
                    metadataRequest.Content = new StringContent(metadataBody.ToString(), Encoding.UTF8, "application/json");
                    var metadataResponse = await _httpClient.SendAsync(metadataRequest);
                    metadataResponse.EnsureSuccessStatusCode();
                    var metadataJson = JObject.Parse(await metadataResponse.Content.ReadAsStringAsync());
                    var fileId = metadataJson["id"]?.ToString() ?? throw new Exception("Failed to retrieve file ID from metadata response.");

                    // Step 2: Content PATCH
                    var fileBytes = await File.ReadAllBytesAsync(filePath);
                    var contentRequest = new HttpRequestMessage(HttpMethod.Patch, $"https://www.googleapis.com/upload/drive/v3/files/{fileId}?uploadType=media");
                    contentRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    contentRequest.Content = new ByteArrayContent(fileBytes);
                    contentRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                    var contentResponse = await _httpClient.SendAsync(contentRequest);
                    contentResponse.EnsureSuccessStatusCode();

                    return "SUCCESS: Successfully wrote test file to Google Drive.";
                }
                else
                {
                    return $"FAIL: Unknown provider '{settings.BackupSyncProvider}'.";
                }
            }
            catch (Exception ex)
            {
                return $"FAIL: {ex.Message}";
            }
            finally
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
        }

        private async Task SyncFileAsync(string zipPath, string fileName, LauncherSettingsModel settings)
        {
            _logService.Log("backup-sync", $"Starting sync for {fileName} using provider {settings.BackupSyncProvider}");
            try
            {
                if (settings.BackupSyncProvider == "local_nas")
                {
                    if (string.IsNullOrWhiteSpace(settings.BackupSyncLocalPath))
                    {
                        throw new Exception("Local path is not configured.");
                    }
                    var destPath = Path.Combine(settings.BackupSyncLocalPath, fileName);
                    Directory.CreateDirectory(settings.BackupSyncLocalPath);
                    _logService.Log("backup-sync", $"Copying zip to local NAS destination: {destPath}");
                    File.Copy(zipPath, destPath, overwrite: true);
                    _logService.Log("backup-sync", $"Successfully copied {fileName} to local NAS.");
                }
                else if (settings.BackupSyncProvider == "gdrive")
                {
                    await UploadToGDriveAsync(zipPath, fileName, settings);
                }
            }
            catch (Exception ex)
            {
                _logService.Log("backup-sync", $"Failed to sync {fileName}: {ex.Message}");
                throw;
            }
            finally
            {
                if (File.Exists(zipPath))
                {
                    File.Delete(zipPath);
                }
            }
        }

        private async Task<string> GetGDriveAccessTokenAsync(LauncherSettingsModel settings)
        {
            var clientId = !string.IsNullOrEmpty(settings.BackupSyncClientId) ? settings.BackupSyncClientId : DefaultClientId;
            var clientSecret = settings.BackupSyncClientSecret;

            var values = new Dictionary<string, string>
            {
                { "client_id", clientId },
                { "client_secret", clientSecret },
                { "refresh_token", settings.BackupSyncRefreshToken },
                { "grant_type", "refresh_token" }
            };
            var content = new FormUrlEncodedContent(values);
            var response = await _httpClient.PostAsync("https://oauth2.googleapis.com/token", content);
            response.EnsureSuccessStatusCode();
            var jsonString = await response.Content.ReadAsStringAsync();
            var json = JObject.Parse(jsonString);
            return json["access_token"]?.ToString() ?? throw new Exception("Access token not found in Google OAuth response.");
        }

        private async Task<string> ResolveFolderIdAsync(string accessToken, string folderIdSetting)
        {
            if (!string.IsNullOrEmpty(folderIdSetting))
            {
                try
                {
                    var request = new HttpRequestMessage(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{folderIdSetting}");
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                    var response = await _httpClient.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        return folderIdSetting;
                    }
                }
                catch
                {
                    // Fallback to uploading to this ID directly
                }
                return folderIdSetting;
            }

            var query = Uri.EscapeDataString("name='OffgamerPC_Launcher_Backups' and mimeType='application/vnd.google-apps.folder' and trashed=false");
            var searchRequest = new HttpRequestMessage(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files?q={query}");
            searchRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            var searchResponse = await _httpClient.SendAsync(searchRequest);
            if (searchResponse.IsSuccessStatusCode)
            {
                var searchJson = JObject.Parse(await searchResponse.Content.ReadAsStringAsync());
                var files = searchJson["files"] as JArray;
                if (files != null && files.Count > 0)
                {
                    return files[0]["id"]?.ToString();
                }
            }

            var createRequest = new HttpRequestMessage(HttpMethod.Post, "https://www.googleapis.com/drive/v3/files");
            createRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            var body = new JObject
            {
                ["name"] = "OffgamerPC_Launcher_Backups",
                ["mimeType"] = "application/vnd.google-apps.folder"
            };
            createRequest.Content = new StringContent(body.ToString(), Encoding.UTF8, "application/json");
            var createResponse = await _httpClient.SendAsync(createRequest);
            createResponse.EnsureSuccessStatusCode();
            var createJson = JObject.Parse(await createResponse.Content.ReadAsStringAsync());
            return createJson["id"]?.ToString() ?? throw new Exception("Failed to retrieve new folder ID from Google Drive API.");
        }

        private async Task UploadToGDriveAsync(string zipPath, string fileName, LauncherSettingsModel settings)
        {
            var token = await GetGDriveAccessTokenAsync(settings);
            var folderId = await ResolveFolderIdAsync(token, settings.BackupSyncFolderId);

            // Step 1: Metadata POST
            var metadataRequest = new HttpRequestMessage(HttpMethod.Post, "https://www.googleapis.com/drive/v3/files");
            metadataRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var metadataBody = new JObject
            {
                ["name"] = fileName
            };
            if (!string.IsNullOrEmpty(folderId))
            {
                metadataBody["parents"] = new JArray { folderId };
            }
            metadataRequest.Content = new StringContent(metadataBody.ToString(), Encoding.UTF8, "application/json");
            var metadataResponse = await _httpClient.SendAsync(metadataRequest);
            metadataResponse.EnsureSuccessStatusCode();
            var metadataJson = JObject.Parse(await metadataResponse.Content.ReadAsStringAsync());
            var fileId = metadataJson["id"]?.ToString() ?? throw new Exception("Failed to retrieve file ID from metadata response.");

            // Step 2: Content PATCH
            var fileBytes = await File.ReadAllBytesAsync(zipPath);
            var contentRequest = new HttpRequestMessage(HttpMethod.Patch, $"https://www.googleapis.com/upload/drive/v3/files/{fileId}?uploadType=media");
            contentRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            contentRequest.Content = new ByteArrayContent(fileBytes);
            contentRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            var contentResponse = await _httpClient.SendAsync(contentRequest);
            contentResponse.EnsureSuccessStatusCode();

            _logService.Log("backup-sync", $"Successfully uploaded {fileName} to Google Drive (File ID: {fileId}).");
        }

        private string TryConvertToSteamId32(string steamId64)
        {
            const long SteamId64Offset = 76561197960265728;
            if (!long.TryParse(steamId64, out var parsedSteamId64) || parsedSteamId64 <= SteamId64Offset)
            {
                return steamId64;
            }
            return (parsedSteamId64 - SteamId64Offset).ToString();
        }

        public async Task<string> StartOAuthFlowAsync()
        {
            var settings = _settingsService.Load();
            var clientId = !string.IsNullOrEmpty(settings.BackupSyncClientId)
                ? settings.BackupSyncClientId
                : DefaultClientId;
            var clientSecret = settings.BackupSyncClientSecret;
            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            {
                return "FAIL: Configura tu Client ID y Client Secret de Google Drive en Ajustes avanzados antes de vincular la cuenta.";
            }

            using var listener = new System.Net.HttpListener();
            try
            {
                listener.Prefixes.Add("http://localhost:5005/");
                listener.Start();
            }
            catch (Exception ex)
            {
                _logService.Log("backup-sync", $"Failed to start local HttpListener on port 5005: {ex.Message}");
                return $"FAIL: No se pudo iniciar el escucha local en el puerto 5005. Asegúrate de que no esté en uso. Detalles: {ex.Message}";
            }

            try
            {
                var redirectUri = "http://localhost:5005/";
                
                var authorizationUrl = $"https://accounts.google.com/o/oauth2/v2/auth?client_id={Uri.EscapeDataString(clientId)}&redirect_uri={Uri.EscapeDataString(redirectUri)}&response_type=code&scope={Uri.EscapeDataString("https://www.googleapis.com/auth/drive.file")}";

                _logService.Log("backup-sync", $"Opening Google OAuth authorization URL: {authorizationUrl}");
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = authorizationUrl,
                    UseShellExecute = true
                });

                var context = await listener.GetContextAsync();
                var request = context.Request;
                var response = context.Response;

                var code = request.QueryString["code"];
                var error = request.QueryString["error"];

                string responseHtml;
                if (!string.IsNullOrEmpty(code))
                {
                    responseHtml = "<html><head><meta charset=\"utf-8\"><title>Launcher Auth</title><style>body{font-family:-apple-system,BlinkMacSystemFont,Segoe UI,Roboto,sans-serif;text-align:center;padding:50px;background:#1e1e1e;color:#fff;}h3{color:#4caf50;}</style></head><body><h3>¡Autenticación Completada con Éxito!</h3><p>La cuenta de Google Drive se ha vinculado al Launcher. Ya puedes cerrar esta ventana y regresar al programa.</p></body></html>";
                }
                else
                {
                    responseHtml = $"<html><head><meta charset=\"utf-8\"><title>Launcher Auth Error</title><style>body{{font-family:-apple-system,BlinkMacSystemFont,Segoe UI,Roboto,sans-serif;text-align:center;padding:50px;background:#1e1e1e;color:#fff;}}h3{{color:#f44336;}}</style></head><body><h3>Error de Autenticación</h3><p>Detalles: {error}</p></body></html>";
                }

                var buffer = System.Text.Encoding.UTF8.GetBytes(responseHtml);
                response.ContentLength64 = buffer.Length;
                response.ContentType = "text/html; charset=utf-8";
                using (var output = response.OutputStream)
                {
                    await output.WriteAsync(buffer, 0, buffer.Length);
                }

                if (string.IsNullOrEmpty(code))
                {
                    throw new Exception(error ?? "No code returned from authorization page.");
                }

                var tokenValues = new Dictionary<string, string>
                {
                    { "code", code },
                    { "client_id", clientId },
                    { "client_secret", clientSecret },
                    { "redirect_uri", redirectUri },
                    { "grant_type", "authorization_code" }
                };

                var tokenContent = new FormUrlEncodedContent(tokenValues);
                var tokenResponse = await _httpClient.PostAsync("https://oauth2.googleapis.com/token", tokenContent);
                tokenResponse.EnsureSuccessStatusCode();

                var tokenJson = JObject.Parse(await tokenResponse.Content.ReadAsStringAsync());
                var refreshToken = tokenJson["refresh_token"]?.ToString() ?? string.Empty;

                if (string.IsNullOrEmpty(refreshToken))
                {
                    throw new Exception("Google did not return a refresh token. If you previously linked this account, please go to your Google Account permissions and revoke 'OffgamerPC Launcher' access first, then try again.");
                }

                settings.BackupSyncRefreshToken = refreshToken;
                _settingsService.Save(settings);

                _logService.Log("backup-sync", "Google Drive linked successfully via OAuth loopback flow.");
                return "SUCCESS: Google Drive linked successfully.";
            }
            catch (Exception ex)
            {
                _logService.Log("backup-sync", $"OAuth flow failed: {ex.Message}");
                return $"FAIL: {ex.Message}";
            }
            finally
            {
                try { listener.Stop(); } catch {}
            }
        }
    }
}
