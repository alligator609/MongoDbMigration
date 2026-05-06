using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;
using MongoMigrationTool.Settings;
using System.IO;

namespace MongoMigrationTool.Services
{
    public class MongoBackupService
    {
        public async Task BackupAsync(MongoMigrationSettings settings, Action<string> log, CancellationToken ct = default)
        {
            var databases = settings.Databases;
            if (databases == null || databases.Count == 0)
            {
                log("No databases configured.");
                return;
            }

            log($"Starting backup of {databases.Count} database(s) | Source: {settings.SourceConnectionString}");

            var client = new MongoClient(settings.SourceConnectionString);

            foreach (var mapping in settings.Databases)
            {
                if (ct.IsCancellationRequested) break;
                await BackupDatabaseAsync(client, settings.BackupFolderPath, mapping, log, ct);
            }

            log($"All backups complete. Root folder: {settings.BackupFolderPath}");
        }

        private async Task BackupDatabaseAsync(MongoClient client, string backupFolderPath, DatabaseMapping mapping, Action<string> log, CancellationToken ct)
        {
            log($"--- Backup DB: {mapping.SourceDbName}");

            var db = client.GetDatabase(mapping.SourceDbName);

            List<string> collections;
            if (mapping.Collections?.Count > 0)
            {
                collections = mapping.Collections;
            }
            else
            {
                var namesCursor = await db.ListCollectionNamesAsync(cancellationToken: ct);
                collections = await namesCursor.ToListAsync(ct);
            }

            log($"    Collections: {string.Join(", ", collections)}");

            var outputDir = Path.Combine(backupFolderPath, mapping.SourceDbName);
            Directory.CreateDirectory(outputDir);

            foreach (var collectionName in collections)
            {
                if (ct.IsCancellationRequested) break;
                await BackupCollectionAsync(db, collectionName, outputDir, log, ct);
            }

            log($"--- Done DB: {mapping.SourceDbName} → {outputDir}");
        }

        private async Task BackupCollectionAsync(IMongoDatabase db, string collectionName, string outputDir, Action<string> log, CancellationToken ct)
        {
            log($"  Backing up: {collectionName}");

            var collection = db.GetCollection<BsonDocument>(collectionName);
            var filePath = Path.Combine(outputDir, $"{collectionName}.jsonl");
            var jsonWriterSettings = new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson };

            await using var writer = new StreamWriter(filePath, append: false, System.Text.Encoding.UTF8, bufferSize: 65536);
            long count = 0;

            using var cursor = await collection.FindAsync(
                Builders<BsonDocument>.Filter.Empty,
                new FindOptions<BsonDocument> { BatchSize = 2000, NoCursorTimeout = true },
                ct
            );

            while (await cursor.MoveNextAsync(ct))
            {
                foreach (var doc in cursor.Current)
                {
                    await writer.WriteLineAsync(doc.ToJson(jsonWriterSettings));
                    count++;
                }

                if (count % 10000 == 0 && count > 0)
                    log($"    {collectionName}: {count} docs written...");
            }

            log($"  Done: {collectionName} — {count} docs → {Path.GetFileName(filePath)}");
        }
    }
}
