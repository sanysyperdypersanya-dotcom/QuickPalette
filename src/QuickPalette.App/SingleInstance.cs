using System.Runtime.InteropServices;

namespace QuickPalette.App;

/// <summary>One process owns the launcher; later launches wake the existing palette.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle? _showEvent;
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread? _listener;

    public SingleInstance(string id)
    {
        var mutexName = $@"Local\{id}.Mutex";
        var eventName = $@"Local\{id}.Show";

        _mutex = new Mutex(initiallyOwned: true, mutexName, out var createdNew);
        IsFirstInstance = createdNew;

        if (!createdNew)
        {
            SignalExisting(eventName);
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName);
        _listener = new Thread(Listen) { IsBackground = true, Name = "QuickPalette single-instance listener" };
        _listener.Start();
    }

    public bool IsFirstInstance { get; }

    public event Action? ShowRequested;

    private void Listen()
    {
        var handles = new WaitHandle[] { _showEvent!, _cts.Token.WaitHandle };
        while (!_cts.IsCancellationRequested)
        {
            var index = WaitHandle.WaitAny(handles);
            if (index == 0)
            {
                ShowRequested?.Invoke();
            }
            else
            {
                break;
            }
        }
    }

    private static void SignalExisting(string eventName)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(eventName);
                existing.Set();
                return;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                Thread.Sleep(30);
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _showEvent?.Set();
        _listener?.Join(250);
        _showEvent?.Dispose();
        _cts.Dispose();
        if (IsFirstInstance)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // The mutex was not owned on this thread; disposal still releases the OS handle.
            }
        }

        _mutex.Dispose();
    }
}
