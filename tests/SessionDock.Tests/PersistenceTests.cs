using Microsoft.Data.Sqlite;
using SessionDock.Core;
using SessionDock.Infrastructure;

namespace SessionDock.Tests;

public sealed class PersistenceTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "SessionDockTests-" + Guid.NewGuid().ToString("N"));
    private readonly string path;
    public PersistenceTests() { Directory.CreateDirectory(directory); path = Path.Combine(directory, "library.db"); }
    private SqliteProfileStore Create()
    { var store = new SqliteProfileStore(path); store.Initialize(); return store; }
    private void Sql(string commandText, string? database = null)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database ?? path, Pooling = false }.ToString());
        db.Open(); using var command = db.CreateCommand(); command.CommandText = commandText; command.ExecuteNonQuery();
    }
    private static long Scalar(string database, string sql)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Pooling = false }.ToString());
        db.Open(); using var command = db.CreateCommand(); command.CommandText = sql; return Convert.ToInt64(command.ExecuteScalar());
    }
    [Theory]
    [InlineData(RdpCertificatePolicy.Strict)]
    [InlineData(RdpCertificatePolicy.Interactive)]
    public void CertificatePolicySurvivesRestart(RdpCertificatePolicy policy)
    {
        using (var store = Create()) store.SaveConnection(new() { Host = "test.invalid", CertificatePolicy = policy });
        using var reopened = Create();
        Assert.Equal(policy, Assert.Single(reopened.Load().Connections).CertificatePolicy);
    }
    [Fact]
    public void LegacyStoredProfileDefaultsToStrictAndInvalidPolicyIsRejected()
    {
        using (var store = Create()) store.SaveConnection(new() { Host = "test.invalid" });
        Sql("UPDATE connections SET payload=json_remove(payload, '$.CertificatePolicy');");
        using var reopened = Create();
        Assert.Equal(RdpCertificatePolicy.Strict, Assert.Single(reopened.Load().Connections).CertificatePolicy);
        Sql("UPDATE connections SET payload=json_set(payload, '$.CertificatePolicy', 99);");
        Assert.Throws<InvalidDataException>(() => reopened.Load());
        Assert.Throws<ArgumentException>(() => reopened.SaveConnection(new() { Host = "test.invalid", CertificatePolicy = (RdpCertificatePolicy)99 }));
    }
    [Fact] public void NormalFirstRunIsEmptyAndHasReferencePresets()
    {
        using var store = Create(); var library = store.Load();
        Assert.Empty(library.Connections); Assert.Empty(library.Credentials); Assert.Empty(library.Gateways);
        Assert.Equal(Group.DefaultId, Assert.Single(library.Groups).Id); Assert.Equal(23, library.Resolutions.Count);
        Assert.False(library.Settings.ScreenshotThumbnails);
    }
    [Fact] public void ProfilesAndViewSettingsSurviveFreshStoreInstance()
    {
        var connection = new ConnectionProfile { Host = "pc.example.invalid", FriendlyName = "Testing", Favorite = true, Port = 3399, AdminSession = true, Display = new() { Width = 2560, Height = 1440, AutomaticResolution = false }, Input = new() { KeyboardRouting = KeyboardRouting.Local } };
        using (var store = Create())
        {
            store.SaveConnection(connection);
            store.SaveSettings(new() { View = LibraryView.List, Sort = LibrarySort.Created, SortDescending = true, GroupConnections = false, Theme = AppTheme.Light, CardSize = CardSize.Large });
        }
        using var reopened = Create(); var library = reopened.Load(); var loaded = Assert.Single(library.Connections);
        Assert.Equal(connection.Id, loaded.Id); Assert.Equal(connection.Endpoint, loaded.Endpoint); Assert.Equal(connection.Display, loaded.Display);
        Assert.True(loaded.Favorite); Assert.True(loaded.AdminSession); Assert.Equal(connection.Input, loaded.Input);
        Assert.Equal(LibraryView.List, library.Settings.View); Assert.Equal(LibrarySort.Created, library.Settings.Sort); Assert.True(library.Settings.SortDescending); Assert.False(library.Settings.GroupConnections);
    }
    [Fact] public void MigratesVersionOneAndCreatesRecoverablePriorSchemaBackup()
    {
        using (var store = Create()) store.SaveConnection(new() { Host = "pc.example.invalid" });
        Sql("DROP TABLE thumbnails; DROP INDEX ix_connections_group; DROP INDEX ix_connections_credential; DROP INDEX ix_connections_gateway; PRAGMA user_version=1;");
        using var migrated = Create(); Assert.Single(migrated.Load().Connections);
        Assert.Equal(2, Scalar(path, "PRAGMA user_version;"));
        Assert.Equal(1, Scalar(path, "SELECT count(*) FROM sqlite_master WHERE name='thumbnails';"));
        var backup = Assert.Single(Directory.GetFiles(directory, "*.bak"));
        Assert.Equal(1, Scalar(backup, "PRAGMA user_version;")); Assert.Equal(1, Scalar(backup, "SELECT count(*) FROM connections;"));
    }
    [Fact] public void RefusesFutureSchemaWithoutRewritingIt()
    {
        using (var store = Create()) store.SaveConnection(new() { Host = "pc.example.invalid" });
        Sql("PRAGMA user_version=987;");
        using var future = new SqliteProfileStore(path);
        Assert.Throws<InvalidDataException>(() => future.Initialize());
        Assert.Equal(987, Scalar(path, "PRAGMA user_version;")); Assert.Equal(1, Scalar(path, "SELECT count(*) FROM connections;"));
    }
    [Fact] public void ReviewedImportedPcAndGatewaySaveTogether()
    {
        using var store = Create();
        var gateway = new GatewayProfile { Label = "Imported gateway", Host = "gateway.example.invalid" };
        var connection = new ConnectionProfile { Host = "pc.example.invalid", GatewayId = gateway.Id };
        store.SaveConnectionWithGateway(connection, gateway);
        using var reopened = Create(); var library = reopened.Load();
        Assert.Equal(gateway.Id, Assert.Single(library.Gateways).Id);
        Assert.Equal(gateway.Id, Assert.Single(library.Connections).GatewayId);
    }
    [Fact] public void FailedImportedPcDoesNotLeaveAnOrphanGateway()
    {
        using var store = Create();
        var gateway = new GatewayProfile { Label = "Staged gateway", Host = "gateway.example.invalid" };
        var connection = new ConnectionProfile { Host = "pc.example.invalid", GatewayId = gateway.Id, GroupId = Guid.NewGuid() };
        Assert.Throws<SqliteException>(() => store.SaveConnectionWithGateway(connection, gateway));
        using var reopened = Create(); var library = reopened.Load();
        Assert.Empty(library.Connections); Assert.Empty(library.Gateways);
    }
    [Fact] public void ForeignKeyFailureRollsBackProfileEdit()
    {
        using var store = Create(); var profile = new ConnectionProfile { Host = "pc.example.invalid" }; store.SaveConnection(profile);
        var invalid = profile.DeepClone(); invalid.CredentialId = Guid.NewGuid(); invalid.FriendlyName = "Must not persist";
        Assert.Throws<SqliteException>(() => store.SaveConnection(invalid));
        var loaded = Assert.Single(store.Load().Connections); Assert.Null(loaded.CredentialId); Assert.Empty(loaded.FriendlyName);
    }
    [Fact] public void GroupOrderIsAtomicAndKeepsSavedDevicesFirst()
    {
        using var store = Create();
        var a = new Group { Name = "Alpha" };
        var b = new Group { Name = "Bravo" };
        store.SaveGroup(a);
        store.SaveGroup(b);
        var original = new[] { Group.DefaultId, a.Id, b.Id };
        Assert.Throws<ArgumentException>(() => store.SaveGroupOrder([a.Id, Group.DefaultId, b.Id]));
        Assert.Throws<ArgumentException>(() => store.SaveGroupOrder([Group.DefaultId, a.Id, a.Id]));
        Assert.Throws<InvalidOperationException>(() => store.SaveGroupOrder([Group.DefaultId, Guid.NewGuid(), b.Id]));
        Assert.Throws<InvalidOperationException>(() => store.SaveGroupOrder([Group.DefaultId, a.Id]));
        Sql("CREATE TRIGGER stop_move BEFORE UPDATE ON groups WHEN NEW.name='Alpha' BEGIN SELECT RAISE(ABORT,'offline'); END;");
        Assert.Throws<SqliteException>(() => store.SaveGroupOrder([Group.DefaultId, b.Id, a.Id]));
        Assert.Equal(original, store.Load().Groups.Select(g => g.Id));
        Assert.Equal([0,1,2], store.Load().Groups.Select(g => g.Order));
        Sql("DROP TRIGGER stop_move;");
        store.SaveGroupOrder([Group.DefaultId, b.Id, a.Id]);
        using var reopened = Create();
        Assert.Equal(new[] { Group.DefaultId, b.Id, a.Id }, reopened.Load().Groups.Select(g => g.Id));
        reopened.DeleteGroup(b.Id);
        reopened.SaveGroup(new Group { Name = "Another" });
        Assert.Equal(new[] { "Saved Devices", "Alpha", "Another" }, reopened.Load().Groups.Select(g => g.Name));
    }
    [Fact] public void DuplicateNonAsciiNamesDoNotBreakFutureLibraryLoads()
    {
        using var store = Create();
        var group = new Group { Name = "Équipe" };
        store.SaveGroup(group);
        Assert.Throws<ArgumentException>(() => store.SaveGroup(new Group { Name = " équipe " }));
        store.SaveGroup(group with { Name = "ÉQUIPE", Order = 1 });
        Assert.Equal("ÉQUIPE", store.Load().Groups.Last().Name);
    }
    [Fact] public void GroupDeletionRehomesProfilesAcrossRestart()
    {
        using var store = Create(); var group = new Group { Name = "Testing" }; store.SaveGroup(group);
        store.SaveConnection(new() { Host = "pc.example.invalid", GroupId = group.Id }); store.DeleteGroup(group.Id);
        using var reopened = Create(); var library = reopened.Load();
        Assert.Equal(Group.DefaultId, Assert.Single(library.Connections).GroupId); Assert.Single(library.Groups);
        Assert.Throws<InvalidOperationException>(() => store.DeleteGroup(Group.DefaultId));
    }
    [Fact] public void RemovingSharedProfilesClearsReferencesInDatabasePayloadView()
    {
        using var store = Create(); var credential = new CredentialProfile { Label = "Test account", Username = @"DOMAIN\test" }; store.SaveCredential(credential);
        var gateway = new GatewayProfile { Label = "Test gateway", Host = "gateway.example.invalid", CredentialId = credential.Id }; store.SaveGateway(gateway);
        store.SaveConnection(new() { Host = "pc.example.invalid", CredentialId = credential.Id, GatewayId = gateway.Id, GatewayBypass = true });
        store.DeleteCredential(credential.Id);
        var afterCredential = store.Load(); Assert.Null(Assert.Single(afterCredential.Connections).CredentialId); Assert.Null(Assert.Single(afterCredential.Gateways).CredentialId);
        store.DeleteGateway(gateway.Id);
        var pc = Assert.Single(store.Load().Connections);
        Assert.Null(pc.GatewayId);
        Assert.False(pc.GatewayBypass);
    }
    [Fact] public void StaleProfileSaveCannotEraseOrRollBackActualLoginTimestamp()
    {
        using var store = Create(); var profile = new ConnectionProfile { Host = "pc.example.invalid" }; store.SaveConnection(profile);
        var at = DateTimeOffset.Parse("2026-10-14T12:00:00Z"); store.MarkConnected(profile.Id, at);
        profile.FriendlyName = "Edited while connected"; store.SaveConnection(profile);
        Assert.Equal(at, Assert.Single(store.Load().Connections).LastConnectedAt);
        profile.LastConnectedAt = at.AddHours(-1); store.SaveConnection(profile); store.MarkConnected(profile.Id, at.AddMinutes(-1));
        Assert.Equal(at, Assert.Single(store.Load().Connections).LastConnectedAt);
        store.MarkConnected(profile.Id, at.AddMinutes(1)); Assert.Equal(at.AddMinutes(1), Assert.Single(store.Load().Connections).LastConnectedAt);
    }
    [Fact] public void SettingsValidationFailureLeavesPreviousSettingsIntact()
    {
        using var store = Create(); store.SaveSettings(new() { View = LibraryView.List });
        Assert.Throws<ArgumentException>(() => store.SaveSettings(new() { View = (LibraryView)999 }));
        Assert.Equal(LibraryView.List, store.Load().Settings.View);
    }
    [Fact] public void BackupCanBeOpenedAndContainsNoSecretColumn()
    {
        using var store = Create(); store.SaveConnection(new() { Host = "pc.example.invalid" });
        var backup = Path.Combine(directory, "backup.db"); store.CreateBackup(backup);
        using var restored = new SqliteProfileStore(backup); restored.Initialize(); Assert.Single(restored.Load().Connections);
        Assert.Equal(0, Scalar(backup, "SELECT count(*) FROM pragma_table_info('credentials') WHERE lower(name) LIKE '%password%' OR lower(name) LIKE '%secret%';"));
        Assert.Throws<ArgumentException>(() => store.CreateBackup(path)); Assert.Throws<IOException>(() => store.CreateBackup(backup));
    }
    [Fact] public void BackupReviewIsReadOnlyAndIsolatesCredentialsAndSharingRequests()
    {
        using var store = Create();
        var credential = new CredentialProfile { Label = "Shared", Username = "test" };
        store.SaveCredential(credential);
        var gateway = new GatewayProfile { Label = "Gateway", Host = "gateway.invalid", CredentialId = credential.Id };
        store.SaveGateway(gateway);
        var pc = new ConnectionProfile { Host = "test.invalid", GatewayId = gateway.Id, CredentialId = credential.Id,
            Redirection = new() { Microphone = true } };
        store.SaveConnection(pc);
        store.SaveSettings(new() { ScreenshotThumbnails = true, TrayEnabled = true, NewVersionNotices = true });
        string backup = Path.Combine(directory, "backup #1.db");
        store.CreateBackup(backup);
        // Prior releases can leave a WAL-format header on a closed, standalone file.
        Sql("PRAGMA journal_mode=WAL;", backup);
        byte[] bytes = File.ReadAllBytes(backup);
        store.DeleteConnection(pc.Id);
        var review = store.ReadBackupForReview(backup);
        Assert.Equal(bytes, File.ReadAllBytes(backup));
        Assert.Single(Directory.GetFiles(directory, "backup*"));
        Assert.Empty(store.Load().Connections);
        Assert.Equal(credential.Id, Assert.Single(store.Load().Credentials).Id);
        var newId = Assert.Single(review.Credentials).Id;
        Assert.NotEqual(credential.Id, newId);
        Assert.Equal(newId, Assert.Single(review.Connections).CredentialId);
        Assert.Equal(newId, Assert.Single(review.Gateways).CredentialId);
        Assert.False(review.Settings.ScreenshotThumbnails || review.Settings.TrayEnabled || review.Settings.NewVersionNotices);
        string json = ProfileExportCodec.Export(review);
        Assert.False(Assert.Single(ProfileExportCodec.Import(json).Connections).Redirection.Microphone);
        Assert.True(Assert.Single(ProfileExportCodec.Import(json, approveRedirection: true).Connections).Redirection.Microphone);
    }

    [Theory]
    [InlineData("PRAGMA user_version=987;")]
    [InlineData("PRAGMA user_version=1;")]
    [InlineData("DROP TABLE thumbnails;")]
    [InlineData("ALTER TABLE credentials ADD COLUMN secret TEXT;")]
    [InlineData("CREATE VIEW extra AS SELECT * FROM groups;")]
    [InlineData("CREATE TRIGGER extra AFTER INSERT ON groups BEGIN SELECT 1; END;")]
    [InlineData("UPDATE settings SET payload='{' WHERE id=1;")]
    [InlineData("UPDATE connections SET payload=json_set(payload,'$.Port',65536);")]
    [InlineData("UPDATE connections SET payload=json_set(payload,'$.Unexpected',1);")]
    [InlineData("UPDATE connections SET id='00000000-0000-0000-0000-000000000000';")]
    public void RejectsIncompatibleBackupsWithoutRepairOrReplacement(string mutation)
    {
        using var store = Create();
        store.SaveConnection(new() { Host = "test.invalid" });
        string backup = Path.Combine(directory, "backup.db");
        store.CreateBackup(backup);
        Sql(mutation, backup);
        byte[] bytes = File.ReadAllBytes(backup);
        Assert.Throws<InvalidDataException>(() => store.ReadBackupForReview(backup));
        Assert.Equal(bytes, File.ReadAllBytes(backup));
        Assert.Equal("test.invalid", Assert.Single(store.Load().Connections).Host);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool CreateHardLink(string newLink, string existingFile, IntPtr attributes);

    [Fact] public void RefusesActiveOversizedLinkedAndIncompleteDatabaseFiles()
    {
        using var store = Create();
        string backup = Path.Combine(directory, "backup.db");
        Assert.Throws<InvalidDataException>(() => store.ReadBackupForReview(path));
        Assert.Throws<ArgumentException>(() => store.CreateBackup(path + "-wal"));
        Assert.Throws<InvalidDataException>(() => store.ReadBackupForReview(backup));
        Assert.False(File.Exists(backup));
        using (var file = File.Create(backup)) file.SetLength(32 * 1024 * 1024 + 1);
        Assert.Throws<InvalidDataException>(() => store.ReadBackupForReview(backup));
        File.WriteAllBytes(backup, new byte[4096]);
        Assert.Throws<InvalidDataException>(() => store.ReadBackupForReview(backup));
        File.Delete(backup);
        store.CreateBackup(backup);
        string link = Path.Combine(directory, "alias.db");
        // A hard link needs no special privilege on Windows NTFS.
        if (OperatingSystem.IsWindows()) Assert.True(CreateHardLink(link, backup, IntPtr.Zero));
        else File.CreateSymbolicLink(link, backup);
        Assert.Throws<InvalidDataException>(() => store.ReadBackupForReview(link));
        File.Delete(link);
        File.WriteAllText(backup + "-wal", "not a real WAL");
        Assert.Throws<InvalidDataException>(() => store.ReadBackupForReview(backup));
        Assert.Equal("not a real WAL", File.ReadAllText(backup + "-wal"));
    }

    [Fact] public void BackupFailureLeavesNoPartialOutputOrOverwrittenFile()
    {
        using var store = Create();
        string backup = Path.Combine(directory, "backup.db");
        File.WriteAllText(backup, "existing data");
        Assert.Throws<IOException>(() => store.CreateBackup(backup));
        Assert.Equal("existing data", File.ReadAllText(backup));
        File.Delete(backup);
        File.WriteAllText(path, "invalid source");
        Assert.Throws<SqliteException>(() => store.CreateBackup(backup));
        Assert.False(File.Exists(backup));
        Assert.Empty(Directory.GetFiles(directory, ".sessiondock-*"));
    }
    [Fact] public void InvalidReplacementDoesNotDeleteCurrentLibrary()
    {
        using var store = Create(); store.SaveConnection(new() { Host = "pc.example.invalid" });
        var invalid = new LibrarySnapshot { Connections = [new() { Host = "new.example.invalid", GroupId = Guid.NewGuid() }] };
        Assert.Throws<ArgumentException>(() => store.ReplaceLibrary(invalid));
        Assert.Equal("pc.example.invalid", Assert.Single(store.Load().Connections).Host);
    }
    public void Dispose() { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }
}
