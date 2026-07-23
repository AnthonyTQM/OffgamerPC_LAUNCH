using System;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Solutions.Ac1Patch.Models;
using OffgamerPC_LAUNCH.Solutions.Ac1Patch.Services;
using OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Models;
using OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Services;
using OffgamerPC_LAUNCH.Solutions.Rd2Solution.Models;
using OffgamerPC_LAUNCH.Solutions.Rd2Solution.Services;
using OffgamerPC_LAUNCH.UbisoftOffline.Models;
using OffgamerPC_LAUNCH.UbisoftOffline.Services;

namespace OffgamerPC_LAUNCH.Handlers
{
    public class SolutionWebHandler
    {
        private readonly IMainWindowContext _context;
        private readonly IRd2SolutionService _rd2SolutionService;
        private readonly IAc1PatchService _ac1PatchService;
        private readonly IDownloadableFixesCatalogService _downloadableFixesCatalogService;
        private readonly IUbisoftOfflineService _ubisoftOfflineService;

        public SolutionWebHandler(
            IMainWindowContext context,
            IRd2SolutionService rd2SolutionService,
            IAc1PatchService ac1PatchService,
            IDownloadableFixesCatalogService downloadableFixesCatalogService,
            IUbisoftOfflineService ubisoftOfflineService)
        {
            _context = context;
            _rd2SolutionService = rd2SolutionService;
            _ac1PatchService = ac1PatchService;
            _downloadableFixesCatalogService = downloadableFixesCatalogService;
            _ubisoftOfflineService = ubisoftOfflineService;
        }

        public void SendUbisoftOfflineToWeb()
        {
            _context.PostMessageToWeb(new
            {
                type = "ubisoftOffline",
                data = _ubisoftOfflineService.GetSnapshot()
            });
        }

        public void SendAc1PatchToWeb()
        {
            _context.PostMessageToWeb(new
            {
                type = "ac1Patch",
                data = _ac1PatchService.GetSnapshot()
            });
        }

        public void SendRd2SolutionToWeb()
        {
            _context.PostMessageToWeb(new
            {
                type = "rd2Solution",
                data = _rd2SolutionService.GetSnapshot()
            });
        }

        public void SendDownloadableFixesToWeb()
        {
            _context.PostMessageToWeb(new
            {
                type = "downloadableFixes",
                data = _downloadableFixesCatalogService.GetSnapshot()
            });
        }

        public async Task ExecuteUbisoftOfflineActionAsync(Func<UbisoftOfflineCommandResult> action)
        {
            UbisoftOfflineCommandResult result;
            try
            {
                result = await Task.Run(action);
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"No se pudo completar la accion de Ubisoft Offline: {ex.Message}");
                return;
            }

            if (result.IsError)
            {
                _context.ShowLaunchFailure(result.Message);
                return;
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                _context.ShowToast(result.Message);
            }
        }

        public async Task ExecuteUbisoftOfflineActionAsync(Func<Task<UbisoftOfflineCommandResult>> action)
        {
            UbisoftOfflineCommandResult result;
            try
            {
                result = await Task.Run(action);
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"No se pudo completar la accion de Ubisoft Offline: {ex.Message}");
                return;
            }

