using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MongoMigrationTool;
using MongoMigrationTool.Services;
using MongoMigrationTool.Settings;

Host.CreateDefaultBuilder(args)
    .ConfigureServices((context, services) =>
    {
        services.Configure<MongoMigrationSettings>(
            context.Configuration.GetSection("MongoMigration"));

        services.AddSingleton<MongoBackupService>();
        services.AddSingleton<MongoRestoreService>();
        services.AddHostedService<Worker>();
    })
    .Build()
    .Run();
