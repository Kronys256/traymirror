using System.Runtime.InteropServices;

namespace TrayMirror.Interop;

/// <summary>
/// The default playback device's master volume, through the documented Core Audio API.
/// </summary>
/// <remarks>
/// <para>
/// <c>IMMDeviceEnumerator::GetDefaultAudioEndpoint(eRender, eConsole)</c>, then
/// <c>IMMDevice::Activate</c> for <c>IAudioEndpointVolume</c>, then the scalar master volume and
/// mute calls. Everything runs inside the calling process through MMDevAPI; nothing is injected and
/// nothing is read from another process.
/// </para>
/// <para>
/// <strong>Threading.</strong> Call from a thread-pool thread, not the UI thread. Core Audio is
/// designed for the multithreaded apartment and the calls, while quick, are not worth a stall in
/// the message pump.
/// </para>
/// <para>
/// <strong>Declaration order matters.</strong> The interfaces below are declared in vtable order,
/// taken from <c>endpointvolume.h</c> and <c>mmdeviceapi.h</c>, not in the alphabetical order the
/// Microsoft Learn pages list them in. Methods traymirror never calls are declared only to hold
/// their slot. Every method returns its raw <c>HRESULT</c>, which is checked.
/// </para>
/// </remarks>
internal static class EndpointVolume
{
    private const int ERender = 0;
    private const int EConsole = 0;
    private const int ClsctxInprocServer = 0x1;

    private static readonly Guid _mmDeviceEnumeratorClsid = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid _audioEndpointVolumeIid = new("5CDF2C82-841E-4546-9722-0CF74078229A");

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        public int EnumAudioEndpoints(int dataFlow, int stateMask, out nint devices);

        [PreserveSig]
        public int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        public int Activate(
            in Guid iid,
            int clsCtx,
            nint activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object instance);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig]
        public int RegisterControlChangeNotify(nint notify);

        [PreserveSig]
        public int UnregisterControlChangeNotify(nint notify);

        [PreserveSig]
        public int GetChannelCount(out int count);

        [PreserveSig]
        public int SetMasterVolumeLevel(float levelDb, nint eventContext);

        [PreserveSig]
        public int SetMasterVolumeLevelScalar(float level, nint eventContext);

        [PreserveSig]
        public int GetMasterVolumeLevel(out float levelDb);

        [PreserveSig]
        public int GetMasterVolumeLevelScalar(out float level);

        [PreserveSig]
        public int SetChannelVolumeLevel(int channel, float levelDb, nint eventContext);

        [PreserveSig]
        public int SetChannelVolumeLevelScalar(int channel, float level, nint eventContext);

        [PreserveSig]
        public int GetChannelVolumeLevel(int channel, out float levelDb);

        [PreserveSig]
        public int GetChannelVolumeLevelScalar(int channel, out float level);

        [PreserveSig]
        public int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, nint eventContext);

        [PreserveSig]
        public int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    /// <summary>
    /// Changes the default playback device's master volume with a function of its current level.
    /// </summary>
    /// <param name="change">Computes the new level from the current one, both from 0 to 1.</param>
    /// <param name="unmuteWhenRaised">
    /// Clear mute when the new level is higher, as the volume-up key does. Without it, turning the
    /// wheel up on a muted device would appear to do nothing.
    /// </param>
    /// <returns>The levels before and after.</returns>
    /// <exception cref="COMException">A Core Audio call failed, for example with no playback device.</exception>
    /// <remarks>Call from a thread-pool thread.</remarks>
    internal static (float Before, float After) Change(Func<float, float> change, bool unmuteWhenRaised)
    {
        ArgumentNullException.ThrowIfNull(change);

        Type enumeratorType = Type.GetTypeFromCLSID(_mmDeviceEnumeratorClsid, throwOnError: true)!;
        var enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumeratorType)!;
        IMMDevice? device = null;
        object? activated = null;

        try
        {
            ThrowIfFailed(enumerator.GetDefaultAudioEndpoint(ERender, EConsole, out device));
            ThrowIfFailed(device.Activate(in _audioEndpointVolumeIid, ClsctxInprocServer, 0, out activated));

            var volume = (IAudioEndpointVolume)activated;
            ThrowIfFailed(volume.GetMasterVolumeLevelScalar(out float before));

            float after = change(before);
            ThrowIfFailed(volume.SetMasterVolumeLevelScalar(after, 0));

            if (unmuteWhenRaised && after > before)
            {
                ThrowIfFailed(volume.GetMute(out bool muted));
                if (muted)
                {
                    ThrowIfFailed(volume.SetMute(false, 0));
                }
            }

            return (before, after);
        }
        finally
        {
            // Released now rather than when the finaliser gets to them. Each wheel notch builds a
            // fresh chain, so leaving them would pile up references to the endpoint.
            Release(activated);
            Release(device);
            Release(enumerator);
        }
    }

    private static void ThrowIfFailed(int hr)
    {
        if (hr < 0)
        {
            Marshal.ThrowExceptionForHR(hr);
        }
    }

    private static void Release(object? instance)
    {
        if (instance is not null && Marshal.IsComObject(instance))
        {
            _ = Marshal.FinalReleaseComObject(instance);
        }
    }
}
