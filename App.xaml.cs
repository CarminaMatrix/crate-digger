using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace Id3BatchEditor;

public partial class App : Application
{
    private Process? _nodeProcess;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        StartNodeServer();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        StopNodeServer();
        base.OnExit(e);
    }

    private void StartNodeServer()
    {
        try
        {
            var serverDir = FindServerDirectory();
            if (serverDir is null)
            {
                MessageBox.Show(
                    "No se encontró winid3-api\\server.js.\nVerifica que la carpeta winid3-api esté junto al ejecutable.",
                    "Crate Digger", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _nodeProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName         = "node",
                    Arguments        = "server.js",
                    WorkingDirectory = serverDir,
                    UseShellExecute  = false,
                    CreateNoWindow   = true
                }
            };

            _nodeProcess.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"No se pudo iniciar el servidor Node.js:\n{ex.Message}",
                "Crate Digger", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void StopNodeServer()
    {
        try
        {
            if (_nodeProcess is { HasExited: false })
            {
                _nodeProcess.Kill(entireProcessTree: true);
                _nodeProcess.WaitForExit(3000);
            }
        }
        catch { }
        finally
        {
            _nodeProcess?.Dispose();
            _nodeProcess = null;
        }
    }

    /// Busca la carpeta winid3-api: primero junto al exe, luego subiendo directorios (modo desarrollo)
    private static string? FindServerDirectory()
    {
        var baseDir = AppContext.BaseDirectory;
        if (File.Exists(Path.Combine(baseDir, "winid3-api", "server.js")))
            return Path.Combine(baseDir, "winid3-api");

        var dir = new DirectoryInfo(baseDir);
        while (dir?.Parent != null)
        {
            dir = dir.Parent;
            var candidate = Path.Combine(dir.FullName, "winid3-api", "server.js");
            if (File.Exists(candidate))
                return Path.Combine(dir.FullName, "winid3-api");
        }

        return null;
    }
}
