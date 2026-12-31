// 깔려 있는 AMD Ryzen Master 의 라이브러리로 CPU 온도를 읽는다. 새로 까는 것은 없다
//   부르는 순서와 자료 모양은 AMD 가 개발자에게 공개한 Ryzen Master Monitoring SDK 의 것이다
//   (같은 순서를 쓰는 공개 소스: github.com/davidwilliams-crypto/gotm · github.com/ExplodingCB/tempmanager)
//   SDK 와 달리, 깔려 있는 라이브러리에는 CPU 설정을 바꾸는 함수도 들어 있다. 그래서 이 프로그램으로 실제로 읽어 본 판의
//   파일일 때만 부르고, 모르는 판이면 아무것도 부르지 않고 그만둔다
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

// 한 번 읽은 값. 전력과 코어 수는 자료를 제대로 짚었는지 맞춰 보는 데 쓴다
struct CpuValues
{
    public int Cores;
    public double Temperature, TemperatureLimit, Power, PowerLimit;     // °C · °C · W · W

    // 엉뚱한 자리를 읽었으면 이 넷이 함께 맞을 수 없다
    public bool LooksRight
    {
        get { return Cores >= 1 && Cores <= 256 && TemperatureLimit >= 50 && TemperatureLimit <= 115 && PowerLimit >= 5 && PowerLimit <= 3000 && Temperature > 0 && Temperature < 125; }
    }

    public override string ToString()
    {
        return string.Format("CPU {0:0.0}°C (한계 {1:0}°C) · 전력 {2:0.0} W (한도 {3:0} W) · 코어 {4}개", Temperature, TemperatureLimit, Power, PowerLimit, Cores);
    }
}

enum ReadResult { Good, Bad, Busy }     // Busy = 다른 프로그램이 CPU 와 말하는 중이라 이번은 건너뜀

sealed class RyzenMaster : IDisposable
{
    // 실제로 읽어 본 판: 파일 지문(SHA-256)과, 자료에서 온도가 놓이는 자리 (판에 따라 다르다)
    struct Release
    {
        public string Version, Platform, Device;
        public int TemperatureAt;
    }

    static readonly Release[] Checked =
    {
        new Release
        {
            Version = "3.1.2.5621", TemperatureAt = 0x48,
            Platform = "10748bf52cbdd9e75d2e234ccd7a0e8d0a59e0bc76702fb22e4dee8fbf1348e2",
            Device = "f95a863e429a604767ac9f3860ce52ee5299acaceb37e73d6bb630eef3c2abac"
        }
    };

    const string InstallKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\AMD\RyzenMaster";
    const string CpuKey = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0";

    // SDK 가 정한 함수 순서 (C++ 객체의 가상 함수 번호)
    const int PlatformInit = 0, PlatformUnInit = 1, PlatformManager = 2;    // IPlatform
    const int ManagerDevice = 2;                                            // IDeviceManager.GetDevice
    const int DeviceType = 7;                                               // IDevice.GetType
    const int CpuParameters = 17;                                           // ICPUEx.GetCPUParameters
    const int Cpu = 0;                                                      // 장치 종류: CPU

    // SDK 의 CPUParameters: 코어 수는 앞쪽에 있고, 나머지는 온도 뒤로 늘 같은 간격이다
    const int CoresAt = 0x08, PowerLimitAfter = 0x20, PowerAfter = 0x24, TemperatureLimitAfter = 0x40, BufferSize = 512;

