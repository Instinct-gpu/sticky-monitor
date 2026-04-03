using System.Diagnostics;
using System.IO;

namespace StickyMonitor.App.Services;

public sealed class DesktopManager : IDisposable
{
    private readonly string _helperPath;
    private readonly string _helperName;

    public DesktopManager()
    {
        _helperName = ResolveHelperName();
        _helperPath = Path.Combine(AppContext.BaseDirectory, _helperName);
    }

    public int GetCurrentDesktopIndex()
    {
        try
        {
            return RunHelper("/q /gcd").ExitCode;
        }
        catch
        {
            return -1;
        }
    }

    public bool TryPinWindow(IntPtr hwnd)
    {
        try
        {
            return RunHelper($"/q /pwh:{hwnd.ToInt64()}").ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public bool IsWindowPinned(IntPtr hwnd)
    {
        try
        {
            return RunHelper($"/q /iwhp:{hwnd.ToInt64()}").ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public bool TryUnpinWindow(IntPtr hwnd)
    {
        try
        {
            return RunHelper($"/q /upwh:{hwnd.ToInt64()}").ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public bool TryPinApplication(int pid)
    {
        try
        {
            return RunHelper($"/q /pa:{pid}").ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public bool TryUnpinApplication(int pid)
    {
        try
        {
            return RunHelper($"/q /upa:{pid}").ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
    }

    private (int ExitCode, string Output, string Error) RunHelper(string arguments)
    {
        if (!File.Exists(_helperPath))
        {
            throw new FileNotFoundException("Virtual desktop helper not found.", _helperPath);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = _helperPath,
            Arguments = arguments,
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start virtual desktop helper.");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, error);
    }

    private static string ResolveHelperName()
    {
        var build = Environment.OSVersion.Version.Build;
        return build switch
        {
            >= 26100 => "VirtualDesktop11-24H2.exe",
            >= 22000 => "VirtualDesktop11.exe",
            _ => "VirtualDesktop.exe"
        };
    }
}
