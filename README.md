# Taskbar Monitor

![How it looks in the taskbar](images/taskbar.png)

Shows CPU and GPU temperature, load, clock, power and memory in two rows in the Windows 11 taskbar, refreshed every second.

### Why

Plenty of programs already put temperatures in the taskbar. But to show the CPU temperature, many of them need something extra installed first, such as the PawnIO driver or HWiNFO. I did not want to install any of that just to see a temperature, so I made this.

It is meant for PCs with an AMD CPU and an NVIDIA graphics card. It reads only from what the two makers provide, **AMD Ryzen Master** and the **NVIDIA graphics driver**, and takes the rest from Windows itself.

| | Temperature | Load | Clock | Power | Fan | Memory |
|---|---|---|---|---|---|---|
| CPU | Ryzen Master | Windows | Windows | Windows | not available yet | Windows |
| GPU | NVIDIA driver | NVIDIA driver | NVIDIA driver | NVIDIA driver | NVIDIA driver | NVIDIA driver |

### How the numbers are measured

- **CPU clock** is an average over all cores, weighted by how much work each core did in the last second. A core that is busy counts a lot and an idle core hardly counts, so the number shows the speed at which work is actually being done. It is not the clock of the fastest core.
- **CPU load** is the share of the last second in which the CPU was busy, averaged over all logical processors.
- **CPU power** is the power of the whole processor package, not only the cores.
- **GPU clock** is the graphics clock reported by the NVIDIA driver.
- **Memory** is the amount in use right now: system RAM in the CPU row, graphics memory in the GPU row.

### What does not work yet

- **No CPU fan RPM for now.** Fan speed is measured by a chip on the motherboard, not by the CPU, so Ryzen Master does not provide it. Reading it would need yet another driver, so that cell shows "–".
- **The CPU temperature works only with Ryzen Master versions I have checked myself.** Right now that is 3.1.2.5621 only. Ryzen Master also contains functions that change CPU settings, so with an unchecked version the program calls nothing at all and shows "–".
- With left-aligned taskbar icons there is no room, so nothing is shown. Use the default centred icons.
- Only the taskbar of the main display is supported.

### Requirements

- Windows 11 (64-bit)
- CPU temperature: AMD Ryzen Master 3.1.2.5621 (the version AMD offers for Ryzen 5000 Series and later)
- GPU row: an NVIDIA graphics card with its driver

Whatever is missing shows "–"; everything else keeps working.

### How to use

1. Click the green **Code** button at the top of this page, choose **Download ZIP** and unpack it.
2. Double-click `build.cmd`. The compiler that comes with Windows builds two programs into the `out` folder. No development tools are needed.
3. Run `out\TaskbarMonitor.exe`. The numbers appear to the right of the weather button.
4. For the CPU temperature, also run `out\TaskbarMonitorCpu.exe` and answer **Yes** when Windows asks. After a restart of the PC, start both programs again.

- **Quit:** right-click the numbers → **종료 (Exit)**. The CPU temperature reader closes by itself about a minute later.
- **Remove:** quit, then delete the folder. That is all.
- **If the CPU temperature stays "–"**, the reason is written in `out\TaskbarMonitorCpu.log` (in Korean).

### What it does and does not do

- It registers no driver, service or startup entry, and it does not connect to the internet.
- It puts no code inside Explorer. It only attaches one window to the taskbar.
- Only `TaskbarMonitorCpu.exe`, which reads the CPU temperature, uses administrator rights, because AMD's driver opens for administrators only. It reads values once per second and never calls the functions that change settings.
- It contains no AMD or NVIDIA files. It only calls what is already installed on your PC.

### Tested on

Windows 11 (build 26300) · Ryzen 7 9800X3D · GeForce RTX 4090 · Ryzen Master 3.1.2.5621 · 125% display scaling. Nothing else has been tested yet.

AMD, Ryzen, NVIDIA and GeForce are trademarks of their owners. This program is not affiliated with either company.
