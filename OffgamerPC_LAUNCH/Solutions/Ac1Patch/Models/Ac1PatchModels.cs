using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Solutions.Ac1Patch.Models
{
    /// <summary>
    /// Configuracion persistida del modulo de correccion para Assassin's Creed 1.
    /// </summary>
    public class Ac1PatchConfigModel
    {
        /// <summary>
        /// Ruta del directorio del juego elegida manualmente o detectada por la herramienta.
        /// </summary>
        public string GameDir { get; set; } = string.Empty;

        /// <summary>
        /// Indica si tambien debe agregarse o retirarse el bloqueo en el archivo hosts.
        /// </summary>
        public bool ApplyHostsFix { get; set; } = true;

        /// <summary>
        /// Indica si deben parchearse o restaurarse los ejecutables administrados.
        /// </summary>
        public bool PatchExecutables { get; set; } = true;
    }

    /// <summary>
    /// Estado persistido de la ultima ejecucion del modulo AC1 para reconstruir el historial y la UI.
    /// </summary>
    public class Ac1PatchStateModel
    {
        /// <summary>
        /// Fecha y hora textual de la ultima aplicacion o restauracion registrada.
        /// </summary>
        public string LastAppliedAt { get; set; } = string.Empty;

        /// <summary>
        /// Nombre de la ultima accion importante ejecutada por el modulo.
        /// </summary>
        public string LastAction { get; set; } = string.Empty;

        /// <summary>
        /// Directorio del juego que se resolvio durante la ultima operacion.
        /// </summary>
        public string LastResolvedGameDir { get; set; } = string.Empty;

        /// <summary>
        /// Historial reciente de eventos y diagnosticos del modulo.
        /// </summary>
        public List<Ac1PatchLogEntryModel> Logs { get; set; } = new();
    }

    /// <summary>
    /// Snapshot completo consumido por la UI para pintar el estado actual del modulo AC1.
    /// </summary>
    public class Ac1PatchSnapshotModel
    {
        /// <summary>
        /// Configuracion editable actual.
        /// </summary>
        public Ac1PatchConfigModel Config { get; set; } = new();

        /// <summary>
        /// Tarjeta resumen principal mostrada en la interfaz.
        /// </summary>
        public Ac1PatchStatusCardModel Banner { get; set; } = new();

        /// <summary>
        /// Momento de la ultima aplicacion registrada.
        /// </summary>
        public string LastAppliedAt { get; set; } = "Nunca";

        /// <summary>
        /// Ruta del juego actualmente resuelta para operar.
        /// </summary>
        public string ResolvedGameDir { get; set; } = "No detectado";

        /// <summary>
        /// Resumen textual del estado del archivo hosts.
        /// </summary>
        public string HostsStatus { get; set; } = "Sin comprobar";

        /// <summary>
        /// Resumen textual del estado de los ejecutables administrados.
        /// </summary>
        public string ExecutableStatus { get; set; } = "Sin comprobar";

        /// <summary>
        /// Indica si la UI debe permitir aplicar el fix.
        /// </summary>
        public bool CanApply { get; set; } = true;

        /// <summary>
        /// Indica si la UI debe permitir revertir el fix.
        /// </summary>
        public bool CanUndo { get; set; }

        /// <summary>
        /// Filas descriptivas del estado general mostradas en la pantalla.
        /// </summary>
        public List<Ac1PatchStateItemModel> StateRows { get; set; } = new();

        /// <summary>
        /// Filas con diagnosticos tecnicos adicionales.
        /// </summary>
        public List<Ac1PatchStateItemModel> Diagnostics { get; set; } = new();

        /// <summary>
        /// Historial reciente de logs mostrado por la UI.
        /// </summary>
        public List<Ac1PatchLogEntryModel> Logs { get; set; } = new();
    }

    /// <summary>
    /// Tarjeta de estado principal para el modulo AC1.
    /// </summary>
    public class Ac1PatchStatusCardModel
    {
        /// <summary>
        /// Titulo corto del estado.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Descripcion resumida del estado actual.
        /// </summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>
        /// Tono visual que debe aplicar la interfaz.
        /// </summary>
        public string Tone { get; set; } = "neutral";
    }

    /// <summary>
    /// Fila descriptiva reutilizable para tablas de estado y diagnosticos del modulo AC1.
    /// </summary>
    public class Ac1PatchStateItemModel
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
        /// Detalle extendido mostrado al usuario.
        /// </summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>
        /// Tono visual asociado al resultado.
        /// </summary>
        public string Tone { get; set; } = "neutral";
    }

    /// <summary>
    /// Entrada de log persistida por el modulo AC1.
    /// </summary>
    public class Ac1PatchLogEntryModel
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
        /// Mensaje del evento.
        /// </summary>
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Resultado resumido devuelto por comandos del modulo AC1.
    /// </summary>
    public class Ac1PatchCommandResult
    {
        /// <summary>
        /// Inicializa un resultado de comando con el tono visual que consumira la UI.
        /// </summary>
        /// <param name="tone">Tono visual del mensaje.</param>
        /// <param name="message">Mensaje resumido del comando.</param>
        public Ac1PatchCommandResult(string tone, string message)
        {
            Tone = tone;
            Message = message ?? string.Empty;
        }

        /// <summary>
        /// Tono visual asignado al resultado.
        /// </summary>
        public string Tone { get; }

        /// <summary>
        /// Mensaje final listo para mostrar.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Indica si el resultado debe tratarse como error por la UI.
        /// </summary>
        public bool IsError => string.Equals(Tone, "error", System.StringComparison.OrdinalIgnoreCase);
    }
}
