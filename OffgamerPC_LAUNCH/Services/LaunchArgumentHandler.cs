using System;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Interpreta argumentos de linea de comandos y los convierte en solicitudes de lanzamiento del launcher.
    /// </summary>
    public class LaunchArgumentHandler : ILaunchArgumentHandler
    {
        /// <summary>
        /// Intenta convertir los argumentos del proceso actual en una <see cref="LaunchRequest"/>.
        /// </summary>
        /// <param name="args">Argumentos recibidos por el ejecutable.</param>
        /// <returns>Solicitud valida o <see langword="null"/> si no aplica.</returns>
        public LaunchRequest? Parse(string[] args)
        {
            if (args == null || args.Length == 0)
            {
                return null;
            }

            var request = new LaunchRequest
            {
                Source = "shortcut"
            };

            for (var index = 0; index < args.Length; index++)
            {
                var arg = args[index];
                if (TryParseSwitchArgument(arg, request))
                {
                    continue;
                }

                switch (arg.ToLowerInvariant())
                {
                    case "--launch-game":
                        request.AppId = GetNextValue(args, ref index);
                        request.SwitchOnly = false;
                        break;
                    case "--mode":
                        request.Offline = string.Equals(GetNextValue(args, ref index), "offline", StringComparison.OrdinalIgnoreCase);
                        break;
                    case "--persona-state":
                        request.PersonaState = ParseInt(GetNextValue(args, ref index), -1);
                        request.Offline = request.PersonaState == 0 || request.Offline;
                        break;
                    case "--switch-only":
                        request.SwitchOnly = ParseBool(GetNextValue(args, ref index), true);
                        break;
                    case "--use-associated-account":
                        request.UseAssociatedAccount = ParseBool(GetNextValue(args, ref index), true);
                        break;
                    case "--steam-id":
                        request.PreferredSteamId = GetNextValue(args, ref index);
                        break;
                    case "--account-name":
                        request.PreferredAccountName = GetNextValue(args, ref index);
                        break;
                    case "--game-name":
                        request.GameName = GetNextValue(args, ref index);
                        break;
                    case "--source":
                        request.Source = GetNextValue(args, ref index);
                        break;
                }
            }

            if (string.IsNullOrWhiteSpace(request.AppId) && !request.SwitchOnly)
            {
                return null;
            }

            return request;
        }

        private static bool TryParseSwitchArgument(string arg, LaunchRequest request)
        {
            if (string.IsNullOrWhiteSpace(arg) || !arg.StartsWith("+s:", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var payload = arg[3..];
            var parts = payload.Split(':', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return false;
            }

            request.PreferredSteamId = parts[0];
            request.SwitchOnly = true;
            request.UseAssociatedAccount = false;
            request.Source = "protocol";

            if (parts.Length > 1)
            {
                request.PersonaState = ParseInt(parts[1], -1);
                request.Offline = request.PersonaState == 0;
            }

            return true;
        }

        private static string GetNextValue(string[] args, ref int index)
        {
            if (index + 1 >= args.Length)
            {
                return string.Empty;
            }

            index++;
            return args[index];
        }

        private static bool ParseBool(string value, bool fallback)
        {
            return bool.TryParse(value, out var parsed) ? parsed : fallback;
        }

        private static int ParseInt(string value, int fallback)
        {
            return int.TryParse(value, out var parsed) ? parsed : fallback;
        }
    }
}
