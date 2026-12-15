# Changelog

## 1.0.0 - 2026-12-15

- Released the independently maintained PSRun launcher as version 1.0.0.
- Verified Windows PowerShell 5.1 and PowerShell 7.7.1 MSIX execution.
- Verified hidden execution, argument forwarding, and script exit-code propagation.
- Verified PowerShell 7 execution as `SYSTEM` in a non-interactive scheduled task with no user logged on.
- Verified missing-script, unsupported-version, and engine-not-found handling.
- Published English project documentation and the MIT License.

## 0.2

- Added dynamic discovery of PowerShell 7 MSIX installations.
- Verified PowerShell 7.7.1 launch under `NT AUTHORITY\SYSTEM` in the maintainer's environment.
