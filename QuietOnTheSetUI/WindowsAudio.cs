using System.Runtime.InteropServices;

namespace QuietOnTheSetUI;

internal sealed record AudioOutput(string Id, string? Name);

internal readonly record struct AudioReading(AudioOutput Output, float Volume, VolumeSetting? AppliedLimit, float VolumeBefore,
    bool CorrectionAttempted);

internal enum AudioOperation { CreateEnumerator, FindDefault, ReadEndpointId, ActivateVolume, ReadName, ReadVolume, SetVolume, ReadBack }

internal readonly record struct AudioFailure(AudioOperation Operation, int HResult, string? OutputId, float? VolumeBefore);

// Core Audio objects stay on the STA thread that creates this adapter.
internal sealed class WindowsAudio : IDisposable
{
    private const int DeviceRetryIntervalMs = 500;
    private const int NoDefaultEndpoint = unchecked((int)0x80070490);
    private const uint InProcessServer = 1;
    private const ushort WideStringPropertyType = 31;
    private static readonly Guid EnumeratorClass = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly PropertyKey FriendlyName = new() { FormatId = new("A45C254E-DF1C-4EFD-8020-67D146A850E0"), PropertyId = 14 };
    private IMMDeviceEnumerator? enumerator;
    private readonly EndpointNotifications notifications;
    private readonly bool subscribeToNotifications;
    private readonly float correctionTolerance;
    private readonly int endpointProbeIntervalMs;
    private bool notificationsRegistered;
    private IAudioEndpointVolume? endpoint;
    private AudioOutput? output;
    private long retryDeviceAfter;
    private long nextEndpointProbe;
    private int endpointChanged;

    public WindowsAudio(bool subscribeToNotifications = true, float correctionTolerance = 0f, int endpointProbeIntervalMs = 0)
    {
        this.subscribeToNotifications = subscribeToNotifications;
        this.correctionTolerance = correctionTolerance;
        this.endpointProbeIntervalMs = endpointProbeIntervalMs;
        notifications = new EndpointNotifications(() =>
        {
            Interlocked.Exchange(ref endpointChanged, 1);
            DefaultOutputChanged?.Invoke();
        });
    }

    public event Action? DefaultOutputChanged;

    public AudioFailure? LastFailure { get; private set; }

    public AudioReading? ReadVolume(Func<string, VolumeSetting?> resolveLimit, Func<bool>? canCorrect = null)
    {
        if (Environment.TickCount64 < retryDeviceAfter)
        {
            return null;
        }

        LastFailure = null;
        AudioOperation operation = AudioOperation.CreateEnumerator;
        string? outputId = null;
        float? volumeBefore = null;
        try
        {
            RefreshDevice(ref operation, ref outputId);
            if (endpoint is null || output is null)
            {
                return null;
            }

            outputId = output.Id;
            VolumeSetting? limit = resolveLimit(output.Id);
            int? maximum = limit?.Maximum;
            operation = AudioOperation.ReadVolume;
            endpoint.GetMasterVolumeLevelScalar(out float volume);
            volumeBefore = volume;
            bool correction = VolumeLimit.NeedsCorrection(volume, maximum, correctionTolerance) && (canCorrect?.Invoke() ?? true);
            if (correction)
            {
                Guid eventContext = Guid.Empty;
                operation = AudioOperation.SetVolume;
                endpoint.SetMasterVolumeLevelScalar(maximum.GetValueOrDefault() / 100f, in eventContext);
                operation = AudioOperation.ReadBack;
                endpoint.GetMasterVolumeLevelScalar(out volume);
            }

            return new AudioReading(output, volume, limit, volumeBefore.Value, correction);
        }
        catch (Exception exception) when (exception is COMException or UnauthorizedAccessException)
        {
            // The endpoint or enumerator may be stale after a disconnect or service restart.
            LastFailure = new AudioFailure(operation, exception.HResult, outputId, volumeBefore);
            Dispose();
            retryDeviceAfter = Environment.TickCount64 + DeviceRetryIntervalMs;
            return null;
        }
    }

    private void RefreshDevice(ref AudioOperation operation, ref string? outputId)
    {
        long now = Environment.TickCount64;
        if (Interlocked.Exchange(ref endpointChanged, 0) == 0 && now < nextEndpointProbe)
        {
            return;
        }

        nextEndpointProbe = now + endpointProbeIntervalMs;
        if (enumerator is null)
        {
            enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(
                Type.GetTypeFromCLSID(EnumeratorClass, throwOnError: true)!)!;
            notificationsRegistered = subscribeToNotifications && enumerator.RegisterEndpointNotificationCallback(notifications) >= 0;
        }

        operation = AudioOperation.FindDefault;
        int result = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var device);
        if (result == NoDefaultEndpoint)
        {
            ReleaseEndpoint();
            return;
        }

