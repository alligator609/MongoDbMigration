namespace MongoMigrationTool.Settings
{
    public class MongoMigrationSettings
    {
        public string Mode { get; set; } = "Backup";
        public string BackupFolderPath { get; set; } = "C:\\mongo-backups";
        public string SourceConnectionString { get; set; } = "mongodb://localhost:27017";
        public string TargetConnectionString { get; set; } = "mongodb://localhost:27017";
        public List<DatabaseMapping> Databases { get; set; } = new();
    }

    public class DatabaseMapping
    {
        public string SourceDbName { get; set; } = string.Empty;
        public string TargetDbName { get; set; } = string.Empty;
        public List<string> Collections { get; set; } = new();

        public string ResolvedTargetDbName => string.IsNullOrWhiteSpace(TargetDbName) ? SourceDbName : TargetDbName;
    }
}
