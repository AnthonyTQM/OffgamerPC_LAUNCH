using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Models
{
    /// <summary>
    /// Define la profundidad de las reparaciones de estado aplicables antes de relanzar Steam.
    /// </summary>
    public enum RepairLevel
    {
        /// <summary>
        /// Solo corrige el estado minimo necesario para una nueva preparacion.
        /// </summary>
        Basic = 0,

        /// <summary>
        /// Limpia artefactos adicionales del cliente y cache relevante.
        /// </summary>
        Intermediate = 1,

        /// <summary>
        /// Ejecuta la limpieza mas agresiva y respaldos complementarios.
        /// </summary>
        Deep = 2
    }

    /// <summary>
    /// Encapsula una solicitud de lanzamiento o cambio de cuenta enviada desde la UI o un acceso directo.
    /// </summary>
    public class LaunchRequest
    {
        /// <summary>
        /// AppId del juego solicitado.
        /// </summary>
        public string AppId { get; set; } = string.Empty;

        /// <summary>
        /// Nombre visible del juego para mensajes y logs.
        /// </summary>
        public string GameName { get; set; } = string.Empty;

        /// <summary>
        /// Indica si el flujo debe forzar el modo sin conexion.
        /// </summary>
        public bool Offline { get; set; }

        /// <summary>
        /// Persona state deseado para Steam cuando el lanzamiento es online.
        /// </summary>
        public int PersonaState { get; set; } = -1;

        /// <summary>
        /// Marca flujos especiales de activacion previa usados por ciertos juegos.
        /// </summary>
        public bool ActivateDenuvo { get; set; }

        /// <summary>
        /// Solicita solo el cambio de cuenta sin lanzar un juego al final del flujo.
        /// </summary>
        public bool SwitchOnly { get; set; }

        /// <summary>
        /// Determina si debe preferirse la cuenta asociada automaticamente al juego.
        /// </summary>
        public bool UseAssociatedAccount { get; set; } = true;

        /// <summary>
        /// SteamId preferido cuando la peticion ya conoce el objetivo exacto.
        /// </summary>
        public string PreferredSteamId { get; set; } = string.Empty;

        /// <summary>
        /// Nombre de cuenta esperado para validaciones y mensajes.
        /// </summary>
        public string PreferredAccountName { get; set; } = string.Empty;

        /// <summary>
        /// Origen de la solicitud para ajustar telemetria y mensajes.
        /// </summary>
        public string Source { get; set; } = "ui";
    }

    /// <summary>
    /// Resultado unificado de un flujo de lanzamiento, cambio de cuenta o reparacion.
    /// </summary>
    public class LaunchExecutionResult
    {
        /// <summary>
        /// Indica si el flujo termino con exito.
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Indica si fue cancelado por el usuario o por coordinacion interna.
        /// </summary>
        public bool Cancelled { get; set; }

        /// <summary>
        /// Senala que el flujo no pudo continuar hasta que el usuario elija manualmente una cuenta.
        /// </summary>
        public bool RequiresAccountSelection { get; set; }

        /// <summary>
        /// AppId implicado en la ejecucion.
        /// </summary>
        public string AppId { get; set; } = string.Empty;

        /// <summary>
        /// Nombre del juego implicado en la ejecucion.
        /// </summary>
        public string GameName { get; set; } = string.Empty;

        /// <summary>
        /// Mensaje final resumido.
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Lista de eventos, pasos y diagnositcos generados por el flujo.
        /// </summary>
        public List<string> Logs { get; set; } = new();
    }

    /// <summary>
    /// Resultado de la creacion de un acceso directo orientado a lanzamientos o cambios de cuenta.
    /// </summary>
    public class ShortcutCreationResult
    {
        /// <summary>
        /// Indica si el acceso directo pudo crearse.
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Ruta final del acceso directo generado.
        /// </summary>
        public string ShortcutPath { get; set; } = string.Empty;

        /// <summary>
        /// Mensaje resumido para UI o toast.
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Log detallado del proceso de creacion.
        /// </summary>
        public List<string> Logs { get; set; } = new();
    }

    /// <summary>
    /// Proyeccion de una cuenta de Steam tal como la necesita la interfaz para seleccionar, reparar o lanzar juegos.
    /// </summary>
    public class SteamAccountModel
    {
        /// <summary>
        /// Identificador SteamId64 de la cuenta.
        /// </summary>
        public string SteamId { get; set; } = string.Empty;

        /// <summary>
        /// Nombre visible o persona name de la cuenta.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Account name tecnico usado por Steam internamente.
        /// </summary>
        public string AccountName { get; set; } = string.Empty;

        /// <summary>
        /// Marca temporal original del registro en loginusers.vdf.
        /// </summary>
        public string Timestamp { get; set; } = "0";

        /// <summary>
        /// Indica si Steam considera esta cuenta como la mas reciente o activa.
        /// </summary>
        public bool IsCurrentAccount { get; set; }

        /// <summary>
        /// Indica si el launcher ya preparo la cuenta para el siguiente cambio.
        /// </summary>
        public bool IsPreparedAccount { get; set; }

        /// <summary>
        /// Refleja si la preparacion actual apunta al modo offline.
        /// </summary>
        public bool PreparedOffline { get; set; }

        /// <summary>
        /// Indica que Steam requerira credenciales manuales aunque la cuenta quede seleccionada.
        /// </summary>
        public bool RequiresManualLogin { get; set; }

        /// <summary>
        /// Texto listo para mostrar el estado de preparacion detectado.
        /// </summary>
        public string PreparedModeLabel { get; set; } = string.Empty;

        public bool RememberPassword { get; set; }
        public bool IsSessionExpired { get; set; }
    }
}
