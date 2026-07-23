using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Crea accesos directos de escritorio para lanzamientos de juegos y cambios de cuenta.
    /// </summary>
    public class ShortcutService : IShortcutService
    {
        /// <summary>
        /// Crea un acceso directo de lanzamiento de juego asociado a una cuenta concreta.
        /// </summary>
        /// <param name="gameName">Nombre del juego.</param>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="steamId">SteamId de la cuenta.</param>
        /// <param name="accountLabel">Etiqueta visible de la cuenta.</param>
        /// <param name="iconPath">Ruta del icono sugerido.</param>
        /// <returns>Resultado detallado del proceso.</returns>
        public ShortcutCreationResult CreateOfflineLaunchShortcut(string gameName, string appId, string steamId, string accountLabel, string iconPath)
        {
            var result = new ShortcutCreationResult();

            void Log(string message) => result.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

            try
            {
                if (string.IsNullOrWhiteSpace(gameName) || string.IsNullOrWhiteSpace(appId))
                {
                    result.Message = "No se puede crear el acceso directo porque falta el identificador del juego.";
                    Log(result.Message);
                    return result;
                }

                if (string.IsNullOrWhiteSpace(steamId))
                {
                    result.Message = "No se puede crear el acceso directo porque el juego no tiene una cuenta asociada.";
                    Log(result.Message);
                    return result;
                }

                if (!TryResolveShortcutShell(out var shellType, out var launcherPath, out var errorMessage))
                {
                    result.Message = errorMessage;
                    Log(result.Message);
                    return result;
                }

                var shortcutName = BuildShortcutName(gameName);
                var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                var shortcutPath = Path.Combine(desktop, $"{SanitizeFileName(shortcutName)}.lnk");
                var arguments = $"+s:{steamId}:0 --launch-game \"{appId}\" --game-name \"{EscapeArgument(gameName)}\" --use-associated-account false --source shortcut";

                DeleteLegacyShortcutVariants(desktop, gameName, accountLabel, shortcutPath, Log);

                WriteShortcut(
                    shellType!,
                    shortcutPath,
                    launcherPath,
                    arguments,
                    BuildGameDescription(gameName, accountLabel),
                    ResolveIconLocation(iconPath, launcherPath));

                result.Success = true;
                result.ShortcutPath = shortcutPath;
                result.Message = $"Se creo un acceso directo en el escritorio para {shortcutName}.";
                Log($"Shortcut created: {shortcutPath}");
            }
            catch (Exception ex)
            {
                result.Message = $"No se pudo crear el acceso directo sin conexion: {ex.Message}";
                Log(result.Message);
            }

            return result;
        }

        /// <summary>
        /// Crea un acceso directo dedicado a cambiar la cuenta activa de Steam.
        /// </summary>
        /// <param name="accountLabel">Etiqueta visible de la cuenta.</param>
        /// <param name="steamId">SteamId de la cuenta.</param>
        /// <param name="accountName">AccountName tecnico de Steam.</param>
        /// <param name="personaState">Persona state deseado.</param>
        /// <returns>Resultado detallado del proceso.</returns>
        public ShortcutCreationResult CreateAccountSwitchShortcut(string accountLabel, string steamId, string accountName, int personaState)
        {
            var result = new ShortcutCreationResult();

            void Log(string message) => result.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

            try
            {
                if (string.IsNullOrWhiteSpace(steamId))
                {
                    result.Message = "No se puede crear el acceso directo porque falta el SteamID de la cuenta.";
                    Log(result.Message);
                    return result;
                }

                if (!TryResolveShortcutShell(out var shellType, out var launcherPath, out var errorMessage))
                {
                    result.Message = errorMessage;
                    Log(result.Message);
                    return result;
                }

                var displayLabel = string.IsNullOrWhiteSpace(accountLabel) ? accountName : accountLabel.Trim();
                var normalizedPersonaState = NormalizePersonaState(personaState);
                var modeLabel = normalizedPersonaState == 0 ? "Sin conexion" : $"Estado {normalizedPersonaState}";
                var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                var shortcutPath = Path.Combine(desktop, $"{SanitizeFileName($"Cuenta - {displayLabel} [{modeLabel}]")}.lnk");
                var arguments = $"+s:{steamId}:{normalizedPersonaState} --account-name \"{EscapeArgument(accountName)}\" --switch-only true --source shortcut";

                WriteShortcut(
                    shellType!,
                    shortcutPath,
                    launcherPath,
                    arguments,
                    $"Cambiar a {displayLabel} desde OffgamerPC Launcher",
                    $"{launcherPath},0");

                result.Success = true;
                result.ShortcutPath = shortcutPath;
                result.Message = $"Se creo un acceso directo para la cuenta {displayLabel}.";
                Log($"Account shortcut created: {shortcutPath}");
            }
            catch (Exception ex)
            {
                result.Message = $"No se pudo crear el acceso directo de la cuenta: {ex.Message}";
                Log(result.Message);
            }

            return result;
        }

        private static bool TryResolveShortcutShell(out Type? shellType, out string launcherPath, out string errorMessage)
        {
            shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
            {
                launcherPath = string.Empty;
                errorMessage = "Este sistema no tiene disponible el soporte para accesos directos de Windows.";
                return false;
            }

            launcherPath = Environment.ProcessPath ??
                           Process.GetCurrentProcess().MainModule?.FileName ??
                           string.Empty;

            if (string.IsNullOrWhiteSpace(launcherPath) || !File.Exists(launcherPath))
            {
                errorMessage = "No se pudo resolver la ruta del ejecutable del launcher.";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        private static void WriteShortcut(Type shellType, string shortcutPath, string launcherPath, string arguments, string description, string iconLocation)
        {
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            shortcut.TargetPath = launcherPath;
            shortcut.Arguments = arguments;
            shortcut.WorkingDirectory = Path.GetDirectoryName(launcherPath);
            shortcut.Description = description;
            shortcut.IconLocation = iconLocation;
            shortcut.Save();
        }

        private static string SanitizeFileName(string value)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var cleaned = new string(value.Where(character => !invalidChars.Contains(character)).ToArray()).Trim();
            return string.IsNullOrWhiteSpace(cleaned) ? "Juego" : cleaned;
        }

        private static string EscapeArgument(string value)
        {
            return (value ?? string.Empty).Replace("\"", "\\\"");
        }

        private static string BuildShortcutName(string gameName)
        {
            return string.IsNullOrWhiteSpace(gameName) ? "Juego" : gameName.Trim();
        }

        private static string BuildDecoratedName(string gameName, string accountLabel, bool offline)
        {
            var label = string.IsNullOrWhiteSpace(accountLabel) ? "Cuenta" : accountLabel.Trim();
            return $"{gameName} [{label}] {(offline ? "Sin conexion" : "En linea")}";
        }

        private static void DeleteLegacyShortcutVariants(string desktop, string gameName, string accountLabel, string shortcutPath, Action<string> log)
        {
            foreach (var legacyName in BuildLegacyShortcutNames(gameName, accountLabel))
            {
                var legacyShortcutPath = Path.Combine(desktop, $"{SanitizeFileName(legacyName)}.lnk");
                if (string.Equals(legacyShortcutPath, shortcutPath, StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(legacyShortcutPath))
                {
                    continue;
                }

                File.Delete(legacyShortcutPath);
                log($"Legacy shortcut removed: {legacyShortcutPath}");
            }
        }

        private static string[] BuildLegacyShortcutNames(string gameName, string accountLabel)
        {
            return
            [
                BuildDecoratedName(gameName, accountLabel, offline: true),
                $"{gameName} [{(string.IsNullOrWhiteSpace(accountLabel) ? "Cuenta" : accountLabel.Trim())}] Sin conexi\u00f3n"
            ];
        }

        private static string BuildGameDescription(string gameName, string accountLabel)
        {
            var label = string.IsNullOrWhiteSpace(accountLabel) ? "la cuenta asociada" : accountLabel.Trim();
            return $"Iniciar {gameName} con {label} desde OffgamerPC Launcher en modo sin conexion";
        }

        private static int NormalizePersonaState(int personaState)
        {
            return personaState >= 0 && personaState <= 7 ? personaState : 0;
        }

        private static string ResolveIconLocation(string iconPath, string fallbackPath)
        {
            if (!string.IsNullOrWhiteSpace(iconPath) &&
                HasSupportedIconTarget(iconPath))
            {
                var extension = Path.GetExtension(GetIconTargetPath(iconPath));
                if (extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
                    extension.Equals(".dll", StringComparison.OrdinalIgnoreCase))
                {
                    return $"{GetIconTargetPath(iconPath)},0";
                }

                return GetIconTargetPath(iconPath);
            }

            return $"{fallbackPath},0";
        }

        private static bool HasSupportedIconTarget(string iconPath)
        {
            var targetPath = GetIconTargetPath(iconPath);
            return File.Exists(targetPath) && IsSupportedShortcutIcon(targetPath);
        }

        private static string GetIconTargetPath(string iconPath)
        {
            var commaIndex = iconPath.IndexOf(',');
            return commaIndex >= 0 ? iconPath[..commaIndex] : iconPath;
        }

        private static bool IsSupportedShortcutIcon(string path)
        {
            var extension = Path.GetExtension(path);
            return extension.Equals(".ico", StringComparison.OrdinalIgnoreCase) ||
                   extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
                   extension.Equals(".dll", StringComparison.OrdinalIgnoreCase);
        }
    }
}