        Marshal.ThrowExceptionForHR(result);
        try
        {
            operation = AudioOperation.ReadEndpointId;
            device.GetId(out string id);
            outputId = id;
            if (endpoint is not null && string.Equals(id, output?.Id, StringComparison.Ordinal))
            {
                return;
            }

            ReleaseEndpoint();
            Guid interfaceId = typeof(IAudioEndpointVolume).GUID;
            operation = AudioOperation.ActivateVolume;
            device.Activate(in interfaceId, InProcessServer, IntPtr.Zero, out object activated);
            endpoint = (IAudioEndpointVolume)activated;
            operation = AudioOperation.ReadName;
            output = new AudioOutput(id, ReadOutputName(device));
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    private static string? ReadOutputName(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var properties) < 0)
        {
            return null;
        }

        try
        {
            int result = properties.GetValue(in FriendlyName, out var value);
            try
            {
                if (result >= 0 && (ushort)value.TypeAndReserved == WideStringPropertyType && value.Pointer != IntPtr.Zero)
                {
                    var name = Marshal.PtrToStringUni(value.Pointer)?.Trim();
                    if (!string.IsNullOrEmpty(name))
                    {
                        return name;
                    }
                }

                return null;
            }
            finally
            {
                PropVariantClear(ref value);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(properties);
        }
    }

    private void ReleaseEndpoint()
    {
        if (endpoint is not null)
        {
            Marshal.ReleaseComObject(endpoint);
            endpoint = null;
        }

        output = null;
    }

    public void Dispose()
    {
        nextEndpointProbe = 0;
        ReleaseEndpoint();
        if (enumerator is not null)
        {
            if (notificationsRegistered)
            {
                enumerator.UnregisterEndpointNotificationCallback(notifications);
                notificationsRegistered = false;
            }

            Marshal.ReleaseComObject(enumerator);
            enumerator = null;
        }
    }

    private enum DataFlow { Render = 0 }
    private enum Role { Multimedia = 1 }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class EndpointNotifications(Action outputChanged) : IMMNotificationClient
    {
        public void OnDeviceStateChanged(string deviceId, uint state) { }
        public void OnDeviceAdded(string deviceId) { }
        public void OnDeviceRemoved(string deviceId) { }
        public void OnPropertyValueChanged(string deviceId, PropertyKey key) { }

        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string? deviceId)
        {
            if (flow == DataFlow.Render && role == Role.Multimedia)
            {
                outputChanged();
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid FormatId;
        public uint PropertyId;
    }

    // PROPVARIANT has an 8-byte header followed by a union large enough for a count and pointer.
    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyValue
    {
        public ulong TypeAndReserved;
        public IntPtr Pointer;
        public IntPtr UnionPadding;
    }

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int PropVariantClear(ref PropertyValue value);

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMNotificationClient
    {
        void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string deviceId, uint state);
        void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string deviceId);
        void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string deviceId);
        void OnDefaultDeviceChanged(DataFlow flow, Role role, [MarshalAs(UnmanagedType.LPWStr)] string? deviceId);
        void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string deviceId, PropertyKey key);
    }

    // Each declaration keeps the native vtable slots through the last method we call.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(DataFlow flow, uint stateMask, out IntPtr devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(DataFlow flow, Role role, out IMMDevice device);

        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string deviceId, out IMMDevice device);

        [PreserveSig]
        int RegisterEndpointNotificationCallback(IMMNotificationClient client);

        [PreserveSig]
        int UnregisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(in Guid interfaceId, uint classContext, IntPtr parameters,
            [MarshalAs(UnmanagedType.IUnknown)] out object activated);
        [PreserveSig]
        int OpenPropertyStore(uint access, out IPropertyStore properties);

        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);

        [PreserveSig]
        int GetValue(in PropertyKey key, out PropertyValue value);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr callback);
        void UnregisterControlChangeNotify(IntPtr callback);
        void GetChannelCount(out uint channels);
        void SetMasterVolumeLevel(float decibels, in Guid eventContext);
        void SetMasterVolumeLevelScalar(float level, in Guid eventContext);
        void GetMasterVolumeLevel(out float decibels);
        void GetMasterVolumeLevelScalar(out float level);
    }
}
