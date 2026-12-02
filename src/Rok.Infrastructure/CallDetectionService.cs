using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using Rok.Application.Interfaces;

namespace Rok.Infrastructure;

public sealed class CallDetectionService : ICallDetectionService, IAudioSessionEventsHandler, IDisposable
{
    private static readonly HashSet<string> CommunicationApps = new(StringComparer.OrdinalIgnoreCase)
    {
        "Teams", "ms-teams", "Discord", "Slack", "zoom", "webex", "skype"
    };

    // New Teams (and other WebView2-hosted apps) render the live call audio through a
    // msedgewebview2.exe child process rather than the main app process. Such a session is
    // treated as communication audio only when one of its ancestor processes is a known
    // communication app, so standalone Edge / unrelated WebView2 apps are not affected.
    private const string WebViewHostProcessName = "msedgewebview2";

    private const int MaxAncestorDepth = 6;

    private readonly ILogger<CallDetectionService> _logger;

    private readonly object _gate = new();

    private static readonly TimeSpan RescanDelay = TimeSpan.FromMilliseconds(500);

    private readonly object _scanGate = new();

    private MMDeviceEnumerator? _enumerator;
    private MMDeviceNotificationClient? _notifications;
    private readonly Dictionary<string, TrackedEndpoint> _trackedEndpoints = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<TrackedSession> _trackedSessions = new();
    private bool _callActive;
    private int _rescanPending;
    private volatile bool _stopped;

    public event EventHandler<bool>? CallStateChanged;

    public CallDetectionService(ILogger<CallDetectionService> logger)
    {
        _logger = logger;
    }

    public void Start()
    {
        _stopped = false;
        _enumerator = new MMDeviceEnumerator();

        RescanEndpoints();

        _notifications = _enumerator.CreateNotificationClient(useSynchronizationContext: false);
        _notifications.DeviceAdded += Notifications_DeviceChanged;
        _notifications.DeviceRemoved += Notifications_DeviceChanged;
        _notifications.DeviceStateChanged += Notifications_DeviceStateChanged;
    }

    public void Stop()
    {
        _stopped = true;

        MMDeviceNotificationClient? notifications = _notifications;
        _notifications = null;

        if (notifications is not null)
        {
            notifications.DeviceAdded -= Notifications_DeviceChanged;
            notifications.DeviceRemoved -= Notifications_DeviceChanged;
            notifications.DeviceStateChanged -= Notifications_DeviceStateChanged;
            notifications.Dispose();
        }

        lock (_scanGate)
        {
            lock (_gate)
            {
                foreach (TrackedSession tracked in _trackedSessions)
                    UnregisterSafely(tracked.Session);

                foreach (TrackedEndpoint endpoint in _trackedEndpoints.Values)
                    DetachEndpoint(endpoint);

                _trackedSessions.Clear();
                _trackedEndpoints.Clear();
            }

            _enumerator?.Dispose();
            _enumerator = null;
        }
    }

    /// <summary>
    /// Splits the endpoint ids into those that must be attached and those that must be detached.
    /// </summary>
    internal static (List<string> Added, List<string> Removed) DiffEndpoints(IEnumerable<string> known, IEnumerable<string> current)
    {
        HashSet<string> knownIds = new(known, StringComparer.OrdinalIgnoreCase);
        HashSet<string> currentIds = new(current, StringComparer.OrdinalIgnoreCase);

        List<string> added = currentIds.Where(id => !knownIds.Contains(id)).ToList();
        List<string> removed = knownIds.Where(id => !currentIds.Contains(id)).ToList();

        return (added, removed);
    }

    // Windows raises these on its audio worker thread, where no audio API may be called:
    // the rescan is handed to the thread pool and coalesced.
    private void Notifications_DeviceChanged(object? sender, DeviceNotificationEventArgs e) => ScheduleRescan();

    private void Notifications_DeviceStateChanged(object? sender, DeviceStateChangedEventArgs e) => ScheduleRescan();

