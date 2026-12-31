// Windows 성능 카운터 — CPU 사용률 · 클럭 · 전력 (관리자 권한도 드라이버도 필요 없다)
using System;
using System.Runtime.InteropServices;

sealed class Pdh
{
    const uint PDH_FMT_DOUBLE = 0x00000200;
    const uint PDH_FMT_NOCAP100 = 0x00008000;   // 부스트 중에는 100% 를 넘는다

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    struct CounterValue
    {
        [FieldOffset(0)] public uint Status;
        [FieldOffset(8)] public double Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhOpenQueryW(string source, IntPtr userData, out IntPtr query);

    // English = 한글 Windows 에서도 영어 이름으로 찾는다
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out CounterValue value);

    // 클럭과 전력의 카운터는 가끔(몇 분 ~ 몇 시간에 한 번) 한 바퀴를 돌아 그 1초의 값을 셈할 수 없다 → 바로 앞 값을 쓴다
    struct Held
    {
        double? last;
        int tick;

        public double? Update(double? now)
        {
            if (now.HasValue) { last = now; tick = Environment.TickCount; }
            else if (unchecked(Environment.TickCount - tick) > 2500) last = null;
            return last;
        }
    }

    IntPtr query, load, performance, baseClock, power;
    Held clock, watts;

    void Open()
    {
        uint rc = PdhOpenQueryW(null, IntPtr.Zero, out query);
        if (rc != 0) throw new InvalidOperationException("PdhOpenQuery 0x" + rc.ToString("X8"));
        load = Add(@"\Processor Information(_Total)\% Processor Time");
        performance = Add(@"\Processor Information(_Total)\% Processor Performance");
        baseClock = Add(@"\Processor Information(_Total)\Processor Frequency");
        power = Add(@"\Energy Meter(RAPL_Package0_PKG)\Power");
    }

    IntPtr Add(string path)
    {
        IntPtr counter;
        return PdhAddEnglishCounterW(query, path, IntPtr.Zero, out counter) == 0 ? counter : IntPtr.Zero;
    }

    public void Read(Reading r)
    {
        if (query == IntPtr.Zero) Open();
        if (PdhCollectQueryData(query) != 0) return;

        r.CpuLoad = Value(load);

        // 작업 관리자와 같은 계산: 기본 클럭 × 지금 성능 비율
        double? ratio = Value(performance), mhz = Value(baseClock);
        r.CpuClock = clock.Update(mhz * ratio / 100 / 1000);

        double? milliwatt = Value(power);
        r.CpuPower = watts.Update(milliwatt > 0 ? milliwatt / 1000 : null);
    }

    static double? Value(IntPtr counter)
    {
        CounterValue v;
        if (counter == IntPtr.Zero) return null;
        if (PdhGetFormattedCounterValue(counter, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, IntPtr.Zero, out v) != 0) return null;
        return v.Status <= 1 ? (double?)v.Value : null;   // 0 · 1 = 정상 값
    }
}
