using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using DesktopGridfinity.Core.Services;
using Microsoft.Win32;

namespace DesktopGridfinity.Setup;

public sealed record InstallOptions(
    string InstallDirectory,
    bool InstallMissingRuntime,
    bool StartWithWindows,
    bool CreateStartMenuShortcut,
    bool LaunchAfterInstall);

public static class SetupEngine
{
    private const string AppName = "DesktopGridfinity";
    private const string LegacyAppName = "DesktopFences";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DesktopGridfinity";
    private const string DotNet8RuntimeUrl = "https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe";

    public static string AppVersion =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "2.0.0";

    public static string DefaultInstallDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);

    public static string UserDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName);

    public static bool HasEmbeddedPayload() =>
        Assembly.GetExecutingAssembly().GetManifestResourceInfo("app-payload.zip") is not null;

    public static int CountStoredDesktopItems()
    {
        var itemsDir = Path.Combine(UserDataDirectory, "Items");
        if (!Directory.Exists(itemsDir))
            return 0;

        try
        {
            return Directory.EnumerateFileSystemEntries(itemsDir, "*", SearchOption.AllDirectories).Count();
        }
        catch
        {
            return 0;
        }
    }

    public static bool IsDotNet8DesktopRuntimeInstalled()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App");
            if (key is not null && key.GetValueNames().Any(n => n.StartsWith("8.", StringComparison.Ordinal)))
                return true;
        }
        catch
        {
        }

        try
        {
            var psi = new ProcessStartInfo("dotnet", "--list-runtimes")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            var output = proc?.StandardOutput.ReadToEnd() ?? string.Empty;
            proc?.WaitForExit(3000);
            if (output.Contains("Microsoft.WindowsDesktop.App 8.", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        catch
        {
        }

        return false;
    }

    /// <summary>Installs or upgrades. Returns a note for the user when a non-essential step could not be done.</summary>
    public static async Task<string?> InstallAsync(
        InstallOptions options,
        IProgress<(int Percent, string Status)> progress,
        CancellationToken cancellationToken)
    {
        if (!HasEmbeddedPayload())
            throw new InvalidOperationException("Installer payload (app-payload.zip) is missing. Build the release installer via scripts/Build-Installer.ps1.");

        if (options.InstallMissingRuntime && !IsDotNet8DesktopRuntimeInstalled())
        {
            progress.Report((10, "Installing .NET 8 Desktop Runtime..."));
            var installed = await InstallDotNet8RuntimeAsync(progress, cancellationToken);
            if (!installed)
                throw new InvalidOperationException("Could not automatically install .NET 8 Desktop Runtime. Please install it from https://dotnet.microsoft.com/download/dotnet/8.0");
        }

        progress.Report((40, "Stopping any running DesktopGridfinity instances..."));
        StopRunningProcesses();
        CleanupLegacyEntries(options.InstallDirectory);
        await Task.Delay(300, cancellationToken);

        progress.Report((55, $"Extracting DesktopGridfinity v{AppVersion} to {options.InstallDirectory}..."));
        Directory.CreateDirectory(options.InstallDirectory);
        // Files left read-only (by a sync/backup tool, antivirus or a copy from read-only media) can't be overwritten.
        InstallFiles.ClearBlockingAttributes(options.InstallDirectory);

        await Task.Run(() =>
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app-payload.zip")
                ?? throw new InvalidOperationException("Embedded app-payload.zip stream could not be opened.");
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            archive.ExtractToDirectory(options.InstallDirectory, overwriteFiles: true);
        }, cancellationToken);

        progress.Report((80, "Registering uninstaller & shortcuts..."));
        var exePath = Path.Combine(options.InstallDirectory, "DesktopGridfinity.exe");
        var selfExe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
        var installedSetupExe = Path.Combine(options.InstallDirectory, "DesktopGridfinity-Setup.exe");
        string? note = null;
        if (!string.IsNullOrWhiteSpace(selfExe) &&
            File.Exists(selfExe) &&
            !string.Equals(Path.GetFullPath(selfExe), Path.GetFullPath(installedSetupExe), StringComparison.OrdinalIgnoreCase))
        {
            // The installed copy is only used for Modify/Uninstall, so a failure here must not fail the upgrade.
            if (InstallFiles.ReplaceFile(selfExe, installedSetupExe) == ReplaceResult.Failed)
            {
                note = File.Exists(installedSetupExe)
                    ? "The uninstaller in the install folder could not be updated, so the previous one is kept. It still uninstalls normally."
                    : "The uninstaller could not be copied to the install folder. To uninstall later, run this setup program again.";
            }
        }

        ConfigureStartup(exePath, options.StartWithWindows);

        if (options.CreateStartMenuShortcut)
            CreateStartMenuShortcut(exePath, options.InstallDirectory);

        RegisterAppsAndFeaturesUninstaller(options.InstallDirectory, exePath, installedSetupExe);

        if (options.LaunchAfterInstall && File.Exists(exePath))
        {
            progress.Report((95, "Launching DesktopGridfinity..."));
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = options.InstallDirectory,
                UseShellExecute = true
            });
        }

        progress.Report((100, "Installation complete."));
        return note;
    }

    public static async Task<string?> UninstallAsync(
        bool restoreMovedDesktopItems,
        bool removeUserData,
        IProgress<(int Percent, string Status)> progress)
    {
        progress.Report((15, "Stopping DesktopGridfinity..."));
        StopRunningProcesses();
        await Task.Delay(350);

        var installDir = ResolveInstalledDirectory();

        if (restoreMovedDesktopItems)
        {
            progress.Report((30, "Restoring moved Desktop items..."));
            RestoreMovedDesktopItemsFromConfig();
        }

        progress.Report((50, "Removing startup & registry entries..."));
        CleanupLegacyEntries(installDir);
        using (var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true))
            runKey?.DeleteValue(AppName, throwOnMissingValue: false);

        Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, throwOnMissingSubKey: false);

        progress.Report((70, "Removing Start Menu shortcut..."));
        var shortcutPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft", "Windows", "Start Menu", "Programs", "DesktopGridfinity.lnk");
        if (File.Exists(shortcutPath))
            File.Delete(shortcutPath);

        if (removeUserData && Directory.Exists(UserDataDirectory))
        {
            progress.Report((85, "Removing saved layouts and settings..."));
            Directory.Delete(UserDataDirectory, recursive: true);
        }

        progress.Report((100, "DesktopGridfinity has been uninstalled."));
        return Directory.Exists(installDir) ? installDir : null;
    }

    public static void ScheduleFolderCleanupAfterExit(string? installDir)
    {
        if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
            return;

        // Retry loop runs after setup exits so self-deletion never races with the open UI
        var command = $"/c for /L %i in (1,1,12) do @(rmdir /s /q \"{installDir}\" >nul 2>&1 & if not exist \"{installDir}\" exit /b 0 & ping 127.0.0.1 -n 2 >nul)";
        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = command,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            UseShellExecute = false
        });
    }

    private static string ResolveInstalledDirectory()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallKeyPath);
            if (key?.GetValue("InstallLocation") is string regDir && !string.IsNullOrWhiteSpace(regDir))
                return regDir;
        }
        catch
        {
        }

        var currentDir = Path.GetDirectoryName(Environment.ProcessPath);
        if (!string.IsNullOrWhiteSpace(currentDir) && File.Exists(Path.Combine(currentDir, "DesktopGridfinity.exe")))
            return currentDir;

        return DefaultInstallDirectory;
    }

    private static void RestoreMovedDesktopItemsFromConfig()
    {
        var configPath = Path.Combine(UserDataDirectory, "config.json");
        if (!File.Exists(configPath))
            return;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(configPath));
            if (!doc.RootElement.TryGetProperty("gridfinities", out var gridfinities))
                return;

            foreach (var g in gridfinities.EnumerateArray())
            {
                if (!g.TryGetProperty("tabs", out var tabs))
                    continue;

                foreach (var tab in tabs.EnumerateArray())
                {
                    if (!tab.TryGetProperty("items", out var items))
                        continue;

                    foreach (var item in items.EnumerateArray())
                    {
                        var targetPath = item.TryGetProperty("targetPath", out var tp) ? tp.GetString() : null;
                        var origPath = item.TryGetProperty("originalDesktopPath", out var op) ? op.GetString() : null;
                        var isFolder = item.TryGetProperty("isFolder", out var ifProp) && ifProp.GetBoolean();

                        if (string.IsNullOrWhiteSpace(targetPath) || string.IsNullOrWhiteSpace(origPath))
                            continue;

                        var destDir = Path.GetDirectoryName(origPath);
                        if (string.IsNullOrWhiteSpace(destDir))
                            continue;

                        Directory.CreateDirectory(destDir);
                        var dest = GetUniquePath(destDir, Path.GetFileName(origPath.TrimEnd(Path.DirectorySeparatorChar)));

                        try
                        {
                            if (isFolder && Directory.Exists(targetPath))
                                Directory.Move(targetPath, dest);
                            else if (!isFolder && File.Exists(targetPath))
                                File.Move(targetPath, dest);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }
        catch
        {
        }
    }

    private static string GetUniquePath(string dir, string name)
    {
        var candidate = Path.Combine(dir, name);
        if (!File.Exists(candidate) && !Directory.Exists(candidate))
            return candidate;

        var stem = Path.GetFileNameWithoutExtension(name);
        var ext = Path.GetExtension(name);
        for (var i = 2; i < 1000; i++)
        {
            var next = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(next) && !Directory.Exists(next))
                return next;
        }
        return Path.Combine(dir, $"{stem}_{Guid.NewGuid():N}{ext}");
    }

    private static async Task<bool> InstallDotNet8RuntimeAsync(
        IProgress<(int Percent, string Status)> progress,
        CancellationToken cancellationToken)
    {
        try
        {
            var wingetPsi = new ProcessStartInfo("winget",
                "install --id Microsoft.DotNet.DesktopRuntime.8 -e --accept-package-agreements --accept-source-agreements")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var wingetProc = Process.Start(wingetPsi);
            if (wingetProc is not null)
            {
                await wingetProc.WaitForExitAsync(cancellationToken);
                if (wingetProc.ExitCode == 0 && IsDotNet8DesktopRuntimeInstalled())
                    return true;
            }
        }
        catch
        {
        }

        progress.Report((22, "Downloading official Microsoft .NET 8 Desktop Runtime..."));
        var tempInstaller = Path.Combine(Path.GetTempPath(), $"windowsdesktop-runtime-8-win-x64-{Guid.NewGuid():N}.exe");
        try
        {
            using var http = new HttpClient();
            await using var netStream = await http.GetStreamAsync(DotNet8RuntimeUrl, cancellationToken);
            await using (var fileStream = File.Create(tempInstaller))
                await netStream.CopyToAsync(fileStream, cancellationToken);

            progress.Report((28, "Verifying Microsoft Authenticode signature..."));
            if (!VerifyMicrosoftSignature(tempInstaller))
                throw new InvalidOperationException("Downloaded runtime installer failed Microsoft Authenticode signature verification.");

            progress.Report((32, "Running Microsoft .NET 8 Desktop Runtime setup..."));
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = tempInstaller,
                Arguments = "/install /passive /norestart",
                UseShellExecute = true
            });
            if (proc is not null)
            {
                await proc.WaitForExitAsync(cancellationToken);
                return proc.ExitCode is 0 or 3010;
            }
        }
        finally
        {
            if (File.Exists(tempInstaller))
                try { File.Delete(tempInstaller); } catch { }
        }

        return false;
    }

    private static bool VerifyMicrosoftSignature(string filePath)
    {
        try
        {
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                pcwszFilePath = filePath
            };
            var filePtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
            try
            {
                Marshal.StructureToPtr(fileInfo, filePtr, false);
                var data = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                    dwUIChoice = 2, // WTD_UI_NONE
                    fdwRevocationChecks = 0,
                    dwUnionChoice = 1, // WTD_CHOICE_FILE
                    pFile = filePtr,
                    dwStateAction = 0
                };
                var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                var status = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
                if (status != 0)
                    return false;
            }
            finally
            {
                Marshal.FreeHGlobal(filePtr);
            }

            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(filePath));
            return cert.Subject.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] ref Guid pgActionID, ref WINTRUST_DATA pWVTData);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    private static void StopRunningProcesses()
    {
        // Also any other copy of this setup program (for example one left open from Apps & features), which would
        // keep the installed DesktopGridfinity-Setup.exe locked. Never this process.
        foreach (var name in new[] { AppName, LegacyAppName, $"{AppName}-Setup" })
        {
            foreach (var proc in Process.GetProcessesByName(name))
            {
                if (proc.Id == Environment.ProcessId)
                {
                    proc.Dispose();
                    continue;
                }

                try
                {
                    proc.Kill(entireProcessTree: true);
                    proc.WaitForExit(2000);
                }
                catch
                {
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
    }

    private static void CleanupLegacyEntries(string? installDir)
    {
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            runKey?.DeleteValue(LegacyAppName, throwOnMissingValue: false);

            var legacyShortcut = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft", "Windows", "Start Menu", "Programs", "DesktopFences.lnk");
            if (File.Exists(legacyShortcut))
                File.Delete(legacyShortcut);

            if (!string.IsNullOrWhiteSpace(installDir))
            {
                var legacyPs1 = Path.Combine(installDir, "Uninstall-DesktopGridfinity.ps1");
                if (File.Exists(legacyPs1))
                    File.Delete(legacyPs1);
            }
        }
        catch
        {
        }
    }

    private static void ConfigureStartup(string exePath, bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (key is null)
            return;

        if (enabled)
            key.SetValue(AppName, $"\"{exePath}\" --minimized", RegistryValueKind.String);
        else
            key.DeleteValue(AppName, throwOnMissingValue: false);
    }

    private static void CreateStartMenuShortcut(string exePath, string workingDirectory)
    {
        var shortcutPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft", "Windows", "Start Menu", "Programs", "DesktopGridfinity.lnk");

        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null)
            return;

        dynamic? shell = Activator.CreateInstance(shellType);
        if (shell is null)
            return;

        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = exePath;
        shortcut.WorkingDirectory = workingDirectory;
        shortcut.Description = "DesktopGridfinity — Metro & Fluent Desktop Organization";
        shortcut.Save();
    }

    private static void RegisterAppsAndFeaturesUninstaller(string installDir, string exePath, string setupExePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath);
        if (key is null)
            return;

        key.SetValue("DisplayName", AppName);
        key.SetValue("DisplayVersion", AppVersion);
        key.SetValue("Publisher", "DesktopGridfinity Contributors");
        key.SetValue("InstallLocation", installDir);
        key.SetValue("DisplayIcon", exePath);
        key.SetValue("UninstallString", $"\"{setupExePath}\" --uninstall");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }
}
