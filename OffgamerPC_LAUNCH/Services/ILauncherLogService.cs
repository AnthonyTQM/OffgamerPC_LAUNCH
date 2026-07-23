using System;
using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Expone el contrato comun para persistir logs operativos del launcher fuera de la UI.
    /// </summary>
    public interface ILauncherLogService
    {
        /// <summary>
        /// Se dispara cuando se escribe una nueva línea de log.
        /// </summary>
        event Action<string, string>? MessageLogged;

        /// <summary>
        /// Obtiene la ruta absoluta del archivo de log persistente.
        /// </summary>
        string LogFilePath { get; }

        /// <summary>
        /// Escribe una entrada individual de log con su origen funcional.
        /// </summary>
        /// <param name="source">Componente o subsistema que emite la entrada.</param>
        /// <param name="message">Mensaje a persistir.</param>
        void Log(string source, string message);

        /// <summary>
        /// Persiste varias entradas consecutivas de log bajo el mismo origen.
        /// </summary>
        /// <param name="source">Componente o subsistema que emite las entradas.</param>
        /// <param name="messages">Coleccion de mensajes a escribir en orden.</param>
        void LogRange(string source, IEnumerable<string> messages);
    }
}
