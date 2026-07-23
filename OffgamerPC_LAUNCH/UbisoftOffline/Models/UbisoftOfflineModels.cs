using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.UbisoftOffline.Models
{
    /// <summary>
    /// Configuracion persistida del modulo que fuerza Ubisoft Connect a trabajar sin conexion.
    /// </summary>
    public class UbisoftOfflineConfigModel
    {
        /// <summary>
        /// Patrones de titulo de ventana o juego usados para identificar franquicias compatibles.
        /// </summary>
        public List<string> GameTitlePatterns { get; set; } = new()
        {
            "Assassin's Creed",
            "Far Cry"
        };

        /// <summary>
        /// Patrones de nombres de proceso usados para detectar ejecutables de juegos compatibles.
        /// </summary>
        public List<string> GameProcessPatterns { get; set; } = new()
        {
            "ACMirage",
            "ACValhalla",
            "ACOdyssey",
            "ACOrigins",
            "ACSyndicate",
            "ACUnity",
            "FarCry5",
            "FarCry6",
            "FarCry4",
            "FarCryPrimal",
            "FarCryNewDawn"
        };

        /// <summary>
        /// Indica si la conexion debe restaurarse automaticamente al cerrar el juego detectado.
        /// </summary>
        public bool AutoRestoreOnClose { get; set; } = true;

        /// <summary>
        /// Intervalo en segundos con el que se monitorean procesos y se decide la restauracion.
        /// </summary>
        public int MonitorIntervalSec { get; set; } = 4;
    }

    /// <summary>
    /// Estado de sesion persistido para poder restaurar archivos, reglas y procesos de Ubisoft.
    /// </summary>
    public class UbisoftOfflineSessionModel
    {
        /// <summary>
        /// Ruta del archivo de configuracion de Ubisoft Connect que se modifica temporalmente.
        /// </summary>
        public string? UbiSettingsFile { get; set; }

        /// <summary>
        /// Ruta del respaldo generado antes de sobreescribir la configuracion.
        /// </summary>
        public string? UbiBackup { get; set; }

        /// <summary>
        /// Ruta del ejecutable principal de Ubisoft Connect detectado.
        /// </summary>
        public string? UbiExe { get; set; }

        /// <summary>
        /// Indica si se esperaba que existiera la regla de firewall administrada por el modulo.
        /// </summary>
        public bool FirewallRuleExpected { get; set; }

        /// <summary>
        /// Indica si el modo offline esta actualmente activado segun el estado persistido.
        /// </summary>
        public bool OfflineActive { get; set; }

        /// <summary>
        /// Indica que el modulo ya activo el modo offline y esta esperando que arranque un juego rastreado.
        /// </summary>
        public bool AwaitingGameStart { get; set; }

        /// <summary>
        /// Indica si se detecto un juego compatible durante la sesion actual.
        /// </summary>
        public bool GameDetected { get; set; }

        /// <summary>
        /// Nombre actual del juego rastreado, si existe.
        /// </summary>
        public string? CurrentGame { get; set; }

        /// <summary>
        /// Patrones de titulo usados solo durante una sesion protegida puntual.
        /// </summary>
        public List<string> ActiveGameTitlePatterns { get; set; } = new();

        /// <summary>
        /// Patrones de proceso usados solo durante una sesion protegida puntual.
        /// </summary>
        public List<string> ActiveGameProcessPatterns { get; set; } = new();

        /// <summary>
        /// Fecha y hora textual en que se activo el modo offline por ultima vez.
        /// </summary>
        public string? LastActivatedAt { get; set; }
    }

    /// <summary>
    /// Snapshot completo del modulo Ubisoft Offline listo para consumo de la UI.
    /// </summary>
    public class UbisoftOfflineSnapshotModel
    {
        /// <summary>
        /// Configuracion editable actual.
        /// </summary>
        public UbisoftOfflineConfigModel Config { get; set; } = new();

        /// <summary>
        /// Tarjeta de estado principal.
        /// </summary>
        public UbisoftOfflineStatusCardModel Banner { get; set; } = new();

        /// <summary>
        /// Fecha y hora textual de la ultima activacion.
        /// </summary>
        public string LastActivatedAt { get; set; } = "Nunca";

        /// <summary>
        /// Juego actualmente detectado o esperado.
        /// </summary>
        public string CurrentGame { get; set; } = "No detectado";

        /// <summary>
        /// Indica si el modo offline esta activo segun el estado calculado.
        /// </summary>
        public bool OfflineActive { get; set; }

        /// <summary>
        /// Indica si el Firewall de Windows y sus perfiles estan completamente activos.
        /// </summary>
        public bool FirewallActive { get; set; }

        /// <summary>
        /// Indica si existen artefactos pendientes de restaurar.
        /// </summary>
        public bool RecoveryPending { get; set; }

        /// <summary>
        /// Indica si la UI debe permitir una nueva activacion.
        /// </summary>
        public bool CanActivate { get; set; }

        /// <summary>
        /// Indica si la UI debe permitir una restauracion manual.
        /// </summary>
        public bool CanRestore { get; set; }

        /// <summary>
        /// Texto del boton de restauracion segun el estado calculado.
        /// </summary>
        public string RestoreButtonLabel { get; set; } = "Restaurar conexion";

        /// <summary>
        /// Filas descriptivas del estado operativo.
        /// </summary>
        public List<UbisoftOfflineStateItemModel> StateRows { get; set; } = new();

        /// <summary>
        /// Filas de diagnostico tecnico.
        /// </summary>
        public List<UbisoftOfflineStateItemModel> Diagnostics { get; set; } = new();

        /// <summary>
        /// Historial reciente de eventos del modulo.
        /// </summary>
        public List<UbisoftOfflineLogEntryModel> Logs { get; set; } = new();
    }

    /// <summary>
    /// Tarjeta de estado principal del modulo Ubisoft Offline.
    /// </summary>
    public class UbisoftOfflineStatusCardModel
    {
        /// <summary>
        /// Titulo corto del estado actual.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Descripcion resumida del estado.
        /// </summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>
        /// Tono visual que debe aplicar la interfaz.
        /// </summary>
        public string Tone { get; set; } = "neutral";
    }

    /// <summary>
    /// Fila descriptiva reutilizable para estado y diagnosticos del modulo.
    /// </summary>
    public class UbisoftOfflineStateItemModel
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
        /// Detalle extendido del componente.
        /// </summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>
        /// Tono visual del resultado.
        /// </summary>
        public string Tone { get; set; } = "neutral";
    }

    /// <summary>
    /// Entrada de log persistida por el modulo Ubisoft Offline.
    /// </summary>
    public class UbisoftOfflineLogEntryModel
    {
        /// <summary>
        /// Marca temporal textual del evento.
        /// </summary>
        public string Timestamp { get; set; } = string.Empty;

        /// <summary>
        /// Nivel de severidad o categoria del mensaje.
        /// </summary>
        public string Level { get; set; } = "INFO";

        /// <summary>
        /// Mensaje asociado al evento.
        /// </summary>
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Resultado resumido devuelto por los comandos del modulo Ubisoft Offline.
    /// </summary>
    public class UbisoftOfflineCommandResult
    {
        /// <summary>
        /// Inicializa un resultado visible por la UI.
        /// </summary>
        /// <param name="tone">Tono visual asignado.</param>
        /// <param name="message">Mensaje resumido del comando.</param>
        public UbisoftOfflineCommandResult(string tone, string message)
        {
            Tone = tone;
            Message = message ?? string.Empty;
        }

        /// <summary>
        /// Tono visual asociado al resultado.
        /// </summary>
        public string Tone { get; }

        /// <summary>
        /// Mensaje final listo para mostrarse.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Indica si la UI debe tratar el resultado como error.
        /// </summary>
        public bool IsError => string.Equals(Tone, "error", System.StringComparison.OrdinalIgnoreCase);
    }
}
