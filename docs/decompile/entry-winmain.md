---
title: Entry Point and WinMain
summary: Decompilation of the CRT entry stub and WinMain for Game.exe. Covers startup sequence, game loop, and shutdown.
kind: reference
status: active
audience: both
last_verified: 2026-04-20
source_paths:
  - OGData/Game.exe
related:
  - index.md
  - ../concepts/reverse-engineering.md
---

# Entry Point and WinMain

## Binary Facts

- Format: 32-bit Windows PE (MSVC)
- Base address: `0x00400000`
- Entry point: `0x008746ec`
- Start address confirmed by `objdump -f Game.exe`

---

## `entry` — `0x008746ec` (CRT startup)

Standard MSVC CRT startup stub. Gathers Windows version, initializes the C runtime, then calls WinMain.

### Pseudocode (Ghidra)

```c
void entry(void) {
    // SEH frame setup
    local_8 = 0xffffffff;
    puStack_c = &DAT_00947398;   // exception handler table
    puStack_10 = &LAB_00872ff4;  // unwind handler
    ExceptionList = &pvStack_14;

    // Windows version detection → stored at 0x00c63bc0/c4/bc/b8
    DVar1 = GetVersion();
    _DAT_00c63bc4 = DVar1 >> 8 & 0xff;   // minor version
    _DAT_00c63bc0 = DVar1 & 0xff;         // major version
    _DAT_00c63bbc = major * 0x100 + minor;
    _DAT_00c63bb8 = DVar1 >> 0x10;        // build number

    FUN_008778c8(1);   // heap init — exits on failure (FUN_00874819(0x1c))
    FUN_008774ec();    // CRT init (errno, locale, etc.) — exits on failure (0x10)
    FUN_0087d1a5();    // global C++ constructors
    DAT_00c66004 = GetCommandLineA();
    DAT_00c63c14 = FUN_0087f455();  // parse command line → argc/argv
    FUN_0087f208();    // stdio init
    FUN_0087f14f();    // file descriptor init
    FUN_0087043a();    // pre-WinMain init

    GetStartupInfoA(&local_60);
    uVar3 = FUN_0087f0f7();  // nCmdShow from startup info

    // nShowCmd: from STARTUPINFO.wShowWindow if STARTF_USESHOWWINDOW set, else SW_SHOWDEFAULT (10)
    uVar4 = (local_60.dwFlags & 1) ? local_60.wShowWindow : 10;

    // WinMain(hInstance, NULL, lpCmdLine, nCmdShow)
    pHVar5 = GetModuleHandleA(NULL);
    uVar3 = thunk_FUN_004b5970(pHVar5, 0, uVar3, uVar4);

    FUN_00870467(uVar3);   // exit(wParam)
    FUN_0087e853(...);     // atexit / cleanup
}
```

### Globals written

| Address | Type | Value |
|---------|------|-------|
| `0x00c63bc0` | BYTE | Windows major version |
| `0x00c63bc4` | BYTE | Windows minor version |
| `0x00c63bbc` | WORD | Combined version |
| `0x00c63bb8` | DWORD | Build number |
| `0x00c66004` | LPSTR | Raw command line (GetCommandLineA) |
| `0x00c63c14` | parsed argv | From `FUN_0087f455` |

---

## `WinMain` — `0x004b5970`

The real application entry. Handles init, the Win32 message + game loop, and shutdown.

### Pseudocode (Ghidra, annotated)

