// NVIDIA 그래픽 카드 값 — 드라이버에 들어 있는 nvml.dll (nvidia-smi 가 쓰는 것과 같다)
using System;
using System.Runtime.InteropServices;

sealed class Nvml
{
    const string Dll = "nvml.dll";
    const double GB = 1024.0 * 1024 * 1024;

    [StructLayout(LayoutKind.Sequential)]
    struct Utilization { public uint Gpu, Memory; }

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryV2 { public uint Version; public ulong Total, Reserved, Free, Used; }

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlInit_v2();
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlShutdown();
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetTemperature(IntPtr device, uint sensor, out uint celsius);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetTemperatureThreshold(IntPtr device, uint type, out uint celsius);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out Utilization rates);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetClockInfo(IntPtr device, uint type, out uint mhz);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint milliwatt);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr device, out uint milliwatt);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetFanSpeed(IntPtr device, out uint percent);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] static extern int nvmlDeviceGetMemoryInfo_v2(IntPtr device, ref MemoryV2 memory);

    const uint GraphicsClock = 0;
    const uint MaxOperatingTemperature = 3;

    IntPtr device;
    bool connected;
    int lastTry = Environment.TickCount - RetryMs;
    const int RetryMs = 10000;

    public void Read(Reading r)
    {
        if (!connected && !Connect()) return;

        uint v;
        if (nvmlDeviceGetTemperature(device, 0, out v) != 0)
        {
            // 드라이버를 새로 깔았거나 GPU 가 초기화됨 → 끊고 10초 뒤 다시 잇는다
            connected = false;
            lastTry = Environment.TickCount;
            nvmlShutdown();
            return;
        }
        r.GpuTemp = v;

        Utilization u;
        if (nvmlDeviceGetUtilizationRates(device, out u) == 0) r.GpuLoad = u.Gpu;
        if (nvmlDeviceGetClockInfo(device, GraphicsClock, out v) == 0) r.GpuClock = v / 1000.0;
        if (nvmlDeviceGetPowerUsage(device, out v) == 0) r.GpuPower = v / 1000.0;
        if (nvmlDeviceGetFanSpeed(device, out v) == 0) r.GpuFan = v;

        var m = new MemoryV2();
        m.Version = (uint)Marshal.SizeOf(typeof(MemoryV2)) | (2u << 24);
        if (nvmlDeviceGetMemoryInfo_v2(device, ref m) == 0) r.VramUsed = m.Used / GB;

        if (nvmlDeviceGetTemperatureThreshold(device, MaxOperatingTemperature, out v) == 0 && v > 0) r.GpuTempLimit = v;
        if (nvmlDeviceGetEnforcedPowerLimit(device, out v) == 0 && v > 0) r.GpuPowerLimit = v / 1000.0;
    }

    bool Connect()
    {
        if (unchecked(Environment.TickCount - lastTry) < RetryMs) return false;
        lastTry = Environment.TickCount;
        if (nvmlInit_v2() != 0) return false;
        connected = nvmlDeviceGetHandleByIndex_v2(0, out device) == 0;
        if (!connected) nvmlShutdown();
        return connected;
    }
}
