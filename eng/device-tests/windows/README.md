# Windows targets: state and use

**No check of `maui-windows`, `uno-winappsdk` and `uno-windows-desktop` has ever run.** On 2026-12-14 the virtual machine was
in use all the time, so the targets reported every check as unavailable. What was proven that day:

- Both libraries and both samples, with the test hooks, build in the machine from 1f09439 and the branches of the MAUI and Uno
  targets.
- The driver starts, builds through it work, it tells that somebody uses the machine, and it cleans up after itself.

Not proven: the window, touch, mouse, key and screenshot commands of the driver, its UI Automation client, its changes of
the theme, contrast and text size settings, and every check. Expect the first run to find faults in the tests themselves
before it says something about the grid. Nor has any check been shown to be able to fail.

## Running them

The machine is the Parallels virtual machine `Windows 11 Dev` (`KUMIKO_WINDOWS_VM` names another): running, signed in, with the
.NET 10 SDK, git, developer mode, and a shared folder of the Mac that holds this checkout. Leave it alone for the whole run:
the tests send real touches, clicks and keys to the app in front.

```bash
KUMIKO_WINDOWS_VM_KEEP=1 eng/device-tests/run.sh --target uno-windows-desktop --filter base.   # the first time, a few checks
KUMIKO_WINDOWS_VM_KEEP=1 eng/device-tests/run.sh --target uno-windows-desktop --no-build
python3 eng/device-tests/windows/vm.py clean                                                  # removes what KEEP left
eng/device-tests/run.sh --target maui-windows --target uno-winappsdk                          # builds, runs and cleans up
```

A run starts its checks when nobody has used the machine for 5 minutes. It waits up to 7 minutes for that and then reports
every check as unavailable. When somebody uses the machine during a run, the run sends nothing more, cleans up and fails.

For the first run, look at `artifacts/device-tests/<target>/` after a few `base.` checks, then try `os.theme`, `os.text-size` and
`os.contrast` one at a time and compare the machine's settings before and after: how Windows takes these changes from a
program is an assumption so far.

## How it works

- `vm.py` sends the working tree as a git bundle, builds in `C:\kumiko-device-tests` (needs 10 GB), registers the app package of
  `uno-winappsdk`, runs the checks, and removes the package and the folder.
- `driver/` is a program without a window that `vm.py` builds on the Mac and starts in the signed-in session. Commands and answers
  are files in a shared folder: `prlctl exec` gives such a program no output, and one with a console opens a terminal window on
  the desktop. It holds off the machine's automatic pause, and ends by itself after 90 seconds without a command.
- Before each input the driver makes sure that the sample is in front and under the pointer, and that the last input was its own.
- It writes down each setting before it changes it, and restores it after the check, at its end, and at its next start.

## Not available

- `clipboard.*`: Parallels shares the machine's clipboard with the Mac.
- `a11y.speech`: Narrator was not tried. The UI Automation tree, actions and events are checked in its place.
- Composition in `text.ime`: no input method that composes is installed, or works with injected keys.
- `base.scale`: the display scale belongs to the user of the machine. The checks run at the 200% it has.
- `suite.devflow`: it needs the sample's agent on the Mac itself.