    const uint SearchDllFolder = 0x100, SearchSystem32 = 0x800;

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr GetPlatformFunc();
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.I1)] delegate bool InitFunc(IntPtr self, IntPtr boardVendor, [MarshalAs(UnmanagedType.I1)] bool cpuOnly);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.I1)] delegate bool UnInitFunc(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr GetManagerFunc(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr GetDeviceFunc(IntPtr self, int type, uint index);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetTypeFunc(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetCpuParametersFunc(IntPtr self, IntPtr parameters);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string path, IntPtr reserved, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr GetProcAddress(IntPtr module, string name);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool GetProcessAffinityMask(IntPtr process, out UIntPtr mask, out UIntPtr system);
    [DllImport("kernel32.dll")] static extern UIntPtr SetThreadAffinityMask(IntPtr thread, UIntPtr mask);

    readonly IntPtr buffer = Marshal.AllocHGlobal(BufferSize);
    readonly byte[] zeros = new byte[BufferSize];
    readonly Mutex bus = OpenBusLock();
    int temperatureAt;
    IntPtr platform, cpu;
    GetCpuParametersFunc read;

    public RyzenMaster()
    {
        try { Open(); }
        catch { Dispose(); throw; }
    }

    void Open()
    {
        if (Registry.GetValue(CpuKey, "VendorIdentifier", null) as string != "AuthenticAMD") throw new InvalidOperationException("AMD CPU 가 아닙니다");

        // AMD SDK 가 다른 폴더에 있다고 알려 주는 변수들 (AMDRMMONITORSDKPATH 등). 우리는 Ryzen Master 와 함께 깔린 것만 쓴다
        string other = SdkPathVariable();
        if (other != null) throw new InvalidOperationException("환경 변수 " + other + " 가 있어 그만둡니다");

        var root = Registry.GetValue(InstallKey, "InstallationPath", null) as string;
        if (root == null) throw new InvalidOperationException("Ryzen Master 가 깔려 있지 않습니다");
        string path = Path.Combine(root, "bin", "Platform.dll");
        temperatureAt = FindRelease(path, Path.Combine(root, "bin", "Device.dll")).TemperatureAt;

        IntPtr module = LoadLibraryEx(path, IntPtr.Zero, SearchDllFolder | SearchSystem32);
        if (module == IntPtr.Zero) throw new InvalidOperationException("Platform.dll 을 열지 못했습니다 (오류 " + Marshal.GetLastWin32Error() + ")");
        IntPtr start = GetProcAddress(module, "GetPlatform");
        if (start == IntPtr.Zero) throw new InvalidOperationException("Platform.dll 에 GetPlatform 이 없습니다");

        if (!Alone(5000, delegate { Connect(Function<GetPlatformFunc>(start)()); }))
            throw new InvalidOperationException("다른 프로그램이 CPU 와 말하는 중이라 시작하지 못했습니다");
        BackToNormal();
    }

    void Connect(IntPtr found)
    {
        // 마지막 인자 = CPU 만 쓴다. 꼭 true 여야 한다: false 면 라이브러리가 BIOS 쪽까지 준비한다
        if (!Method<InitFunc>(found, PlatformInit)(found, IntPtr.Zero, true)) throw new InvalidOperationException("AMD 라이브러리가 준비되지 않았습니다 (모르는 CPU 이거나 드라이버를 열지 못함)");
        platform = found;

        IntPtr manager = Method<GetManagerFunc>(platform, PlatformManager)(platform);
        IntPtr device = manager == IntPtr.Zero ? IntPtr.Zero : Method<GetDeviceFunc>(manager, ManagerDevice)(manager, Cpu, 0);
        if (device == IntPtr.Zero || Method<GetTypeFunc>(device, DeviceType)(device) != Cpu) throw new InvalidOperationException("AMD 라이브러리에서 CPU 를 찾지 못했습니다");
        read = Method<GetCpuParametersFunc>(device, CpuParameters);
        cpu = device;
    }

    // AMD 는 1초에 한 번까지만 부르라고 한다
    public ReadResult Read(out CpuValues values)
    {
        var now = new CpuValues();
        int error = -1;
        Marshal.Copy(zeros, 0, buffer, BufferSize);
        bool ours = Alone(100, delegate { error = read(cpu, buffer); });
        if (ours && error == 0)
        {
            now.Cores = Marshal.ReadInt32(buffer, CoresAt);
            now.Temperature = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buffer, temperatureAt));
            now.TemperatureLimit = Float(temperatureAt + TemperatureLimitAfter);
            now.Power = Float(temperatureAt + PowerAfter);
            now.PowerLimit = Float(temperatureAt + PowerLimitAfter);
        }
        values = now;
        return !ours ? ReadResult.Busy : error == 0 && now.LooksRight ? ReadResult.Good : ReadResult.Bad;
    }

    float Float(int at) { return BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(buffer, at)), 0); }

    static string SdkPathVariable()
    {
        foreach (string name in Environment.GetEnvironmentVariables().Keys)
            if (name.StartsWith("AMDRM", StringComparison.OrdinalIgnoreCase) && name.EndsWith("SDKPATH", StringComparison.OrdinalIgnoreCase)) return name;
        return null;
    }

    static Release FindRelease(string platformPath, string devicePath)
    {
        string platform = Hash(platformPath), device = Hash(devicePath);
        foreach (Release r in Checked) if (r.Platform == platform && r.Device == device) return r;
        throw new InvalidOperationException("깔려 있는 Ryzen Master " + FileVersionInfo.GetVersionInfo(platformPath).FileVersion + " 은 아직 확인하지 않은 판이라 부르지 않습니다");
    }

    static string Hash(string path)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream file = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
    }

    // CPU 센서를 읽는 프로그램끼리 겹치지 않으려고 함께 쓰는 잠금 (LibreHardwareMonitor 등과 같은 이름)
    static Mutex OpenBusLock()
    {
        const string name = @"Global\Access_PCI";
        const MutexRights use = MutexRights.Synchronize | MutexRights.Modify;
        var access = new MutexSecurity();
        access.AddAccessRule(new MutexAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null), use, AccessControlType.Allow));
        bool created;
        try { return new Mutex(false, name, out created, access); }
        catch (UnauthorizedAccessException) { return Mutex.OpenExisting(name, use); }       // 다른 프로그램이 먼저 만들어 둔 것
    }

    bool Alone(int waitMs, Action talk)
    {
        bool ours;
        try { ours = bus.WaitOne(waitMs); }
        catch (AbandonedMutexException) { ours = true; }        // 쥐고 있던 프로그램이 그대로 죽었다 → 우리가 쥔 것이다
        if (!ours) return false;
        try { talk(); }
        finally { bus.ReleaseMutex(); }
        return true;
    }

    // 준비 과정이 이 스레드를 첫 코어에 묶고 스레드 우선순위를 높인 채로 남긴다 → 되돌린다
    static void BackToNormal()
    {
        UIntPtr mask, system;
        if (GetProcessAffinityMask(GetCurrentProcess(), out mask, out system)) SetThreadAffinityMask(GetCurrentThread(), mask);
        using (Process self = Process.GetCurrentProcess())
            foreach (ProcessThread thread in self.Threads)
            {
                try { thread.PriorityLevel = ThreadPriorityLevel.Normal; }
                catch (SystemException) { }     // 그 사이 끝난 스레드
            }
    }

    // C++ 객체의 index 번째 가상 함수
    static T Method<T>(IntPtr self, int index) where T : class
    {
        return Function<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), index * IntPtr.Size));
    }

    static T Function<T>(IntPtr address) where T : class
    {
        return (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
    }

    public void Dispose()
    {
        read = null;
        cpu = IntPtr.Zero;
        if (platform == IntPtr.Zero) return;
        Method<UnInitFunc>(platform, PlatformUnInit)(platform);
        platform = IntPtr.Zero;
    }
}
