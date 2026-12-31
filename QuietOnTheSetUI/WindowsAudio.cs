using System.Runtime.InteropServices;

namespace QuietOnTheSetUI;

// This adapter owns the Core Audio objects on the WinForms STA thread.
internal sealed class WindowsAudio : IDisposable
{
    private const int DeviceCheckIntervalMs = 500;
    private const int NoDefaultEndpoint = unchecked((int)0x80070490);
    private const uint InProcessServer = 1;
    private static readonly Guid EnumeratorClass = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private IMMDeviceEnumerator? enumerator;
    private IAudioEndpointVolume? endpoint;
    private string? deviceId;
    private long nextDeviceCheck;

    public float? ReadVolume(int? maximum)
    {
        try
        {
            RefreshDevice();
            if (endpoint is null)
            {
                return null;
            }

            endpoint.GetMasterVolumeLevelScalar(out float volume);
            if (VolumeLimit.NeedsCorrection(volume, maximum))
            {
                Guid eventContext = Guid.Empty;
                endpoint.SetMasterVolumeLevelScalar(maximum.GetValueOrDefault() / 100f, in eventContext);
                endpoint.GetMasterVolumeLevelScalar(out volume);
            }

            return volume;
        }
        catch (COMException)
        {
            // The endpoint or enumerator may be stale after a disconnect or service restart.
            Dispose();
            return null;
        }
    }

    private void RefreshDevice()
    {
        long now = Environment.TickCount64;
        if (now < nextDeviceCheck)
        {
            return;
        }

        nextDeviceCheck = now + DeviceCheckIntervalMs;
        enumerator ??= (IMMDeviceEnumerator)Activator.CreateInstance(
            Type.GetTypeFromCLSID(EnumeratorClass, throwOnError: true)!)!;
        int result = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var device);
        if (result == NoDefaultEndpoint)
        {
            ReleaseEndpoint();
            return;
        }

        Marshal.ThrowExceptionForHR(result);
        try
        {
            device.GetId(out string id);
            if (endpoint is not null && string.Equals(id, deviceId, StringComparison.Ordinal))
            {
                return;
            }

            ReleaseEndpoint();
            Guid interfaceId = typeof(IAudioEndpointVolume).GUID;
            device.Activate(in interfaceId, InProcessServer, IntPtr.Zero, out object activated);
            endpoint = (IAudioEndpointVolume)activated;
            deviceId = id;
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    private void ReleaseEndpoint()
    {
        if (endpoint is not null)
        {
            Marshal.ReleaseComObject(endpoint);
            endpoint = null;
        }

        deviceId = null;
    }

    public void Dispose()
    {
        ReleaseEndpoint();
        if (enumerator is not null)
        {
            Marshal.ReleaseComObject(enumerator);
            enumerator = null;
        }
    }

    private enum DataFlow { Render = 0 }
    private enum Role { Multimedia = 1 }

    // Each declaration keeps the native vtable slots through the last method we call.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(DataFlow flow, uint stateMask, out IntPtr devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(DataFlow flow, Role role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(in Guid interfaceId, uint classContext, IntPtr parameters,
            [MarshalAs(UnmanagedType.IUnknown)] out object activated);
        void OpenPropertyStore(uint access, out IntPtr properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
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
