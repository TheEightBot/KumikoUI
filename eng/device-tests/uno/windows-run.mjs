// Runs the shared scenarios and those of windows-checks.mjs on a Windows head: node windows-run.mjs <target>. Started by ../windows/vm.py.
import { checks } from './scenarios.mjs';
import { own, replaces } from './windows-checks.mjs';

// A shared check that only says that its head has no way to do it makes room for the one that does it here
for (let i = checks.length - 1; i >= 0; i--) if (replaces.some(([scenario, name]) => checks[i].scenario === scenario && name.test(checks[i].name))) checks.splice(i, 1);
checks.push(...own);
await import('./run.mjs');
