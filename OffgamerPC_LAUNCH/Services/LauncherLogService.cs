using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Persiste logs del launcher en un archivo rotado por sesiones.
    /// </summary>
    public class LauncherLogService : ILauncherLogService
    {
        private readonly object _sync = new();
        private const int MaxArchivedLogs = 10;

        /// <inheritdoc />
        public event Action<string, string>? MessageLogged;

        /// <summary>
        /// Inicializa el servicio de logs y prepara la carpeta/archivo actual.
        /// </summary>
        public LauncherLogService()
        {
            LauncherPaths.EnsureDirectories();
            LogFilePath = Path.Combine(LauncherPaths.LogsRoot, "launcher.log");
            RotateCurrentLogIfNeeded();
            WriteSessionBanner();
        }

        /// <summary>
        /// Obtiene la ruta del archivo de log actual.
        /// </summary>
        public string LogFilePath { get; }

        /// <summary>
        /// Escribe una linea de log individual.
        /// </summary>
        /// <param name="source">Origen funcional del mensaje.</param>
        /// <param name="message">Mensaje a persistir.</param>
        public void Log(string source, string message)
        {
            lock (_sync)
            {
                try
                {
                    File.AppendAllText(
                        LogFilePath,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {message}{Environment.NewLine}");
                }
                catch
                {
                    // TODO: Empty catch block - needs proper error handling.
                }
            }
            MessageLogged?.Invoke(source, message);
        }

        /// <summary>
        /// Escribe varias lineas de log bajo un mismo origen.
        /// </summary>
        /// <param name="source">Origen funcional de los mensajes.</param>
        /// <param name="messages">Mensajes a persistir.</param>
        public void LogRange(string source, IEnumerable<string> messages)
        {
            foreach (var message in messages)
            {
                Log(source, message);
            }
        }

        private void RotateCurrentLogIfNeeded()
        {
            try
            {
                if (!File.Exists(LogFilePath))
                {
                    return;
                }

                var info = new FileInfo(LogFilePath);
                if (info.Length == 0)
                {
                    return;
                }

                var archivedPath = Path.Combine(
                    LauncherPaths.ArchivedLogsRoot,
                    $"launcher-{info.LastWriteTime:yyyy-MM-dd_HH-mm-ss}.log");

                File.Move(LogFilePath, archivedPath, overwrite: true);

                var archivedLogs = Directory.GetFiles(LauncherPaths.ArchivedLogsRoot, "launcher-*.log")
                    .Select(path => new FileInfo(path))
                    .OrderByDescending(file => file.LastWriteTimeUtc)
                    .ToList();

                foreach (var oldLog in archivedLogs.Skip(MaxArchivedLogs))
                {
                    try
                    {
                        oldLog.Delete();
                    }
                    catch
                    {
                        // TODO: Empty catch block - needs proper error handling.
                    }
                }
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
            }
        }

        private void WriteSessionBanner()
        {
            try
            {
                File.AppendAllText(
                    LogFilePath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [system] Launcher session started.{Environment.NewLine}");
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
            }
        }
    }
}