    private void ScheduleRescan()
    {
        if (_stopped || Interlocked.Exchange(ref _rescanPending, 1) == 1)
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(RescanDelay);
                Interlocked.Exchange(ref _rescanPending, 0);

                RescanEndpoints();
            }
            catch (Exception ex)
            {
                Interlocked.Exchange(ref _rescanPending, 0);
                _logger.LogWarning(ex, "Call detection: endpoint rescan failed");
            }
        });
    }

    private void RescanEndpoints()
    {
        bool removedAny = false;

        lock (_scanGate)
        {
            if (_stopped || _enumerator is null)
                return;

            Dictionary<string, MMDevice> current = new(StringComparer.OrdinalIgnoreCase);

            foreach (DataFlow dataFlow in new[] { DataFlow.Render, DataFlow.Capture })
            {
                try
                {
                    foreach (MMDevice device in _enumerator.EnumerateAudioEndPoints(dataFlow, DeviceState.Active))
                    {
                        if (!current.TryAdd(device.ID, device))
                            device.Dispose();
                    }
                }
                catch (COMException ex)
                {
                    _logger.LogWarning(ex, "Call detection: unable to list the {Flow} endpoints", dataFlow);
                }
            }

            List<string> knownIds;

            lock (_gate)
            {
                knownIds = _trackedEndpoints.Keys.ToList();
            }

            (List<string> added, List<string> removed) = DiffEndpoints(knownIds, current.Keys);

            foreach (string id in removed)
            {
                lock (_gate)
                {
                    if (_trackedEndpoints.Remove(id, out TrackedEndpoint? endpoint))
                        DetachEndpoint(endpoint);
                }

                removedAny = true;
            }

            foreach ((string id, MMDevice device) in current)
            {
                if (!added.Contains(id, StringComparer.OrdinalIgnoreCase))
                {
                    device.Dispose();
                    continue;
                }

                AttachEndpoint(id, device);
            }
        }

        if (removedAny)
            EvaluateCallState();
    }

    private void AttachEndpoint(string id, MMDevice device)
    {
        try
        {
            AudioSessionManager sessionManager = device.AudioSessionManager;
            sessionManager.OnSessionCreated += OnSessionCreated;

            lock (_gate)
            {
                _trackedEndpoints[id] = new TrackedEndpoint(device, sessionManager);
            }

            ScanExistingSessions(sessionManager);
        }
        catch
        {
            /* Ignore devices we can't access */
            device.Dispose();
        }
    }

    private void DetachEndpoint(TrackedEndpoint endpoint)
    {
        try
        {
            endpoint.Manager.OnSessionCreated -= OnSessionCreated;
            endpoint.Device.Dispose();
        }
        catch
        {
            /* Device may already be gone */
        }
    }

    private void ScanExistingSessions(AudioSessionManager manager)
    {
        SessionCollection sessions = manager.Sessions;
        for (int i = 0; i < sessions.Count; i++)
            TrackSession(sessions[i]);
    }

    private void OnSessionCreated(object sender, AudioSessionControl newSession)
    {
        TrackSession(newSession);
    }

    private void TrackSession(AudioSessionControl session)
    {
        string? processName = ResolveCommunicationProcess(session);

        if (processName is null)
            return;

        lock (_gate)
        {
            session.RegisterEventClient(this);
            _trackedSessions.Add(new TrackedSession(session, processName));
        }

        EvaluateCallState();
    }

    private static string? ResolveCommunicationProcess(AudioSessionControl session)
    {
        uint processId;

        try
        {
            processId = session.GetProcessID;
        }
        catch
        {
            return null;
        }

        string processName;

        try
        {
            using Process process = Process.GetProcessById((int)processId);
            processName = process.ProcessName;
        }
        catch
        {
            return null;
        }

        if (CommunicationApps.Any(app => processName.Contains(app, StringComparison.OrdinalIgnoreCase)))
            return processName;

        if (processName.Contains(WebViewHostProcessName, StringComparison.OrdinalIgnoreCase)
            && HasCommunicationAncestor(processId))
            return processName;

        return null;
    }

    private static bool HasCommunicationAncestor(uint processId)
    {
        int currentPid = (int)processId;
        HashSet<int> visited = new();

        for (int depth = 0; depth < MaxAncestorDepth; depth++)
        {
            if (!visited.Add(currentPid))
                break;

            if (!TryGetParentProcessId(currentPid, out int parentPid) || parentPid <= 0)
                break;

            string parentName;

            try
            {
                using Process parent = Process.GetProcessById(parentPid);
                parentName = parent.ProcessName;
            }
            catch
            {
                break;
            }

            if (CommunicationApps.Any(app => parentName.Contains(app, StringComparison.OrdinalIgnoreCase)))
                return true;

            currentPid = parentPid;
        }

        return false;
    }

    private void EvaluateCallState()
    {
        List<TrackedSession> deadSessions = new();
        bool anyActive = false;
        string? activeProcess = null;

        lock (_gate)
        {
            foreach (TrackedSession tracked in _trackedSessions)
            {
                try
                {
                    if (tracked.Session.State == AudioSessionState.AudioSessionStateActive)
                    {
                        anyActive = true;
                        activeProcess ??= tracked.ProcessName;
                    }
                }
                catch (COMException)
                {
                    deadSessions.Add(tracked);
                }
            }

            foreach (TrackedSession dead in deadSessions)
            {
                UnregisterSafely(dead.Session);
                _trackedSessions.Remove(dead);
            }
        }

        if (anyActive == _callActive)
            return;

        _callActive = anyActive;

        _logger.LogInformation("Call detection: in call = {InCall} (process: {Process})", _callActive, activeProcess ?? "none");

        CallStateChanged?.Invoke(this, _callActive);
    }

    private void UnregisterSafely(AudioSessionControl session)
    {
        try
        {
            session.UnRegisterEventClient(this);
        }
        catch
        {
            /* Session may already be gone */
        }
    }

    private static bool TryGetParentProcessId(int processId, out int parentProcessId)
    {
        parentProcessId = 0;

        try
        {
            using Process process = Process.GetProcessById(processId);

            ProcessBasicInformation info = default;
            int status = NtQueryInformationProcess(process.Handle, 0, ref info, Marshal.SizeOf<ProcessBasicInformation>(), out _);

            if (status != 0)
                return false;

            parentProcessId = info.InheritedFromUniqueProcessId.ToInt32();
            return parentProcessId > 0;
        }
        catch
        {
            return false;
        }
    }

    void IAudioSessionEventsHandler.OnStateChanged(AudioSessionState state) => EvaluateCallState();
    void IAudioSessionEventsHandler.OnSessionDisconnected(AudioSessionDisconnectReason disconnectReason) => EvaluateCallState();
    void IAudioSessionEventsHandler.OnVolumeChanged(float volume, bool isMuted) { }
    void IAudioSessionEventsHandler.OnDisplayNameChanged(string displayName) { }
    void IAudioSessionEventsHandler.OnIconPathChanged(string iconPath) { }
    void IAudioSessionEventsHandler.OnChannelVolumeChanged(uint channelCount, IntPtr newVolumes, uint channelIndex) { }
    void IAudioSessionEventsHandler.OnGroupingParamChanged(ref Guid groupingId) { }

    public void Dispose() => Stop();

    private sealed record TrackedEndpoint(MMDevice Device, AudioSessionManager Manager);

    private readonly record struct TrackedSession(AudioSessionControl Session, string ProcessName);

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public IntPtr Reserved1;
        public IntPtr PebBaseAddress;
        public IntPtr Reserved2_0;
        public IntPtr Reserved2_1;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr processHandle, int processInformationClass, ref ProcessBasicInformation processInformation, int processInformationLength, out int returnLength);
}