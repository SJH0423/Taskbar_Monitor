# Taskbar Monitor

**[한국어](#한국어)** · **[English](#english)**

![작업표시줄에 나온 모습 / How it looks in the taskbar](images/taskbar.png)

## 한국어

Windows 11 작업표시줄에 CPU 와 GPU 의 온도 · 사용률 · 클럭 · 전력 · 메모리를 두 줄로 보여 줍니다. 1초마다 새로 읽습니다.

### 왜 만들었나

작업표시줄에 온도를 띄워 주는 프로그램은 이미 많습니다. 그런데 CPU 온도까지 보려면 PawnIO 드라이버나 HWiNFO 같은 것을 따로 깔아야 하는 경우가 많습니다. 온도 하나 보자고 그런 걸 더 깔기 싫어서 직접 만들었습니다.

AMD CPU 와 NVIDIA 그래픽카드를 쓰는 PC 가 기준입니다. 제조사가 주는 두 가지, **AMD Ryzen Master** 와 **NVIDIA 그래픽 드라이버**로만 읽고, 나머지는 Windows 가 알려 주는 값을 씁니다.

| | 온도 | 사용률 | 클럭 | 전력 | 팬 | 메모리 |
|---|---|---|---|---|---|---|
| CPU | Ryzen Master | Windows | Windows | Windows | 지금은 안 나옴 | Windows |
| GPU | NVIDIA 드라이버 | NVIDIA 드라이버 | NVIDIA 드라이버 | NVIDIA 드라이버 | NVIDIA 드라이버 | NVIDIA 드라이버 |

### 지금 안 되는 것

- **CPU 팬 RPM 은 지금 못 가져옵니다.** 팬 회전수는 CPU 가 아니라 메인보드의 칩이 재는 값이라 Ryzen Master 로는 나오지 않습니다. 읽으려면 결국 다른 드라이버가 있어야 해서, 그 칸은 "–" 로 둡니다.
- **CPU 온도는 직접 확인한 Ryzen Master 판에서만 나옵니다.** 지금은 3.1.2.5621 하나입니다. Ryzen Master 에는 CPU 설정을 바꾸는 기능도 들어 있어서, 확인하지 않은 판은 아예 부르지 않고 "–" 로 둡니다.
- 작업표시줄 아이콘을 왼쪽 정렬로 쓰면 자리가 없어 나오지 않습니다. 가운데 정렬(기본값)에서 씁니다.
- 주 모니터의 작업표시줄에만 나옵니다.

### 필요한 것

- Windows 11 (64비트)
- CPU 온도: AMD Ryzen Master 3.1.2.5621 (AMD 가 Ryzen 5000 시리즈 이상용으로 내놓은 판)
- GPU 줄: NVIDIA 그래픽카드와 드라이버

없는 쪽은 "–" 로 나오고 나머지는 그대로 나옵니다.

### 쓰는 법

1. 이 페이지 위쪽의 초록색 **Code** 단추 → **Download ZIP** 으로 받아 압축을 풉니다.
2. `build.cmd` 를 두 번 클릭합니다. Windows 에 들어 있는 컴파일러가 `out` 폴더에 프로그램 두 개를 만듭니다. 개발 도구를 깔 필요는 없습니다.
3. `out\TaskbarMonitor.exe` 를 실행하면 날씨 단추 오른쪽에 숫자가 나옵니다.
4. CPU 온도까지 보려면 `out\TaskbarMonitorCpu.exe` 도 실행하고, Windows 가 물으면 **예** 를 누릅니다. PC 를 다시 켜면 두 프로그램을 다시 실행해야 합니다.

- **끄기** 숫자 위에서 오른쪽 클릭 → **종료**. CPU 온도를 읽는 쪽은 1분쯤 뒤에 저절로 꺼집니다.
- **없애기** 끄고 나서 폴더를 지우면 끝입니다.
- **CPU 온도가 계속 "–" 이면** `out\TaskbarMonitorCpu.log` 에 까닭이 적혀 있습니다.

### 이 프로그램이 하는 일과 하지 않는 일

- 드라이버 · 서비스 · 시작 프로그램을 등록하지 않고, 인터넷에 접속하지 않습니다.
- 탐색기 안으로 코드를 넣지 않습니다. 작업표시줄에 창 하나를 붙일 뿐입니다.
- 관리자 권한은 CPU 온도를 읽는 `TaskbarMonitorCpu.exe` 만 씁니다. AMD 드라이버가 관리자에게만 열리기 때문입니다. 1초에 한 번 값을 읽기만 하고, 설정을 바꾸는 기능은 부르지 않습니다.
- AMD 와 NVIDIA 의 파일은 들어 있지 않습니다. 각자 PC 에 깔려 있는 것을 부르기만 합니다.

### 확인한 환경

Windows 11 (빌드 26300) · Ryzen 7 9800X3D · GeForce RTX 4090 · Ryzen Master 3.1.2.5621 · 화면 배율 125%. 다른 환경에서는 아직 확인하지 못했습니다.

AMD · Ryzen · NVIDIA · GeForce 는 각 회사의 상표입니다. 이 프로그램은 두 회사와 관계가 없습니다.

---

## English

Shows CPU and GPU temperature, load, clock, power and memory in two rows in the Windows 11 taskbar, refreshed every second.

### Why

Plenty of programs already put temperatures in the taskbar. But to show the CPU temperature, many of them need something extra installed first, such as the PawnIO driver or HWiNFO. I did not want to install any of that just to see a temperature, so I made this.

It is meant for PCs with an AMD CPU and an NVIDIA graphics card. It reads only from what the two makers provide, **AMD Ryzen Master** and the **NVIDIA graphics driver**, and takes the rest from Windows itself.

| | Temperature | Load | Clock | Power | Fan | Memory |
|---|---|---|---|---|---|---|
| CPU | Ryzen Master | Windows | Windows | Windows | not available yet | Windows |
| GPU | NVIDIA driver | NVIDIA driver | NVIDIA driver | NVIDIA driver | NVIDIA driver | NVIDIA driver |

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
