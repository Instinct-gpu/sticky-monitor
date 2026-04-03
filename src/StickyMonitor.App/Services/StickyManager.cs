using StickyMonitor.App.Models;
using StickyMonitor.App.Native;
using System.Collections.Concurrent;
using System.Windows;

namespace StickyMonitor.App.Services;

public sealed class StickyManager : IDisposable
{
    private readonly MonitorManager _monitorManager;
    private readonly WindowTracker _windowTracker;
    private readonly DesktopManager _desktopManager;
    private readonly SettingsStore _settingsStore;
    private readonly StickySettings _settings;
    private readonly ConcurrentDictionary<nint, ManagedWindowState> _managedWindows = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _evaluationLock = new(1, 1);
    private readonly SemaphoreSlim _wakeSignal = new(0, 1);
    private Task? _loopTask;
    private volatile bool _windowVisible = true;
    private int _restoreGeneration;
    private int _lastDesktopIndex = -1;

    public StickyManager(
        MonitorManager monitorManager,
        WindowTracker windowTracker,
        DesktopManager desktopManager,
        SettingsStore settingsStore,
        StickySettings settings)
    {
        _monitorManager = monitorManager;
        _windowTracker = windowTracker;
        _desktopManager = desktopManager;
        _settingsStore = settingsStore;
        _settings = settings;

        _monitorManager.MonitorsChanged += (_, _) => RequestImmediateRefresh();
    }

    public event EventHandler? ConfigurationChanged;

    public StickySettings Settings => _settings;

    public void Start()
    {
        _loopTask = Task.Run(RunAsync);
    }

    public void SetWindowVisible(bool isVisible)
    {
        _windowVisible = isVisible;
    }

    public void SetStickyMonitor(string monitorId, bool isSticky)
    {
        if (isSticky)
        {
            _settings.StickyMonitorIds.Add(monitorId);
        }
        else
        {
            _settings.StickyMonitorIds.Remove(monitorId);
        }

        _settingsStore.Save(_settings);
        if (_settings.StickyModeEnabled && _settings.TrackingMode == TrackingMode.Automatic)
        {
            RequestImmediateRefresh();
        }
        ConfigurationChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetStickyModeEnabled(bool enabled)
    {
        if (_settings.StickyModeEnabled == enabled)
        {
            return;
        }

        _settings.StickyModeEnabled = enabled;
        _settingsStore.Save(_settings);
        RequestImmediateRefresh();
        ConfigurationChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        return _monitorManager.GetMonitors(_settings.StickyMonitorIds);
    }

    public void RequestImmediateRefresh()
    {
        _ = Task.Run(EvaluateAsync);
        if (_wakeSignal.CurrentCount == 0)
        {
            _wakeSignal.Release();
        }
    }

    public void UpdateTrackingSettings(TrackingMode mode, int backgroundCheckSeconds)
    {
        _settings.TrackingMode = mode;
        _settings.BackgroundCheckSeconds = Math.Max(2, backgroundCheckSeconds);
        _settingsStore.Save(_settings);
        RequestImmediateRefresh();
        ConfigurationChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _cts.Cancel();
        try
        {
            _loopTask?.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
        }
        _cts.Dispose();
        _evaluationLock.Dispose();
        _wakeSignal.Dispose();
    }

    private async Task RunAsync()
    {
        await EvaluateAsync();
        _lastDesktopIndex = _desktopManager.GetCurrentDesktopIndex();
        while (!_cts.Token.IsCancellationRequested)
        {
            try
            {
                if (_settings.TrackingMode == TrackingMode.Manual)
                {
                    await _wakeSignal.WaitAsync(_cts.Token);
                }
                else
                {
                    var seconds = _windowVisible ? 2 : _settings.BackgroundCheckSeconds;
                    var delayTask = Task.Delay(TimeSpan.FromSeconds(seconds), _cts.Token);
                    var signalTask = _wakeSignal.WaitAsync(_cts.Token);
                    await Task.WhenAny(delayTask, signalTask);
                }

                await EvaluateAsync();
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task EvaluateAsync()
    {
        if (!await _evaluationLock.WaitAsync(0))
        {
            return;
        }

        try
        {
        var currentDesktopIndex = _desktopManager.GetCurrentDesktopIndex();
        if (currentDesktopIndex != _lastDesktopIndex)
        {
            Interlocked.Increment(ref _restoreGeneration);
            _lastDesktopIndex = currentDesktopIndex;
        }

        var windows = _windowTracker.GetTrackedWindows(_settings.StickyMonitorIds);
        if (!_settings.StickyModeEnabled)
        {
            foreach (var window in windows.Where(window => window.IsEligible))
            {
                if (_desktopManager.IsWindowPinned(window.Hwnd))
                {
                    _desktopManager.TryUnpinWindow(window.Hwnd);
                }

                _desktopManager.TryUnpinApplication(window.Pid);
            }

            foreach (var managedHandle in _managedWindows.Keys.ToArray())
            {
                if (_desktopManager.IsWindowPinned(managedHandle))
                {
                    _desktopManager.TryUnpinWindow(managedHandle);
                }
            }

            _managedWindows.Clear();
            return;
        }

        var activeHandles = windows.Select(window => window.Hwnd).ToHashSet();
        var generation = _restoreGeneration;

        foreach (var window in windows)
        {
            var onStickyMonitor = _settings.StickyMonitorIds.Contains(window.MonitorId);
            if (!onStickyMonitor)
            {
                if (_managedWindows.TryRemove(window.Hwnd, out _) && _desktopManager.IsWindowPinned(window.Hwnd))
                {
                    _desktopManager.TryUnpinWindow(window.Hwnd);
                }

                _desktopManager.TryUnpinApplication(window.Pid);
                continue;
            }

            if (!window.IsEligible)
            {
                continue;
            }

            var isPinned = window.IsPinned || _desktopManager.TryPinWindow(window.Hwnd);
            if (!isPinned)
            {
                isPinned = _desktopManager.TryPinApplication(window.Pid);
            }
            var state = _managedWindows.AddOrUpdate(
                window.Hwnd,
                _ => new ManagedWindowState(window.MonitorId, window.Bounds, generation),
                (_, existing) => existing with { MonitorId = window.MonitorId, Bounds = window.Bounds });

            if (!isPinned && state.RestoreGeneration != generation)
            {
                TryRestoreWindow(window, state);
                _managedWindows[window.Hwnd] = state with { RestoreGeneration = generation };
            }
        }

        foreach (var stale in _managedWindows.Keys.Where(handle => !activeHandles.Contains(handle)).ToArray())
        {
            _managedWindows.TryRemove(stale, out _);
        }
        }
        finally
        {
            _evaluationLock.Release();
        }
    }

    private static void TryRestoreWindow(TrackedWindow window, ManagedWindowState state)
    {
        if (window.IsMinimized)
        {
            return;
        }

        _ = NativeMethods.ShowWindowAsync(window.Hwnd, NativeMethods.SwShownoactivate);
        _ = NativeMethods.SetWindowPos(
            window.Hwnd,
            IntPtr.Zero,
            (int)state.Bounds.X,
            (int)state.Bounds.Y,
            (int)state.Bounds.Width,
            (int)state.Bounds.Height,
            NativeMethods.SwpNoActivate | NativeMethods.SwpNoZOrder | NativeMethods.SwpNoOwnerZOrder);
    }

    private sealed record ManagedWindowState(string MonitorId, Rect Bounds, int RestoreGeneration);
}
