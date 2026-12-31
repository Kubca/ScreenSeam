using System.Runtime.InteropServices;

namespace ScreenSeam.Sound;

internal sealed class WindowsMixer : ISoundMixer
{
    private const string Channel = "windows";
    private const int Playback = 0;
    private const int Multimedia = 1;

    private static readonly PropertyKey NameKey = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
    private static readonly PropertyKey KindKey = new(new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"), 0);

    private readonly IDeviceEnumerator _devices = (IDeviceEnumerator)new DeviceEnumerator();

    public Task<SoundChannels?> ReadChannels()
    {
        SoundOutput[] outputs = ReadOutputs();
        var current = new Dictionary<string, string>();
        if (_devices.GetDefaultAudioEndpoint(Playback, Multimedia, out IDevice? device) == 0)
        {
            current[Channel] = device!.GetId();
        }

        return Task.FromResult<SoundChannels?>(new SoundChannels(outputs, current));
    }

    public Task SetOutput(string channel, string output)
    {
        var policy = (IPolicyConfig)new PolicyConfig();
        const int console = 0;
        policy.SetDefaultEndpoint(output, console);
        policy.SetDefaultEndpoint(output, Multimedia);
        return Task.CompletedTask;
    }

    public void Forget()
    {
    }

    public SoundOutput[] ReadOutputs()
    {
        const uint active = 1;
        IDeviceCollection all = _devices.EnumAudioEndpoints(Playback, active);
        var found = new SoundOutput[all.GetCount()];
        for (uint i = 0; i < found.Length; i++)
        {
            IDevice device = all.Item(i);
            IPropertyStore properties = device.OpenPropertyStore(0);
            const int digitalDisplay = 9;
            found[i] = new SoundOutput(device.GetId(), ReadValue(properties, NameKey) as string ?? string.Empty, ReadValue(properties, KindKey) is uint and digitalDisplay);
        }

        return found;
    }

    private static object? ReadValue(IPropertyStore properties, PropertyKey key)
    {
        properties.GetValue(key, out PropertyValue value);
        const ushort number = 19, text = 31;
        object? read = value.Kind switch
        {
            number => (uint)value.Data,
            text => Marshal.PtrToStringUni(value.Data),
            _ => null,
        };
        PropVariantClear(ref value);
        return read;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct PropertyKey(Guid Group, int Id);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyValue
    {
        public ushort Kind, Reserved1, Reserved2, Reserved3;
        public nint Data, More;
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropertyValue value);

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator;

    [ComImport]
    [Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfig;

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceEnumerator
    {
        IDeviceCollection EnumAudioEndpoints(int flow, uint states);

        [PreserveSig]
        int GetDefaultAudioEndpoint(int flow, int role, out IDevice? device);
    }

    [ComImport]
    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceCollection
    {
        uint GetCount();

        IDevice Item(uint index);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        nint Activate(in Guid kind, uint context, nint options);

        IPropertyStore OpenPropertyStore(uint access);

        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetId();
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        uint GetCount();

        PropertyKey GetAt(uint index);

        void GetValue(in PropertyKey key, out PropertyValue value);
    }

    [ComImport]
    [Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        void GetMixFormat();

        void GetDeviceFormat();

        void ResetDeviceFormat();

        void SetDeviceFormat();

        void GetProcessingPeriod();

        void SetProcessingPeriod();

        void GetShareMode();

        void SetShareMode();

        void GetPropertyValue();

        void SetPropertyValue();

        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string device, int role);
    }
}
