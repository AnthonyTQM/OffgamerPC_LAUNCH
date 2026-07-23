using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Gameloop.Vdf;
using Gameloop.Vdf.Linq;
using Newtonsoft.Json;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Resuelve heuristica y manualmente a que cuenta de Steam pertenece cada juego instalado.
    /// </summary>
    public class SteamGameAccountResolverService : IGameAccountResolverService
    {
        private const long SteamId64Offset = 76561197960265728;
        private readonly ISteamLoginUsersStore _loginUsersStore;
        private readonly object _sync = new();

        private readonly string _storePath;
        private Dictionary<string, string> _manualAssociations;
        private string _cachedSteamPath = string.Empty;
        private bool _cacheLoaded;
        private Dictionary<string, KnownAccountInfo> _knownAccounts = new(StringComparer.Ordinal);
        private List<UserLocalConfigIndex> _userLocalConfigIndexes = new();
        private Dictionary<string, string> _sharedInstallOwners = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Conserva datos minimos de una cuenta conocida para desempatar resoluciones posteriores.
        /// </summary>
        private sealed class KnownAccountInfo
        {
            /// <summary>
            /// Obtiene el SteamID de la cuenta registrada.
            /// </summary>
            public string SteamId { get; init; } = string.Empty;

            /// <summary>
            /// Obtiene la marca temporal mas reciente asociada a esa cuenta.
            /// </summary>
            public long Timestamp { get; init; }
        }

        /// <summary>
        /// Agrupa las senales de uso que un usuario deja para una app dentro de userdata y localconfig.
        /// </summary>
        private sealed class AppUsageInfo
        {
            /// <summary>
            /// Obtiene o establece la ultima fecha de juego registrada por Steam.
            /// </summary>
            public long LastPlayed { get; set; }

            /// <summary>
            /// Obtiene o establece el tiempo de juego acumulado conocido.
            /// </summary>
            public long Playtime { get; set; }

            /// <summary>
            /// Indica si existe evidencia de ticket o datos de autenticacion para la app.
            /// </summary>
            public bool HasAppTicket { get; set; }

            /// <summary>
            /// Indica si la app aparece en la configuracion local del usuario.
            /// </summary>
            public bool HasUserAppConfig { get; set; }

            /// <summary>
            /// Indica si se detectaron caches remotas relacionadas con la app.
            /// </summary>
            public bool HasRemoteCache { get; set; }
        }

        /// <summary>
        /// Indexa la informacion de un <c>localconfig.vdf</c> por usuario para consultas repetidas.
        /// </summary>
        private sealed class UserLocalConfigIndex
        {
            /// <summary>
            /// Obtiene el SteamID al que pertenece el indice.
            /// </summary>
            public string SteamId { get; init; } = string.Empty;

            /// <summary>
            /// Obtiene el mapa de aplicaciones detectadas y sus senales de uso.
            /// </summary>
            public Dictionary<string, AppUsageInfo> Apps { get; init; } = new(StringComparer.Ordinal);
        }

        /// <summary>
        /// Representa una cuenta candidata durante el proceso heuristico de asociacion juego-cuenta.
        /// </summary>
        private sealed class ResolutionCandidate
        {
            /// <summary>
            /// Obtiene el SteamID del candidato.
            /// </summary>
            public string SteamId { get; init; } = string.Empty;

            /// <summary>
            /// Obtiene la puntuacion total acumulada por las senales detectadas.
            /// </summary>
            public int SignalScore { get; init; }

            /// <summary>
            /// Obtiene la ultima fecha de juego observada para el candidato.
            /// </summary>
            public long LastPlayed { get; init; }

            /// <summary>
            /// Obtiene el tiempo de juego observado para el candidato.
            /// </summary>
            public long Playtime { get; init; }

            /// <summary>
            /// Obtiene la marca temporal base de la cuenta conocida, si existe.
            /// </summary>
            public long AccountTimestamp { get; init; }

            /// <summary>
            /// Indica si el candidato presenta actividad jugable suficiente para priorizarlo.
            /// </summary>
            public bool HasActivity => LastPlayed > 0 || Playtime > 0;
        }

        /// <summary>
        /// Inicializa el resolver y carga el store persistido de asociaciones manuales.
        /// </summary>
        /// <param name="loginUsersStore">Store que expone las cuentas conocidas en <c>loginusers.vdf</c>.</param>
        private readonly ILauncherLogService _logger;

        public SteamGameAccountResolverService(ISteamLoginUsersStore loginUsersStore, ILauncherLogService logger)
        {
            _loginUsersStore = loginUsersStore;
            _logger = logger;
            LauncherPaths.EnsureDirectories();
            _storePath = Path.Combine(LauncherPaths.StateRoot, "associations.json");
            _manualAssociations = new Dictionary<string, string>();
            MigrateLegacyAssociationStore();
            LoadManualAssociations();
        }

        private void MigrateLegacyAssociationStore()
        {
            try
            {
                if (File.Exists(_storePath))
                {
                    return;
                }

                var legacyPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "associations.json");
                if (File.Exists(legacyPath))
                {
                    File.Copy(legacyPath, _storePath, overwrite: false);
                }
            }
            catch (Exception ex)
            {
                _logger.Log("game-resolver", $"Error: {ex.Message}");
            }
        }

        private void LoadManualAssociations()
        {
            try
            {
                if (File.Exists(_storePath))
                {
                    string json = File.ReadAllText(_storePath);
                    var dict = JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
                    if (dict != null)
                    {
                        _manualAssociations = dict;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Log("game-resolver", $"Error: {ex.Message}");
            }
        }

        private void Save()
        {
            try
            {
                string json = JsonConvert.SerializeObject(_manualAssociations, Formatting.Indented);
                File.WriteAllText(_storePath, json);
            }
            catch (Exception ex)
            {
                _logger.Log("game-resolver", $"Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Recarga todos los indices heuristicos para una instalacion de Steam concreta.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam o <see langword="null"/> para invalidar el contexto.</param>
        public void RefreshCache(string? steamPath)
        {
            lock (_sync)
            {
                _cachedSteamPath = steamPath ?? string.Empty;
                _knownAccounts = LoadKnownAccounts(_cachedSteamPath);
                _userLocalConfigIndexes = LoadUserLocalConfigIndexes(_cachedSteamPath, _knownAccounts);
                _sharedInstallOwners = LoadSharedInstallOwners(_cachedSteamPath);
                _cacheLoaded = true;
            }
        }

        /// <summary>
        /// Guarda una asociacion manual que debe imponerse sobre cualquier heuristica automatica.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="steamId">SteamId seleccionado manualmente.</param>
        public void SaveManualAssociation(string appId, string steamId)
        {
            lock (_sync)
            {
                _manualAssociations[appId] = steamId;
                Save();
            }
        }

        /// <summary>
        /// Elimina una asociacion manual puntual.
        /// </summary>
        /// <param name="appId">AppId cuya asociacion debe borrarse.</param>
        public void ClearManualAssociation(string appId)
        {
            lock (_sync)
            {
                if (_manualAssociations.ContainsKey(appId))
                {
                    _manualAssociations.Remove(appId);
                    Save();
                }
            }
        }

        /// <summary>
        /// Elimina todas las asociaciones manuales que apunten a la cuenta indicada.
        /// </summary>
        /// <param name="steamId">SteamId a desvincular manualmente.</param>
        /// <returns>Cantidad de asociaciones eliminadas.</returns>
        public int ClearManualAssociationsForSteamId(string steamId)
        {
            if (string.IsNullOrWhiteSpace(steamId))
            {
                return 0;
            }

            lock (_sync)
            {
                var keysToRemove = _manualAssociations
                    .Where(entry => string.Equals(entry.Value, steamId, StringComparison.Ordinal))
                    .Select(entry => entry.Key)
                    .ToList();

                foreach (var key in keysToRemove)
                {
                    _manualAssociations.Remove(key);
                }

                if (keysToRemove.Count > 0)
                {
                    Save();
                }

                return keysToRemove.Count;
            }
        }

        /// <summary>
        /// Intenta determinar la cuenta propietaria de un juego usando pistas manuales, manifiestos y userdata local.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="manifestText">Texto crudo del manifiesto <c>appmanifest_*.acf</c>.</param>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <returns>Tupla con SteamId resuelto y nivel de confianza legible.</returns>
        public (string steamId, string confidence) ResolveAccount(string appId, string manifestText, string steamPath)
        {
            lock (_sync)
            {
                if (_manualAssociations.TryGetValue(appId, out var manualSteamId))
                {
                    return (manualSteamId, "Manual");
                }

                EnsureCache(steamPath);

                // LastOwner es la pista mas fuerte porque Steam la escribe dentro del manifest del juego cuando
                // conoce con certeza que cuenta realizo la ultima instalacion o actualizacion relevante.
                var lastOwner = TryGetLastOwner(manifestText);
                if (IsActionableOwner(lastOwner))
                {
                    return (lastOwner, "Confirmed");
                }

                // Algunos juegos compartidos o reinstalados pierden LastOwner util, asi que se reutiliza un indice
                // por installdir cuando el mismo directorio apunta consistentemente a una sola cuenta conocida.
                var installDir = TryGetInstallDir(manifestText);
                if (!string.IsNullOrWhiteSpace(installDir) &&
                    _sharedInstallOwners.TryGetValue(installDir, out var sharedInstallOwner))
                {
                    return (sharedInstallOwner, "Linked");
                }

                // Como fallback final se pondera la actividad encontrada en userdata/localconfig/remotecache.
                var candidates = GetCandidates(appId)
                    .Where(HasMeaningfulUsage)
                    .ToList();
                if (candidates.Count == 1)
                {
                    return (candidates[0].SteamId, "Inferred");
                }

                var bestCandidate = SelectBestCandidate(candidates);
                if (bestCandidate != null)
                {
                    return (bestCandidate.SteamId, "Inferred");
                }

                if (_knownAccounts.Count == 0 && IsValidSteamId(lastOwner))
                {
                    return (lastOwner, "Confirmed");
                }

                return ("", "Unknown");
            }
        }

        private void EnsureCache(string? steamPath)
        {
            if (!_cacheLoaded || !string.Equals(_cachedSteamPath, steamPath ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            {
                RefreshCache(steamPath);
            }
        }

        private Dictionary<string, KnownAccountInfo> LoadKnownAccounts(string steamPath)
        {
            var accounts = new Dictionary<string, KnownAccountInfo>(StringComparer.Ordinal);
            foreach (var account in _loginUsersStore.GetUsers(steamPath))
            {
                if (!IsValidSteamId(account.SteamId))
                {
                    continue;
                }

                accounts[account.SteamId] = new KnownAccountInfo
                {
                    SteamId = account.SteamId,
                    Timestamp = ParseLong(account.Timestamp)
                };
            }

            return accounts;
        }

        private List<UserLocalConfigIndex> LoadUserLocalConfigIndexes(string steamPath, IReadOnlyDictionary<string, KnownAccountInfo> knownAccounts)
        {
            var indexes = new List<UserLocalConfigIndex>();
            if (string.IsNullOrWhiteSpace(steamPath))
            {
                return indexes;
            }

            var userdataPath = Path.Combine(steamPath, "userdata");
            if (!Directory.Exists(userdataPath))
            {
                return indexes;
            }

            foreach (var dir in Directory.GetDirectories(userdataPath))
            {
                try
                {
                    // userdata usa SteamID32 como nombre de carpeta, asi que primero se reconstruye el SteamID64
                    // para poder cruzarlo con loginusers.vdf y con las asociaciones visibles en la UI.
                    var accountId = new DirectoryInfo(dir).Name;
                    var steamId = ToSteamId64(accountId);
                    if (string.IsNullOrEmpty(steamId))
                    {
                        continue;
                    }

                    if (knownAccounts.Count > 0 && !knownAccounts.ContainsKey(steamId))
                    {
                        continue;
                    }

                    var localConfigPath = Path.Combine(dir, "config", "localconfig.vdf");
                    if (!File.Exists(localConfigPath))
                    {
                        continue;
                    }

                    var apps = LoadAppUsageFromLocalConfig(localConfigPath, dir);
                    if (apps.Count == 0)
                    {
                        continue;
                    }

                    indexes.Add(new UserLocalConfigIndex
                    {
                        SteamId = steamId,
                        Apps = apps
                    });
                }
                catch (Exception ex)
                {
                    _logger.Log("game-resolver", $"Error: {ex.Message}");
                }
            }

            return indexes;
        }

        private Dictionary<string, string> LoadSharedInstallOwners(string steamPath)
        {
            var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var ambiguousInstallDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var libraryPath in GetLibraryPaths(steamPath))
            {
                var steamAppsPath = Path.Combine(libraryPath, "steamapps");
                if (!Directory.Exists(steamAppsPath))
                {
                    continue;
                }

                foreach (var manifestPath in Directory.GetFiles(steamAppsPath, "appmanifest_*.acf"))
                {
                    try
                    {
                        var vdf = VdfConvert.Deserialize(File.ReadAllText(manifestPath));
                        if (vdf.Value is not VObject appState)
                        {
                            continue;
                        }

                        var installDir = GetVdfValue(appState, "installdir", "InstallDir").Trim();
                        var lastOwner = GetVdfValue(appState, "LastOwner", "lastowner").Trim();
                        if (string.IsNullOrWhiteSpace(installDir) || !IsActionableOwner(lastOwner))
                        {
                            continue;
                        }

                        if (ambiguousInstallDirs.Contains(installDir))
                        {
                            continue;
                        }

                        if (owners.TryGetValue(installDir, out var existingOwner) &&
                            !string.Equals(existingOwner, lastOwner, StringComparison.Ordinal))
                        {
                            // Si el mismo installdir aparece asociado a distintos dueños se invalida la pista
                            // para evitar asignaciones silenciosas incorrectas.
                            owners.Remove(installDir);
                            ambiguousInstallDirs.Add(installDir);
                            continue;
                        }

                        owners[installDir] = lastOwner;
                    }
                    catch (Exception ex)
                    {
                        _logger.Log("game-resolver", $"Error: {ex.Message}");
                    }
                }
            }

            return owners;
        }

        private IEnumerable<string> GetLibraryPaths(string steamPath)
        {
            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(steamPath))
            {
                return libraries;
            }

            libraries.Add(steamPath);

            var libraryFoldersPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(libraryFoldersPath))
            {
                return libraries;
            }

            try
            {
                var vdf = VdfConvert.Deserialize(File.ReadAllText(libraryFoldersPath));
                var root = vdf.Value as VObject;
                var libraryFolders = GetNestedObject(root, "libraryfolders") ?? root;
                if (libraryFolders == null)
                {
                    return libraries;
                }

                foreach (var child in libraryFolders.Children().OfType<VProperty>())
                {
                    if (child.Value is not VObject folderObject)
                    {
                        continue;
                    }

                    var path = GetVdfValue(folderObject, "path").Trim();
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        libraries.Add(path);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Log("game-resolver", $"Error: {ex.Message}");
            }

            return libraries;
        }

        private Dictionary<string, AppUsageInfo> LoadAppUsageFromLocalConfig(string localConfigPath, string userDirectoryPath)
        {
            var apps = new Dictionary<string, AppUsageInfo>(StringComparer.Ordinal);

            try
            {
                var path = new List<string>();
                string? pendingSection = null;

                foreach (var rawLine in File.ReadLines(localConfigPath))
                {
                    var line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line))
                    {
                        continue;
                    }

                    if (line == "{")
                    {
                        if (!string.IsNullOrEmpty(pendingSection))
                        {
                            path.Add(pendingSection);
                            pendingSection = null;
                        }

                        continue;
                    }

                    if (line == "}")
                    {
                        if (path.Count > 0)
                        {
                            path.RemoveAt(path.Count - 1);
                        }

                        continue;
                    }

                    if (TryParseKeyOnly(line, out var sectionKey))
                    {
                        pendingSection = sectionKey;
                        continue;
                    }

                    if (!TryParseKeyValue(line, out var key, out var value))
                    {
                        continue;
                    }

                    // Cuando el path apunta a UserLocalConfigStore/Software/Valve/Steam/Apps/<appid>,
                    // los pares LastPlayed y Playtime sirven como la mejor señal de uso reciente.
                    if (TryGetSteamAppId(path, out var steamAppId))
                    {
                        var usage = GetOrCreateAppUsage(apps, steamAppId);
                        if (string.Equals(key, "LastPlayed", StringComparison.OrdinalIgnoreCase))
                        {
                            usage.LastPlayed = ParseLong(value);
                        }
                        else if (string.Equals(key, "Playtime", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(key, "PlaytimeDisconnected", StringComparison.OrdinalIgnoreCase))
                        {
                            usage.Playtime += ParseLong(value);
                        }

                        continue;
                    }

                    if (PathEndsWith(path, "apptickets"))
                    {
                        // Un ticket por app suele indicar que esa cuenta autentico o preparo el juego al menos una vez.
                        GetOrCreateAppUsage(apps, key).HasAppTicket = true;
                        continue;
                    }

                    if (PathEndsWith(path, "UserAppConfig"))
                    {
                        // UserAppConfig aparece cuando la cuenta ya persistio preferencias especificas del juego.
                        GetOrCreateAppUsage(apps, key).HasUserAppConfig = true;
                    }
                }

                foreach (var app in apps)
                {
                    var remoteCachePath = Path.Combine(userDirectoryPath, app.Key, "remotecache.vdf");
                    app.Value.HasRemoteCache = File.Exists(remoteCachePath);
                }
            }
            catch (Exception ex)
            {
                _logger.Log("game-resolver", $"Error: {ex.Message}");
            }

            return apps;
        }

        private List<ResolutionCandidate> GetCandidates(string appId)
        {
            var candidates = new List<ResolutionCandidate>();
            foreach (var index in _userLocalConfigIndexes)
            {
                if (!index.Apps.TryGetValue(appId, out var appUsage))
                {
                    continue;
                }

                _knownAccounts.TryGetValue(index.SteamId, out var accountInfo);
                candidates.Add(new ResolutionCandidate
                {
                    SteamId = index.SteamId,
                    SignalScore = GetSignalScore(appUsage),
                    LastPlayed = appUsage.LastPlayed,
                    Playtime = appUsage.Playtime,
                    AccountTimestamp = accountInfo?.Timestamp ?? 0
                });
            }

            return candidates;
        }

        private ResolutionCandidate? SelectBestCandidate(IReadOnlyList<ResolutionCandidate> candidates)
        {
            if (candidates.Count < 2)
            {
                return candidates.Count == 1 ? candidates[0] : null;
            }

            // Se prioriza actividad real por encima de meras señales estructurales, y solo se elige automaticamente
            // si la mejor opcion supera de forma clara a la segunda para evitar asociaciones silenciosas dudosas.
            var ordered = candidates
                .OrderByDescending(candidate => candidate.HasActivity)
                .ThenByDescending(candidate => candidate.LastPlayed)
                .ThenByDescending(candidate => candidate.Playtime)
                .ThenByDescending(candidate => candidate.SignalScore)
                .ThenByDescending(candidate => candidate.AccountTimestamp)
                .ToList();

            var best = ordered[0];
            var second = ordered[1];

            if (best.HasActivity != second.HasActivity)
            {
                return best;
            }

            if (best.LastPlayed > second.LastPlayed)
            {
                return best;
            }

            if (best.LastPlayed == second.LastPlayed && best.Playtime > second.Playtime)
            {
                return best;
            }

            if (best.LastPlayed == second.LastPlayed &&
                best.Playtime == second.Playtime &&
                best.SignalScore > second.SignalScore)
            {
                return best;
            }

            return null;
        }

        private string TryGetLastOwner(string manifestText)
        {
            try
            {
                var vdf = VdfConvert.Deserialize(manifestText);
                if (vdf.Value is not VObject appState)
                {
                    return string.Empty;
                }

                return GetVdfValue(appState, "LastOwner", "lastowner").Trim();
            }
            catch
            {
                return string.Empty;
            }
        }

        private bool IsActionableOwner(string steamId)
        {
            if (!IsValidSteamId(steamId))
            {
                return false;
            }

            return _knownAccounts.Count == 0 || _knownAccounts.ContainsKey(steamId);
        }

        private static bool HasMeaningfulUsage(ResolutionCandidate candidate)
        {
            return candidate.SignalScore > 0 ||
                   candidate.LastPlayed > 0 ||
                   candidate.Playtime > 0;
        }

        private string TryGetInstallDir(string manifestText)
        {
            try
            {
                var vdf = VdfConvert.Deserialize(manifestText);
                if (vdf.Value is not VObject appState)
                {
                    return string.Empty;
                }

                return GetVdfValue(appState, "installdir", "InstallDir").Trim();
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool IsValidSteamId(string steamId)
        {
            return !string.IsNullOrWhiteSpace(steamId) &&
                   steamId != "0" &&
                   steamId.Length > 10 &&
                   long.TryParse(steamId, out _);
        }

        private static string ToSteamId64(string accountId)
        {
            if (!long.TryParse(accountId, out var parsedAccountId) || parsedAccountId <= 0)
            {
                return string.Empty;
            }

            return (parsedAccountId + SteamId64Offset).ToString();
        }

        private static long ParseLong(string value)
        {
            return long.TryParse(value, out var parsed) ? parsed : 0;
        }

        private static AppUsageInfo GetOrCreateAppUsage(IDictionary<string, AppUsageInfo> apps, string appId)
        {
            if (!apps.TryGetValue(appId, out var usage))
            {
                usage = new AppUsageInfo();
                apps[appId] = usage;
            }

            return usage;
        }

        private static int GetSignalScore(AppUsageInfo appUsage)
        {
            var score = 0;
            if (appUsage.HasAppTicket)
            {
                // AppTickets suele ser la pista mas fuerte porque implica autenticacion/licencia concreta para la app.
                score += 4;
            }

            if (appUsage.HasUserAppConfig)
            {
                // UserAppConfig anade evidencia de uso local persistido por esa cuenta.
                score += 2;
            }

            if (appUsage.HasRemoteCache)
            {
                // remotecache.vdf es una pista mas debil pero ayuda a desempatar instalaciones compartidas.
                score += 1;
            }

            return score;
        }

        private static bool TryParseKeyOnly(string line, out string key)
        {
            key = string.Empty;
            if (line.Length >= 2 && line[0] == '"' && line[^1] == '"' && line.Count(character => character == '"') == 2)
            {
                key = line[1..^1];
                return true;
            }

            return false;
        }

        private static bool TryParseKeyValue(string line, out string key, out string value)
        {
            key = string.Empty;
            value = string.Empty;

            if (line.Length < 5 || line[0] != '"')
            {
                return false;
            }

            var secondQuote = line.IndexOf('"', 1);
            if (secondQuote <= 1)
            {
                return false;
            }

            var valueStart = line.IndexOf('"', secondQuote + 1);
            var valueEnd = line.LastIndexOf('"');
            if (valueStart <= secondQuote || valueEnd <= valueStart)
            {
                return false;
            }

            key = line[1..secondQuote];
            value = line[(valueStart + 1)..valueEnd];
            return true;
        }

        private static bool TryGetSteamAppId(IReadOnlyList<string> path, out string appId)
        {
            appId = string.Empty;
            if (path.Count < 6)
            {
                return false;
            }

            if (!string.Equals(path[0], "UserLocalConfigStore", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(path[1], "Software", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(path[2], "Valve", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(path[3], "Steam", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(path[4], "Apps", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            appId = path[5];
            return !string.IsNullOrWhiteSpace(appId);
        }

        private static bool PathEndsWith(IReadOnlyList<string> path, string segment)
        {
            return path.Count > 0 && string.Equals(path[^1], segment, StringComparison.OrdinalIgnoreCase);
        }

        private static VObject? GetNestedObject(VObject? root, params string[] path)
        {
            var current = root;
            foreach (var segment in path)
            {
                if (current == null)
                {
                    return null;
                }

                current = current.Children()
                    .OfType<VProperty>()
                    .FirstOrDefault(child => string.Equals(child.Key, segment, StringComparison.OrdinalIgnoreCase))
                    ?.Value as VObject;
            }

            return current;
        }

        private static string GetVdfValue(VObject obj, params string[] possibleKeys)
        {
            foreach (var key in possibleKeys)
            {
                var prop = obj.Children().OfType<VProperty>().FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
                if (prop != null && prop.Value is VValue vval && vval.Value != null)
                {
                    return vval.ToString() ?? string.Empty;
                }
            }

            return string.Empty;
        }
    }
}


