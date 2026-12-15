# PSRun

PSRun is a lightweight, independent launcher for running PowerShell script files (`.ps1`) in a hidden PowerShell process.

It is intentionally **not** a general-purpose process launcher. Execution is restricted to `-File`; command-string execution modes such as `-Command` and `-EncodedCommand` are not supported.

## Features

- Runs Windows PowerShell 5.1 by default.
- Supports PowerShell 7 when selected with `-PSVersion 7`.
- Starts PowerShell without displaying its console window.
- Waits synchronously for the script to finish.
- Returns the PowerShell process exit code.
- Preserves script arguments, including arguments containing spaces.
- Supports execution in the `SYSTEM` context.
- Does not require administrative privileges by itself.
- Does not change the machine's or user's execution policy.

## Requirements

- Windows.
- .NET Framework 4.x runtime.
- Windows PowerShell 5.1 for the default engine and for PowerShell 7 MSIX package discovery.
- PowerShell 7 installed if `-PSVersion 7` is requested.

## Usage

Run a script with the default Windows PowerShell 5.1 engine:

```cmd
PSRun.exe -NoProfile -ExecutionPolicy Bypass -File "C:\Scripts\Update.ps1"
```

Pass arguments to the script:

```cmd
PSRun.exe -File "C:\Scripts\Install.ps1" -Mode Silent -Target "C:\Program Files\Example"
```

Select PowerShell 7:

```cmd
PSRun.exe -PSVersion 7 -NoProfile -File "C:\Scripts\Maintenance.ps1"
```

`-PSVersion` is a PSRun-specific option and must appear before `-File`. Accepted values are `5`, `5.1`, `7`, and version strings beginning with `7.`. All other PowerShell arguments are forwarded.

## PowerShell 7 discovery

When PowerShell 7 is selected, PSRun searches in this order:

1. `pwsh.exe` found on the process `PATH`.
2. Registered MSIX packages named `Microsoft.PowerShell`, discovered through `Get-AppxPackage -AllUsers`.
3. The classic installation paths:
   - `%ProgramFiles%\PowerShell\7\pwsh.exe`
   - `%ProgramFiles%\PowerShell\7-preview\pwsh.exe`

The MSIX package's versioned installation directory is obtained dynamically; it is not hard-coded. The package query is performed by Windows PowerShell 5.1 in a hidden, non-interactive process.

## Process and window behavior

PSRun is built as a Windows GUI-subsystem executable, so it does not create its own console window. It also starts the PowerShell process with `CreateNoWindow` and a hidden window style.

This hides the PowerShell console window. It does **not** suppress windows, dialogs, or other user-interface elements that the script itself may create.

PSRun waits for the PowerShell process to exit and returns its exit code. It does not detach the script into the background.

## Exit codes

| Exit code | Meaning |
|---:|---|
| `0` | The PowerShell process returned success (`0`). |
| `2` | Invalid PSRun usage or unsupported `-PSVersion` value. |
| `3` | Invalid script path or script file not found. |
| `4` | Requested PowerShell engine could not be located. |
| `5` | PowerShell process could not be started, or an unexpected launcher error occurred. |
| `6` | Waiting for the PowerShell process failed. |
| Other | Exit code returned by the PowerShell process/script. |

The launcher's own error messages are appended to `%TEMP%\PSRun.log` when that location is writable. Logging failures do not prevent PSRun from returning an exit code.

## Build from source

The source is intentionally kept compatible with the C# compiler included with .NET Framework 4.x.

On Windows, run:

```cmd
Build.cmd
```

The executable is created at `Build\PSRun.exe`.

The build uses the .NET Framework C# compiler (`csc.exe`) and targets the Windows GUI subsystem. No external NuGet packages are required.

## Verification status

Version 1.0.0 was verified on the maintainer's Windows environment with:

- Windows PowerShell 5.1.
- PowerShell 7.7.1 installed as an MSIX package.
- PowerShell 7 execution under `NT AUTHORITY\SYSTEM`.
- Scheduled-task execution as `SYSTEM` while no user was logged on.
- Script arguments containing spaces.
- Hidden PowerShell process execution.
- Propagation of a script exit code (`37`).
- Missing script handling (exit code `3`).
- Unsupported `-PSVersion 99` handling (exit code `2`).
- PowerShell 7 engine-not-found handling (exit code `4`), including confirmation that the target script was not executed.

The process-start failure (exit code `5`) and wait failure (exit code `6`) paths have not been independently forced and verified. Results may vary with Windows configuration, package registration, and the execution account.

## License

PSRun is licensed under the MIT License. See [LICENSE](LICENSE).
