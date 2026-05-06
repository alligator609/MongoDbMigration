using MongoDB.Bson;
using MongoDB.Driver;
using MongoMigrationTool.Settings;
using System.IO;

namespace MongoMigrationTool.Services
{
    public class MongoRestoreService
    {
        public async Task RestoreAsync(MongoMigrationSettings settings, Action<string> log, CancellationToken ct = default)
        {
            var databases = settings.Databases;
            if (databases == null || databases.Count == 0)
            {
                log("No databases configured.");
                return;
            }

            log($"Starting restore of {databases.Count} database(s) | Target: {settings.TargetConnectionString}");

            var client = new MongoClient(settings.TargetConnectionString);

            foreach (var mapping in settings.Databases)
            {
                if (ct.IsCancellationRequested) break;
                await RestoreDatabaseAsync(client, settings.BackupFolderPath, mapping, log, ct);
            }

            log("All restores complete.");
        }

        private async Task RestoreDatabaseAsync(MongoClient client, string backupFolderPath, DatabaseMapping mapping, Action<string> log, CancellationToken ct)
        {
            var backupDir = Path.Combine(backupFolderPath, mapping.SourceDbName);
            var targetDb = mapping.ResolvedTargetDbName;

            log($"--- Restore DB: {mapping.SourceDbName} → {targetDb}");

            if (!Directory.Exists(backupDir))
            {
                log($"    Backup folder not found, skipping: {backupDir}");
                return;
            }

            var files = Directory.GetFiles(backupDir, "*.jsonl");
            if (files.Length == 0)
            {
                log($"    No .jsonl files found in: {backupDir}");
                return;
            }

            var db = client.GetDatabase(targetDb);

            foreach (var filePath in files)
            {
                if (ct.IsCancellationRequested) break;

                var collectionName = Path.GetFileNameWithoutExtension(filePath);

                if (mapping.Collections?.Count > 0 && !mapping.Collections.Contains(collectionName))
                {
                    log($"    Skipping: {collectionName}");
                    continue;
                }

                await RestoreCollectionAsync(db, collectionName, filePath, log, ct);
            }

            log($"--- Done DB: {targetDb}");
        }

        private async Task RestoreCollectionAsync(IMongoDatabase db, string collectionName, string filePath, Action<string> log, CancellationToken ct)
        {
            log($"  Restoring: {collectionName} from {Path.GetFileName(filePath)}");

            var collection = db.GetCollection<BsonDocument>(collectionName);
            var batch = new List<WriteModel<BsonDocument>>();
            const int batchSize = 500;
            long total = 0;

            using var reader = new StreamReader(filePath);
            string? line;

            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (ct.IsCancellationRequested) break;
                if (string.IsNullOrWhiteSpace(line)) continue;

                var doc = BsonDocument.Parse(line);
                var id = doc["_id"];
                var filter = Builders<BsonDocument>.Filter.Eq("_id", id);
                batch.Add(new ReplaceOneModel<BsonDocument>(filter, doc) { IsUpsert = true });

                if (batch.Count >= batchSize)
                {
                    await collection.BulkWriteAsync(batch, new BulkWriteOptions { IsOrdered = false }, ct);
                    total += batch.Count;
                    log($"    {collectionName}: {total} docs restored...");
                    batch.Clear();
                }
            }

            if (batch.Count > 0)
            {
                await collection.BulkWriteAsync(batch, new BulkWriteOptions { IsOrdered = false }, ct);
                total += batch.Count;
            }

            log($"  Done: {collectionName} — {total} docs restored");
        }
    }
}
