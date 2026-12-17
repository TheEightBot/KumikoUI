"""Runs the MAUI checks on Windows: windows_main.py, started by ../windows/vm.py with what it prepared in the environment."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "windows"))
import checks  # noqa: E402
import devflow  # noqa: E402
import main  # noqa: E402
import suite  # noqa: E402,F401  the shared checks first
import checks_windows  # noqa: E402,F401
from windows import Windows  # noqa: E402


def no_devflow(target, text, out):
    if checks.results.matches(devflow.SCENARIO, "the DevFlow suite", text):
        checks.results.add(devflow.SCENARIO, "the DevFlow suite", "unavailable",
                           "eng/devflow/verify.sh needs the agent's port on this Mac; the agent listens inside the virtual machine only. The feature.* checks cover the same pages' features")
    return 0


main.create = lambda _: Windows(main.ROOT, main.OUT, main.log)
devflow.run = no_devflow
sys.argv = [sys.argv[0], "windows"]
sys.exit(main.main())
