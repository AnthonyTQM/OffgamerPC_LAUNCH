using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Gameloop.Vdf;
using Gameloop.Vdf.Linq;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Implementa la lectura y escritura segura de <c>loginusers.vdf</c> para preparar cambios de cuenta locales.
    /// </summary>
    public class SteamLoginUsersStore : ISteamLoginUsersStore
    {
        private static readonly UTF8Encoding Utf8NoBom = new(false);
        private readonly ISteamVdfBackupService _vdfBackupService;

        public SteamLoginUsersStore() : this(new SteamVdfBackupService())
        {
        }

        public SteamLoginUsersStore(ISteamVdfBackupService vdfBackupService)
        {
            _vdfBackupService = vdfBackupService;
        }

        /// <summary>
        /// Lee todas las cuentas disponibles desde el archivo principal o desde su respaldo si el principal no puede parsearse.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="log">Callback opcional para diagnosticos del parseo.</param>
        /// <returns>Lista ordenada de usuarios encontrados.</returns>
        public async Task<IReadOnlyList<SteamLoginUserEntry>> GetUsersAsync(string steamPath, Action<string>? log = null)
        {
            return await Task.Run(() => GetUsers(steamPath, log));
        }

        public IReadOnlyList<SteamLoginUserEntry> GetUsers(string steamPath, Action<string>? log = null)
        {
            if (!TryLoadDocument(steamPath, log, out var document, out _))
            {
                return Array.Empty<SteamLoginUserEntry>();
            }

            var users = document.Value.Children()
                .OfType<VProperty>()
                .Where(child => child.Value is VObject)
                .Select(CreateEntry)
                .Where(entry => !string.IsNullOrWhiteSpace(entry.SteamId))
                .OrderByDescending(entry => ParseLong(entry.Timestamp))
                .ToList();

            return users;
        }

        /// <summary>
        /// Busca una sola cuenta dentro del store ya normalizado.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId a localizar.</param>
        /// <param name="log">Callback opcional para diagnosticos del parseo.</param>
        /// <returns>Cuenta encontrada o <see langword="null"/> si no existe.</returns>
        public async Task<SteamLoginUserEntry?> GetUserAsync(string steamPath, string steamId, Action<string>? log = null)
        {
            return await Task.Run(() => GetUser(steamPath, steamId, log));
        }

        public SteamLoginUserEntry? GetUser(string steamPath, string steamId, Action<string>? log = null)
        {
            return GetUsers(steamPath, log)
                .FirstOrDefault(entry => string.Equals(entry.SteamId, steamId?.Trim(), StringComparison.Ordinal));
        }

        /// <summary>
        /// Reescribe los flags de la cuenta objetivo para que Steam la trate como la siguiente candidata al inicio.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId de la cuenta objetivo.</param>
        /// <param name="offline"><see langword="true"/> para dejarla marcada en modo sin conexion.</param>
        /// <param name="log">Callback obligatorio para trazas operativas.</param>
        /// <param name="updatedUser">Devuelve la cuenta reconstruida con el nuevo estado.</param>
        /// <returns><see langword="true"/> si el archivo pudo actualizarse y guardarse.</returns>
        public bool TryPrepareUserForSwitch(string steamPath, string steamId, bool offline, Action<string> log, out SteamLoginUserEntry? updatedUser)
        {
            updatedUser = null;

            if (!TryLoadDocument(steamPath, log, out var document, out _))
            {
                return false;
            }

            bool targetFound = false;

            foreach (var child in document.Value.Children().OfType<VProperty>())
            {
                if (child.Value is not VObject obj)
                {
                    continue;
                }

                if (string.Equals(child.Key?.Trim(), steamId, StringComparison.Ordinal))
                {
                    // Estas claves son las que Steam consulta para decidir que cuenta mostrar como reciente,
                    // si puede usar credenciales recordadas y si debe intentar entrar directo en offline.
                    SetVdfValue(obj, "MostRecent", "1");
                    SetVdfValue(obj, "RememberPassword", "1");
                    SetVdfValue(obj, "WantsOfflineMode", offline ? "1" : "0");
                    SetVdfValue(obj, "SkipOfflineModeWarning", offline ? "1" : "0");
                    SetVdfValue(obj, "AllowAutoLogin", "1");

                    updatedUser = CreateEntry(child);
                    targetFound = true;
                }
                else
                {
                    // Neutralizamos las banderas de autologin/modo de las demás cuentas para evitar conflictos
                    // que invaliden la sesión guardada del usuario. Conservamos RememberPassword para no borrar
                    // las credenciales de dichas cuentas.
                    SetVdfValue(obj, "MostRecent", "0");
                    SetVdfValue(obj, "AllowAutoLogin", "0");
                    SetVdfValue(obj, "WantsOfflineMode", "0");
                    SetVdfValue(obj, "SkipOfflineModeWarning", "0");
                }
            }

            if (!targetFound)
            {
                log($"SteamID {steamId} was not found in loginusers.vdf.");
                return false;
            }

            return TryWriteDocument(steamPath, document, log);
        }

        /// <summary>
        /// Deja loginusers.vdf sin una cuenta candidata a autologin para que Steam abra el selector/login manual.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="log">Callback obligatorio para trazas operativas.</param>
        /// <returns><see langword="true"/> si el archivo pudo actualizarse.</returns>
        public bool TryPrepareForManualLogin(string steamPath, Action<string> log)
        {
            if (!TryLoadDocument(steamPath, log, out var document, out _))
            {
                return false;
            }

            var changedCount = 0;
            foreach (var child in document.Value.Children().OfType<VProperty>())
            {
                if (child.Value is not VObject obj)
                {
                    continue;
                }

                SetVdfValue(obj, "MostRecent", "0");
                SetVdfValue(obj, "WantsOfflineMode", "0");
                SetVdfValue(obj, "SkipOfflineModeWarning", "0");
                SetVdfValue(obj, "AllowAutoLogin", "0");
                // RememberPassword se conserva para no borrar las sesiones recordadas al abrir el login manual.
                changedCount++;
            }

            if (changedCount == 0)
            {
                log("loginusers.vdf did not contain user entries to neutralize for manual login.");
                return true;
            }

            if (!TryWriteDocument(steamPath, document, log))
            {
                return false;
            }

            log($"loginusers.vdf prepared for manual login; {changedCount} account entries had autologin flags cleared.");
            return true;
        }

        /// <summary>
        /// Elimina una cuenta concreta del store y sincroniza el respaldo administrado por el launcher.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId a eliminar.</param>
        /// <param name="log">Callback obligatorio para trazas operativas.</param>
        /// <param name="removedUser">Devuelve la entrada eliminada si existia.</param>
        /// <returns><see langword="true"/> si la operacion pudo persistirse.</returns>
        public bool TryRemoveUser(string steamPath, string steamId, Action<string> log, out SteamLoginUserEntry? removedUser)
        {
            removedUser = null;

            if (!TryLoadDocument(steamPath, log, out var document, out _))
            {
                return false;
            }

            if (document.Value is not VObject root)
            {
                log("loginusers.vdf did not expose a valid root object for account removal.");
                return false;
            }

            var matchingProperties = root.Children()
                .OfType<VProperty>()
                .Where(child => child.Value is VObject)
                .Where(child => string.Equals(child.Key?.Trim(), steamId, StringComparison.Ordinal))
                .ToList();

            if (matchingProperties.Count == 0)
            {
                log($"SteamID {steamId} was not found in loginusers.vdf for removal.");
                return false;
            }

            removedUser = CreateEntry(matchingProperties[0]);

            foreach (var property in matchingProperties)
            {
                root.Remove(property);
            }

            if (!TryWriteDocument(steamPath, document, log))
            {
                return false;
            }

            SyncBackupWithPrimary(steamPath, log);
            log($"SteamID {steamId} was removed from loginusers.vdf.");
            return true;
        }

        /// <summary>
        /// Restaura el archivo principal desde <c>loginusers.vdf_last</c> cuando el documento activo quedo corrupto o inconsistente.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="log">Callback obligatorio para trazas operativas.</param>
        /// <returns><see langword="true"/> si el respaldo existia y pudo copiarse.</returns>
        public bool TryRepairPrimaryFromBackup(string steamPath, Action<string> log)
        {
            var primaryPath = GetPrimaryPath(steamPath);
            var backupPath = GetBackupPath(steamPath);

            if (!File.Exists(backupPath))
            {
                log("loginusers.vdf_last was not found. No backup restore was performed.");
                return false;
            }

            // Realizar copia de seguridad automática antes de sobrescribir
            _vdfBackupService.CreateBackup(steamPath, log);

            File.Copy(backupPath, primaryPath, overwrite: true);
            log("loginusers.vdf was restored from loginusers.vdf_last.");
            return true;
        }

        private static bool TryLoadDocument(string steamPath, Action<string>? log, out VProperty document, out string usedPath)
        {
            var primaryPath = GetPrimaryPath(steamPath);
            var backupPath = GetBackupPath(steamPath);

            if (TryLoadDocumentFromPath(primaryPath, out document))
            {
                usedPath = primaryPath;
                log?.Invoke("loginusers.vdf loaded from the primary file.");
                return true;
            }

            if (TryLoadDocumentFromPath(backupPath, out document))
            {
                usedPath = backupPath;
                log?.Invoke("loginusers.vdf could not be read from the primary file. Falling back to loginusers.vdf_last.");
                return true;
            }

            usedPath = string.Empty;
            log?.Invoke("loginusers.vdf could not be read from either the primary file or loginusers.vdf_last.");
            document = default!;
            return false;
        }

        private static bool TryLoadDocumentFromPath(string path, out VProperty document)
        {
            try
            {
                if (!File.Exists(path))
                {
                    document = default!;
                    return false;
                }

                document = VdfConvert.Deserialize(File.ReadAllText(path));
                return document.Value is VObject;
            }
            catch
            {
                document = default!;
                return false;
            }
        }

        private bool TryWriteDocument(string steamPath, VProperty document, Action<string> log)
        {
            var primaryPath = GetPrimaryPath(steamPath);
            var backupPath = GetBackupPath(steamPath);
            var tempPath = primaryPath + "_temp";

            try
            {
                // Realizar copia de seguridad automática antes de mutar
                _vdfBackupService.CreateBackup(steamPath, log);

                var serialized = VdfConvert.Serialize(document);
                // Se escribe primero a un temporal para no dejar el archivo principal a medio truncar
                // si Steam o el launcher interrumpen la operacion.
                File.WriteAllText(tempPath, serialized, Utf8NoBom);

                if (File.Exists(primaryPath))
                {
                    // El respaldo previo permite recuperar rapidamente loginusers.vdf si el nuevo write falla despues.
                    File.Copy(primaryPath, backupPath, overwrite: true);
                    log("loginusers.vdf backed up to loginusers.vdf_last before writing.");
                }

                File.Copy(tempPath, primaryPath, overwrite: true);
                log("loginusers.vdf written safely through the temporary file path.");
                return true;
            }
            catch (Exception ex)
            {
                log($"Failed to write loginusers.vdf safely: {ex.Message}");
                return false;
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                }
            }
        }

        private static void SyncBackupWithPrimary(string steamPath, Action<string> log)
        {
            var primaryPath = GetPrimaryPath(steamPath);
            var backupPath = GetBackupPath(steamPath);

            try
            {
                if (!File.Exists(primaryPath))
                {
                    log("loginusers.vdf primary file was not found after writing, so the backup could not be synchronized.");
                    return;
                }

                File.Copy(primaryPath, backupPath, overwrite: true);
                log("loginusers.vdf_last synchronized with the updated primary file.");
            }
            catch (Exception ex)
            {
                log($"Failed to synchronize loginusers.vdf_last after writing: {ex.Message}");
            }
        }

        private static string GetPrimaryPath(string steamPath)
        {
            return Path.Combine(steamPath, "config", "loginusers.vdf");
        }

        private static string GetBackupPath(string steamPath)
        {
            return GetPrimaryPath(steamPath) + "_last";
        }

        private static SteamLoginUserEntry CreateEntry(VProperty property)
        {
            if (property.Value is not VObject obj)
            {
                return new SteamLoginUserEntry();
            }

            return new SteamLoginUserEntry
            {
                SteamId = property.Key?.Trim() ?? string.Empty,
                AccountName = GetVdfValue(obj, "AccountName", trim: false),
                PersonaName = GetVdfValue(obj, "PersonaName", trim: false),
                Timestamp = GetVdfValue(obj, "Timestamp"),
                RememberPassword = string.Equals(GetVdfValue(obj, "RememberPassword"), "1", StringComparison.Ordinal),
                MostRecent = string.Equals(GetVdfValue(obj, "MostRecent"), "1", StringComparison.Ordinal),
                WantsOfflineMode = string.Equals(GetVdfValue(obj, "WantsOfflineMode"), "1", StringComparison.Ordinal),
                SkipOfflineModeWarning = string.Equals(GetVdfValue(obj, "SkipOfflineModeWarning"), "1", StringComparison.Ordinal),
                AllowAutoLogin = string.Equals(GetVdfValue(obj, "AllowAutoLogin"), "1", StringComparison.Ordinal)
            };
        }

        private static string GetVdfValue(VObject obj, string key, bool trim = true)
        {
            var value = obj.Children()
                .OfType<VProperty>()
                .FirstOrDefault(property => string.Equals(property.Key, key, StringComparison.OrdinalIgnoreCase))
                ?.Value?.ToString() ?? string.Empty;

            return trim ? value.Trim() : value;
        }

        private static void SetVdfValue(VObject obj, string key, string value)
        {
            var prop = obj.Children()
                .OfType<VProperty>()
                .FirstOrDefault(property => string.Equals(property.Key, key, StringComparison.OrdinalIgnoreCase));

            if (prop != null)
            {
                prop.Value = new VValue(value);
                return;
            }

            obj.Add(new VProperty(key, new VValue(value)));
        }

        private static long ParseLong(string value)
        {
            return long.TryParse(value, out var parsed) ? parsed : 0L;
        }
    }
}
