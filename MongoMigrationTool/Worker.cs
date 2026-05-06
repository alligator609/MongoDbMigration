using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoMigrationTool.Services;
using MongoMigrationTool.Settings;

namespace MongoMigrationTool
{
    public class Worker : BackgroundService
    {
        private readonly MongoMigrationSettings _settings;
        private readonly MongoBackupService _backupService;
        private readonly MongoRestoreService _restoreService;
        private readonly IHostApplicationLifetime _lifetime;
        private readonly ILogger<Worker> _logger;

        public Worker(
            IOptions<MongoMigrationSettings> settings,
            MongoBackupService backupService,
            MongoRestoreService restoreService,
            IHostApplicationLifetime lifetime,
            ILogger<Worker> logger)
        {
            _settings = settings.Value;
            _backupService = backupService;
            _restoreService = restoreService;
            _lifetime = lifetime;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                _logger.LogInformation("========================================");
                _logger.LogInformation("MongoMigrationTool — Mode: {Mode}", _settings.Mode);
                _logger.LogInformation("========================================");

                switch (_settings.Mode?.Trim().ToLower())
                {
                    case "backup":
                        await _backupService.BackupAsync(stoppingToken);
                        break;

                    case "restore":
                    case "seed":
                        await _restoreService.RestoreAsync(stoppingToken);
                        break;

                    default:
                        _logger.LogError("Unknown Mode: '{Mode}'. Set Mode to 'Backup' or 'Restore' in appsettings.json.", _settings.Mode);
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "MongoMigrationTool encountered an error");
            }
            finally
            {
                _logger.LogInformation("MongoMigrationTool finished. Shutting down.");
                _lifetime.StopApplication();
            }
        }
    }
}
