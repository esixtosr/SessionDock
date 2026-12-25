global using System.IO;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Runtime.InteropServices;
using SessionDock.Core;
using SessionDock.Infrastructure;
using SessionDock.Rdp.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows()) { Console.Error.WriteLine("Windows is required. No engine test was run."); return 2; }
        // A seeding request, even a malformed one, must never run the vault or control probes.
        if (args is ["--seed-library", var path]) return SeedLibrary(path);
        if (args.Length != 0 && args is not ["--report", _])
        {
            Console.Error.WriteLine("Expected --report <file> or --seed-library <empty test directory>.");
            return 2;
        }
        ApplicationConfiguration.Initialize();
        var vaultResult = VaultProbe.Run();
        bool vaultPassed = vaultResult.RoundTripPassed && vaultResult.DeletionVerified;
        Console.WriteLine(vaultPassed ? "PASS: temporary app-owned Credential Manager item round-tripped and was deleted." : $"FAIL: credential round-trip or deletion failed; HRESULT={vaultResult.ErrorCode}, cleanup HRESULT={vaultResult.CleanupErrorCode}.");
        bool previewPassed = PreviewProbe.Run();
        bool compositorPassed = WindowCaptureProbe.Run();
        bool wpfPassed = WpfHostProbe.Run();
        int exitCode = vaultPassed && previewPassed && compositorPassed && wpfPassed ? 0 : 1;
        var reportPath = args.Length == 2 && args[0] == "--report" ? Path.GetFullPath(args[1]) : null;
        object? report = null;
        using var window = new Form { Text = "SessionDock installed-control activation probe — no connection", Width = 1000, Height = 550 };
        RdpSessionControl? first = null, second = null;
        try
        {
            first = new RdpSessionControl();
            second = new RdpSessionControl();
            ((ISupportInitialize)first).BeginInit();
            ((ISupportInitialize)second).BeginInit();
            var split = new SplitContainer { Dock = DockStyle.Fill, Width = 980, SplitterDistance = 480 };
            split.Panel1.Controls.Add(first);
            split.Panel2.Controls.Add(second);
            window.Controls.Add(split);
            ((ISupportInitialize)first).EndInit();
            ((ISupportInitialize)second).EndInit();
            window.Shown += (_, _) =>
            {
                if (first.ControlVersion == "Not activated" || second.ControlVersion == "Not activated") { exitCode = 1; Console.Error.WriteLine("FAIL: a control was not activated."); }
                else
                {
                    Console.WriteLine($"OS: {Environment.OSVersion.VersionString}");
                    Console.WriteLine($"Control: {first.ControlVersion}; second independent control: {second.ControlVersion}");
                    Console.WriteLine("PASS: two STA-hosted ActiveX controls created. No network, login, redirection, resize, or package test was performed.");
                    var optionProbe = first.ProbeOptionMappings();
                    bool mappingsPassed = optionProbe.All(x => x.Accepted);
                    foreach (var failed in optionProbe.Where(x => !x.Accepted))
                        Console.Error.WriteLine($"FAIL: RDP option {failed.Target}.{failed.Member}; HRESULT 0x{failed.ErrorCode:X8}.");
                    if (!mappingsPassed) exitCode = 1;
                    Console.WriteLine(mappingsPassed ? "PASS: all preconnection option setters accepted. No connection was attempted; remote effects remain unverified." : "FAIL: a preconnection option setter was rejected. No connection was attempted.");
                    report = new { schemaVersion = 1, generatedUtc = DateTimeOffset.UtcNow, os = Environment.OSVersion.VersionString, architecture = RuntimeInformation.ProcessArchitecture.ToString(), controlVersion = first.ControlVersion, secondControlVersion = second.ControlVersion, activation = "Passed", optionMapping = mappingsPassed ? "Passed" : "Failed", optionProbe, realLogin = "Not tested", networkAccess = false, wpfReactivation = wpfPassed ? "Passed" : "Failed", syntheticPreview = previewPassed ? "Passed" : "Failed", compositorPreview = compositorPassed ? "Passed" : "Failed", credentialVault = vaultResult, capabilities = first.GetCapabilityReport() };
                }
                window.BeginInvoke(window.Close);
            };
            Application.Run(window);
            // Parent close may release ActiveX before derived Dispose. These must be safe no-ops.
            first.Disconnect();
            second.Disconnect();
            first.Dispose();
            second.Dispose();
            first.Dispose();
            second.Dispose();
            Console.WriteLine("PASS: parent close followed by repeated disconnect and disposal completed.");
        }
        catch (Exception ex) { Console.Error.WriteLine($"FAIL: control activation failed, HRESULT 0x{ex.HResult:X8}. No real-session test was performed."); exitCode = 1; }
        finally { first?.Dispose(); second?.Dispose(); }
        if (reportPath is not null)
        {
            report ??= new { schemaVersion = 1, generatedUtc = DateTimeOffset.UtcNow, os = Environment.OSVersion.VersionString, activation = "Failed", realLogin = "Not tested", networkAccess = false, wpfReactivation = wpfPassed ? "Passed" : "Failed", syntheticPreview = previewPassed ? "Passed" : "Failed", compositorPreview = compositorPassed ? "Passed" : "Failed", credentialVault = vaultResult };
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
            var options = new JsonSerializerOptions { WriteIndented = true }; options.Converters.Add(new JsonStringEnumConverter());
            File.WriteAllText(reportPath, JsonSerializer.Serialize(report, options));
            Console.WriteLine("Local capability report written. It contains no destination or account values.");
        }
        return exitCode;
    }

    private static int SeedLibrary(string path)
    {
        const string prefix = "SessionDock-UiTest-";
        var folder = new DirectoryInfo(path);
        var temp = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!Path.IsPathFullyQualified(path) || !string.Equals(folder.Parent?.FullName, temp, StringComparison.OrdinalIgnoreCase)
            || !folder.Name.StartsWith(prefix, StringComparison.Ordinal) || folder.Name.Length != prefix.Length + 32
            || !Guid.TryParseExact(folder.Name[prefix.Length..], "N", out _) || !folder.Exists)
            throw new ArgumentException("Expected an empty SessionDock-UiTest-<guid> directory directly under TEMP.");
        for (DirectoryInfo? part = folder; part != null; part = part.Parent)
            if ((part.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new ArgumentException("Test storage cannot traverse directory links.");
        if (folder.EnumerateFileSystemInfos().Any()) throw new IOException("Test storage must be empty.");

        var database = Path.Combine(folder.FullName, "library.db");
        using (File.Open(database, FileMode.CreateNew)) { }
        using var store = new SqliteProfileStore(database);
        store.Initialize();
        var library = new LibrarySnapshot();
        for (int i = 1; i <= 1000; i++)
            library.Connections.Add(new ConnectionProfile { Host = $"lab-{i:D4}.invalid", FriendlyName = $"Lab PC {i:D4}" });
        store.ReplaceLibrary(library);
        var saved = store.Load();
        if (saved.Connections.Count != 1000 || saved.Credentials.Count != 0 || saved.Gateways.Count != 0)
            throw new InvalidDataException("The synthetic library did not round-trip.");
        Console.WriteLine(folder.FullName);
        return 0;
    }
}
