# maui-windows

The MAUI sample on Windows (Windows App SDK, unpackaged) in a Parallels virtual machine.

**None of its checks has ever run** (2026-12-14): the virtual machine was in use. What is proven, how to run it when the
machine is free, and what is not available: [windows/README.md](../windows/README.md).

`maui/windows_main.py` runs the shared MAUI checks and those of `maui/checks_windows.py` on the device `maui/windows.py`. The sample
is a Debug build, for its DevFlow agent; the window is as narrow as a phone, as the shared checks expect.
