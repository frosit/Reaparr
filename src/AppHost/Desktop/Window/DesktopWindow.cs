using System.Diagnostics;
using System.Text.Json;
using Photino.NET;

namespace Reaparr.AppHost;

/// <summary>Wraps a Photino window and owns its dedicated STA UI thread.</summary>
public class DesktopWindow : IDesktopWindow
{
    private readonly Uri _uri;
    private readonly IAppBuildInfo _appBuildInfo;
    private readonly ManualResetEventSlim _windowCreated = new(false);
    private readonly ManualResetEventSlim _windowClosed = new(false);
    private readonly Lock _windowLock = new();

    private PhotinoWindow? _window;
    private Thread? _uiThread;
    private Func<object?, EventArgs, bool>? _windowClosingHandler;
    private Action<DesktopMessageDTO>? _desktopMessageHandler;
    private Exception? _startupException;
    private bool _isInitialized;
    private bool _messageLoopRequested;

    /// <summary>Initializes a new instance of <see cref="DesktopWindow"/>.</summary>
    public DesktopWindow(Uri uri, IAppBuildInfo appBuildInfo)
    {
        _uri = uri;
        _appBuildInfo = appBuildInfo;
    }

    /// <inheritdoc />
    public void ConfigureWindow()
    {
        _isInitialized = true;
    }

    /// <inheritdoc />
    public void RegisterWindowClosingHandler(Func<object?, EventArgs, bool> handler)
    {
        _windowClosingHandler = handler;
    }

    /// <inheritdoc />
    public void RegisterDesktopMessageHandler(Action<DesktopMessageDTO> handler)
    {
        _desktopMessageHandler = handler;
    }

    /// <inheritdoc />
    public void StartMessageLoop()
    {
        if (_messageLoopRequested)
            return;

        _messageLoopRequested = true;
        _uiThread = new Thread(RunWindowThread) { IsBackground = true, Name = "Reaparr Desktop UI" };
        if (OperatingSystem.IsWindows())
            _uiThread.SetApartmentState(ApartmentState.STA);
        _uiThread.Start();

        if (!_windowCreated.Wait(TimeSpan.FromSeconds(15)))
            throw new TimeoutException("Timed out while creating the embedded desktop window.");

        if (_startupException is not null)
            throw new InvalidOperationException("Failed to initialize the embedded desktop window.", _startupException);
    }

    /// <inheritdoc />
    public void OpenExternalBrowser(Uri uri)
    {
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    /// <inheritdoc />
    public void CloseToBackground()
    {
        RunOnWindowThread(window => window.Close());
        _isInitialized = false;
    }

    /// <inheritdoc />
    public bool IsInitialized => _isInitialized && _window is not null;

    /// <inheritdoc />
    public void RestoreFromBackground()
    {
        RunOnWindowThread(window => window.Minimized = false);
    }

    /// <inheritdoc />
    public void CloseNativeWindow()
    {
        RunOnWindowThread(window => window.Close());
        _isInitialized = false;
    }

    /// <inheritdoc />
    public void DisposeWindow()
    {
        _window = null;
        _isInitialized = false;
    }

    /// <inheritdoc />
    public void WaitForClose()
    {
        if (!_messageLoopRequested)
            StartMessageLoop();

        _windowClosed.Wait();
    }

    private void RunWindowThread()
    {
        try
        {
            var window = new PhotinoWindow()
                .SetTitle("Reaparr - " + _appBuildInfo.InformationalVersion)
                .SetMinSize(960, 640)
                .SetMaximized(true)
                .SetResizable(true)
                .SetLogVerbosity(2);

            if (_windowClosingHandler is not null)
                window.RegisterWindowClosingHandler((sender, args) => _windowClosingHandler(sender, args));

            if (_desktopMessageHandler is not null)
            {
                window.RegisterWebMessageReceivedHandler(
                    (_, message) =>
                    {
                        var msg = JsonSerializer.Deserialize<DesktopMessageDTO>(
                            message,
                            DefaultJsonSerializerOptions.ConfigStandard
                        ) ?? new DesktopMessageDTO { Type = DesktopMessageType.None, Value = "" };
                        _desktopMessageHandler(msg);
                    }
                );
            }

            window.Load(_uri);
            lock (_windowLock)
                _window = window;
            _windowCreated.Set();

            window.WaitForClose();
        }
        catch (Exception exception)
        {
            _startupException = exception;
            _windowCreated.Set();
        }
        finally
        {
            _windowClosed.Set();
        }
    }

    private void RunOnWindowThread(Action<PhotinoWindow> action)
    {
        PhotinoWindow? window;
        lock (_windowLock)
            window = _window;
        if (window is null)
            return;

        try
        {
            window.Invoke(() => action(window));
        }
        catch (ObjectDisposedException)
        {
            // Window closed while an exit/background request was being dispatched.
        }
    }
}