            if (result.IsError)
            {
                _context.ShowLaunchFailure(result.Message);
                return;
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                _context.ShowToast(result.Message);
            }
        }

        public async Task ExecuteAc1PatchActionAsync(Func<Ac1PatchCommandResult> action)
        {
            Ac1PatchCommandResult result;
            try
            {
                result = await Task.Run(action);
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"No se pudo completar la accion del parche AC1: {ex.Message}");
                return;
            }

            if (result.IsError)
            {
                _context.ShowLaunchFailure(result.Message);
                return;
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                _context.ShowToast(result.Message);
            }
        }

        public async Task ExecuteRd2SolutionActionAsync(Func<Rd2SolutionCommandResult> action)
        {
            Rd2SolutionCommandResult result;
            try
            {
                result = await Task.Run(action);
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"No se pudo completar la solucion de RD2: {ex.Message}");
                return;
            }

            if (result.IsError)
            {
                _context.ShowLaunchFailure(result.Message);
                return;
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                _context.ShowToast(result.Message);
            }
        }

        public async Task ExecuteDownloadableFixesActionAsync(Func<DownloadableFixesCommandResult> action)
        {
            DownloadableFixesCommandResult result;
            try
            {
                result = await Task.Run(action);
            }
            catch (Exception ex)
            {
                _context.ShowLaunchFailure($"No se pudo completar la accion del catalogo descargable: {ex.Message}");
                return;
            }

            if (result.IsError)
            {
                _context.ShowLaunchFailure(result.Message);
                return;
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                _context.ShowToast(result.Message);
            }
        }

        // Action endpoints for the frontend router
        public async Task ActivateUbisoftOffline() => await ExecuteUbisoftOfflineActionAsync(() => _ubisoftOfflineService.ActivateOfflineMode());
        public async Task RestoreUbisoftConnection() => await ExecuteUbisoftOfflineActionAsync(() => _ubisoftOfflineService.RestoreConnection());
        public async Task SaveUbisoftOfflineConfig(UbisoftOfflineConfigModel config) => await ExecuteUbisoftOfflineActionAsync(() => _ubisoftOfflineService.SaveConfiguration(config));
        public async Task ResetUbisoftOfflineConfig() => await ExecuteUbisoftOfflineActionAsync(() => _ubisoftOfflineService.ResetConfiguration());
        public async Task RunUbisoftOfflineDiagnostics() => await ExecuteUbisoftOfflineActionAsync(() => _ubisoftOfflineService.RunDiagnostics());
        public async Task TestUbisoftOfflineDetection() => await ExecuteUbisoftOfflineActionAsync(() => _ubisoftOfflineService.TestDetection());

        public async Task ApplyAc1Patch() => await ExecuteAc1PatchActionAsync(() => _ac1PatchService.ApplyFix());
        public async Task UndoAc1Patch() => await ExecuteAc1PatchActionAsync(() => _ac1PatchService.UndoFix());
        public async Task RunAc1PatchDiagnostics() => await ExecuteAc1PatchActionAsync(() => _ac1PatchService.RunDiagnostics());
        public async Task SaveAc1PatchConfig(Ac1PatchConfigModel config) => await ExecuteAc1PatchActionAsync(() => _ac1PatchService.SaveConfiguration(config));
        public async Task ResetAc1PatchConfig() => await ExecuteAc1PatchActionAsync(() => _ac1PatchService.ResetConfiguration());

        public async Task ApplyRd2Solution() => await ExecuteRd2SolutionActionAsync(() => _rd2SolutionService.ApplyFiles(_rd2SolutionService.GetSnapshot().Config.GameDir));
        public async Task SaveRd2SolutionConfig(Rd2SolutionConfigModel config) => await ExecuteRd2SolutionActionAsync(() => _rd2SolutionService.SaveConfiguration(config));
        public async Task ResetRd2SolutionConfig() => await ExecuteRd2SolutionActionAsync(() => _rd2SolutionService.ResetConfiguration());

        public async Task RefreshDownloadableFixesCatalog() => await ExecuteDownloadableFixesActionAsync(() => _downloadableFixesCatalogService.RefreshCatalog());
        public async Task SaveDownloadableFixesConfig(DownloadableFixesConfigModel config) => await ExecuteDownloadableFixesActionAsync(() => _downloadableFixesCatalogService.SaveConfiguration(config));
        public async Task ResetDownloadableFixesConfig() => await ExecuteDownloadableFixesActionAsync(() => _downloadableFixesCatalogService.ResetConfiguration());
        public async Task SaveDownloadableFixGameDir(string fixId, string gameDir) => await ExecuteDownloadableFixesActionAsync(() => _downloadableFixesCatalogService.SaveManualGameDirectory(fixId, gameDir));
        public async Task ClearDownloadableFixGameDir(string fixId) => await ExecuteDownloadableFixesActionAsync(() => _downloadableFixesCatalogService.ClearManualGameDirectory(fixId));
        public async Task ApplyDownloadableFix(string fixId) => await ExecuteDownloadableFixesActionAsync(() => _downloadableFixesCatalogService.ApplyFix(fixId));
    }
}
