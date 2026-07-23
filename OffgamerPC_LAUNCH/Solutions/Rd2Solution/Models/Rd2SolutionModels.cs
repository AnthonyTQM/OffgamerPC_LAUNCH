using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Solutions.Rd2Solution.Models
{
    /// <summary>
    /// Configuracion persistida del modulo de solucion para Red Dead Redemption 2.
    /// </summary>
    public class Rd2SolutionConfigModel
    {
        /// <summary>
        /// Ruta manual o detectada del directorio del juego.
        /// </summary>
        public string GameDir { get; set; } = string.Empty;

        /// <summary>
        /// Indica si debe crearse un respaldo antes de copiar archivos empaquetados.
        /// </summary>
        public bool CreateBackup { get; set; } = true;
    }

    /// <summary>
    /// Estado persistido de la ultima aplicacion de la solucion RD2.
    /// </summary>
    public class Rd2SolutionStateModel
    {
        /// <summary>
        /// Fecha y hora textual de la ultima aplicacion.
        /// </summary>
        public string LastAppliedAt { get; set; } = string.Empty;

        /// <summary>
        /// Directorio del juego resuelto en la ultima operacion.
        /// </summary>
        public string LastResolvedGameDir { get; set; } = string.Empty;

        /// <summary>
        /// Directorio de respaldo creado durante la ultima operacion.
        /// </summary>
        public string LastBackupDir { get; set; } = string.Empty;

        /// <summary>
        /// Cantidad de archivos copiados hacia el juego en la ultima aplicacion.
        /// </summary>
        public int LastCopiedFileCount { get; set; }

        /// <summary>
        /// Cantidad de archivos respaldados antes de copiar la solucion.
        /// </summary>
        public int LastBackedUpFileCount { get; set; }

        /// <summary>
        /// Historial reciente del modulo RD2.
        /// </summary>
        public List<Rd2SolutionLogEntryModel> Logs { get; set; } = new();
    }

    /// <summary>
    /// Snapshot completo del modulo RD2 listo para renderizar en la interfaz.
    /// </summary>
    public class Rd2SolutionSnapshotModel
    {
        /// <summary>
        /// Configuracion editable actual.
        /// </summary>
        public Rd2SolutionConfigModel Config { get; set; } = new();

        /// <summary>
        /// Tarjeta principal de estado.
        /// </summary>
        public Rd2SolutionStatusCardModel Banner { get; set; } = new();

        /// <summary>
        /// Fecha y hora textual de la ultima aplicacion.
        /// </summary>
        public string LastAppliedAt { get; set; } = "Nunca";

        /// <summary>
        /// Ruta del paquete interno de archivos listo para copiar.
        /// </summary>
        public string PackagedSourceDir { get; set; } = "No disponible";

        /// <summary>
        /// Cantidad de archivos que contiene el paquete interno.
        /// </summary>
        public int PackagedFilesCount { get; set; }

        /// <summary>
        /// Directorio del juego actualmente resuelto.
        /// </summary>
        public string ResolvedGameDir { get; set; } = "No detectado";

        /// <summary>
        /// Resumen textual del estado del respaldo.
        /// </summary>
        public string BackupStatus { get; set; } = "Sin configurar";

        /// <summary>
        /// Indica si la UI debe permitir aplicar la solucion.
        /// </summary>
        public bool CanApply { get; set; }

        /// <summary>
        /// Filas descriptivas del estado general.
        /// </summary>
        public List<Rd2SolutionStateItemModel> StateRows { get; set; } = new();

        /// <summary>
        /// Diagnosticos tecnicos adicionales.
        /// </summary>
        public List<Rd2SolutionStateItemModel> Diagnostics { get; set; } = new();

        /// <summary>
        /// Historial de logs mostrado por la UI.
        /// </summary>
        public List<Rd2SolutionLogEntryModel> Logs { get; set; } = new();
    }

    /// <summary>
    /// Tarjeta principal de estado del modulo RD2.
    /// </summary>
    public class Rd2SolutionStatusCardModel
    {
        /// <summary>
        /// Titulo corto del estado actual.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Detalle resumido mostrado en la tarjeta.
        /// </summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>
        /// Tono visual que la UI debe aplicar.
        /// </summary>
        public string Tone { get; set; } = "neutral";
    }

    /// <summary>
    /// Fila descriptiva reutilizable para estado y diagnosticos del modulo RD2.
    /// </summary>
    public class Rd2SolutionStateItemModel
    {
        /// <summary>
        /// Nombre del componente evaluado.
        /// </summary>
        public string Component { get; set; } = string.Empty;

        /// <summary>
        /// Estado corto del componente.
        /// </summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>
        /// Detalle extendido para la interfaz.
        /// </summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>
        /// Tono visual del resultado.
        /// </summary>
        public string Tone { get; set; } = "neutral";
    }

    /// <summary>
    /// Entrada de log persistida por el modulo RD2.
    /// </summary>
    public class Rd2SolutionLogEntryModel
    {
        /// <summary>
        /// Marca temporal textual del evento.
        /// </summary>
        public string Timestamp { get; set; } = string.Empty;

        /// <summary>
        /// Nivel de severidad o categoria.
        /// </summary>
        public string Level { get; set; } = "INFO";

        /// <summary>
        /// Mensaje asociado al evento.
        /// </summary>
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Resultado resumido de comandos ejecutados por el modulo RD2.
    /// </summary>
    public class Rd2SolutionCommandResult
    {
        /// <summary>
        /// Inicializa el resultado visible por la UI.
        /// </summary>
        /// <param name="tone">Tono visual asociado al mensaje.</param>
        /// <param name="message">Mensaje resumido del comando.</param>
        public Rd2SolutionCommandResult(string tone, string message)
        {
            Tone = tone;
            Message = message ?? string.Empty;
        }

        /// <summary>
        /// Tono visual del resultado.
        /// </summary>
        public string Tone { get; }

        /// <summary>
        /// Mensaje final listo para mostrar.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Indica si el resultado debe interpretarse como error.
        /// </summary>
        public bool IsError => string.Equals(Tone, "error", System.StringComparison.OrdinalIgnoreCase);
    }
}