```c
WPARAM WinMain(HINSTANCE hInstance, HINSTANCE hPrevInstance, LPSTR lpCmdLine, int nCmdShow) {

    // Save mouse cursor area (SPI_GETWORKAREA = 0x30 / SPI_SETWORKAREA = 0x2F)
    // 0x61 = SPI_SETMOUSESPEED — saves current mouse speed for restore on exit
    SystemParametersInfoA(0x61, 1, saved_mouse_param, 0);

    if (!thunk_FUN_004bd530()) return;  // pre-init check (D3D/DirectX availability?)

    // Store WinMain parameters in globals
    _DAT_00a2bcc8 = hPrevInstance;   // 0 always in Win32
    DAT_00a2ca3c  = hInstance;
    _DAT_00a2c564 = lpCmdLine;
    _DAT_00a2bcc4 = nCmdShow;

    // --- Init sequence ---
    FUN_007d0e70(hInstance);        // App/window class registration + creation
    FUN_00870fe3(buf, 0x104);       // GetModuleFileName → exe path
    FUN_007cbba0(exe_path);         // SetCurrentDirectory to exe dir
    thunk_FUN_00768d20(&engine);    // Engine struct zero-init
    thunk_FUN_00768e90(&engine);    // Engine struct populate
    handle = thunk_FUN_00771380();  // Get engine/display handle
    thunk_FUN_0076cb20(&engine, handle);
    thunk_FUN_004b63d0();           // Config system init
    // ... renderer + game systems (see table in index.md) ...
    DAT_00a2cc9c = RegisterWindowMessageA("MSWHEEL_ROLLMSG");

    // State flags at DAT_00a2c9f4:
    //   bit 0 = running
    //   bit 1 = quit requested
    //   bit 2 = post-init done (one-shot)
    DAT_00a2c9f4 |= 1;   // set running

    // --- Win32 + game loop ---
    while (!(DAT_00a2c9f4 & 2)) {
        // Drain Win32 message queue
        while (PeekMessageA(&msg, NULL, 0, 0, 0)) {
            if (!GetMessageA(&msg, NULL, 0, 0)) goto shutdown;
            TranslateMessage(&msg);
            DispatchMessageA(&msg);
        }
        if (DAT_00a2c9f4 & 1) {
            if (!(DAT_00a2c9f4 & 4)) {
                if (!thunk_FUN_004468e0()) { DAT_00a2c9f4 |= 2; continue; }
                thunk_FUN_00428d70();       // render frame
                thunk_FUN_004aaf90(0);      // process input/events
                thunk_FUN_00497380();       // world update A
                thunk_FUN_004973a0();       // world update B
                thunk_FUN_004486b0(DAT_00a2c918);  // UI update
                thunk_FUN_00497a30();       // park sim tick
                if (!thunk_FUN_004a0510()) { DAT_00a2c9f4 |= 2; continue; }
                thunk_FUN_006a1400();       // one-shot post-init
                DAT_00a2c9f4 |= 4;         // mark post-init done
            }
            // Sound system (created lazily if NULL)
            if (!DAT_00bfe21c) DAT_00bfe21c = new(0x404) → thunk_FUN_00755c70();
            thunk_FUN_00756e10();           // sound update
            flags = thunk_FUN_006a1e10();
            DAT_00a2c9f4 |= flags;
        }
    }

shutdown:
    SystemParametersInfoA(0x61, 0, saved_mouse_param, 0);  // restore mouse speed
    thunk_FUN_00650c90();    // renderer shutdown
    thunk_FUN_00497790();    // world teardown
    thunk_FUN_006a1ee0();    // game systems teardown
    // ... display + config save + memory teardown ...
    return msg.wParam;
}
```

### Key globals

| Address | Role |
|---------|------|
| `0x00a2c9f4` | Loop state flags (bit0=running, bit1=quit, bit2=postinit done) |
| `0x00a2ca3c` | hInstance |
| `0x00a2bcc8` | hPrevInstance |
| `0x00a2c564` | lpCmdLine |
| `0x00a2bcc4` | nCmdShow |
| `0x00a2c918` | UI handle (passed to UI_Update) |
| `0x00a2cc9c` | MSWHEEL_ROLLMSG registered message ID |
| `0x00c0449c` | Renderer object pointer |
| `0x00bfe21c` | Sound system object pointer |

### Object allocation pattern

Both renderer (`0x00c0449c`) and sound (`0x00bfe21c`) follow the same pattern:
```c
ptr = operator_new(SIZE);
if (ptr) ptr = Constructor(ptr);
else ptr = NULL;
```
Renderer: `operator_new(0x204)` → `thunk_FUN_00774f90()` (constructor)
Sound: `operator_new(0x404)` → `thunk_FUN_00755c70()` (constructor)

Object sizes give struct layout upper bounds: renderer ≤ 0x204 bytes, sound ≤ 0x404 bytes.

---

## Next: Decompile

Priority callees not yet documented:

1. `FUN_007d0e70` — App/window init (receives hInstance)
2. `thunk_FUN_004468e0` — Frame tick (drives game logic)
3. `thunk_FUN_00428d70` — Render frame
4. `thunk_FUN_00497290` — World init
5. `thunk_FUN_004b63d0` — Config init
6. `thunk_FUN_00774f90` — Renderer constructor
7. `thunk_FUN_00755c70` — Sound constructor
