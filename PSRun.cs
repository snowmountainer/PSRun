using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("PSRun")]
[assembly: AssemblyDescription("Invisible PowerShell script launcher")]
[assembly: AssemblyCompany("snowmountainer")]
[assembly: AssemblyProduct("PSRun")]
[assembly: AssemblyCopyright("Copyright (c) 2026 snowmountainer")]
[assembly: ComVisible(false)]
[assembly: Guid("e8d3f8e4-2d7b-4a2c-9f21-7f48f9c8a101")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0")]

namespace PSRun
{
    internal static class Program
    {
        private const int ExitUsage = 2;
        private const int ExitScriptNotFound = 3;
        private const int ExitEngineNotFound = 4;
        private const int ExitStartFailed = 5;
        private const int ExitWaitFailed = 6;

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                return Run(args);
            }
            catch (Exception ex)
            {
                WriteLog("Unhandled error: " + ex);
                return ExitStartFailed;
            }
        }

        private static int Run(string[] args)
        {
            if (args == null || args.Length == 0)
                return Usage("No PowerShell arguments supplied.");

            string engineVersion = "5.1";
            List<string> forwarded = new List<string>(args);

            // PSRun-specific selector. It is recognized only before -File,
            // so a script argument named -PSVersion is never consumed.
            int fileIndex = FindSwitch(forwarded, "-File");
            if (fileIndex < 0)
                return Usage("Only PowerShell -File <script.ps1> execution is supported.");

            bool engineSelectorSeen = false;
            for (int i = 0; i < fileIndex; i++)
            {
                if (EqualsSwitch(forwarded[i], "-PSVersion"))
                {
                    if (engineSelectorSeen)
                        return Usage("-PSVersion may only be specified once.");
                    if (i + 1 >= fileIndex)
                        return Usage("-PSVersion requires 5.1 or 7.");

                    string requested = forwarded[i + 1];
                    if (requested == "5" || requested == "5.1")
                        engineVersion = "5.1";
                    else if (requested == "7" || requested.StartsWith("7.", StringComparison.Ordinal))
                        engineVersion = "7";
                    else
                        return Usage("Unsupported PowerShell version. Use 5.1 or 7.");

                    forwarded.RemoveRange(i, 2);
                    fileIndex -= 2;
                    engineSelectorSeen = true;
                    i--;
                }
            }

            fileIndex = FindSwitch(forwarded, "-File");
            if (fileIndex < 0 || fileIndex + 1 >= forwarded.Count)
                return Usage("PowerShell -File must be followed by a script path.");

            // Do not permit alternate execution modes. The launcher is deliberately
            // restricted to a .ps1 file, not arbitrary PowerShell command strings.
            for (int i = 0; i < fileIndex; i++)
            {
                if (IsCommandModeSwitch(forwarded[i]))
                    return Usage("-Command and -EncodedCommand modes are not supported. Use -File <script.ps1>.");
            }

            string scriptPath = forwarded[fileIndex + 1];
            if (String.IsNullOrWhiteSpace(scriptPath) ||
                !String.Equals(Path.GetExtension(scriptPath), ".ps1", StringComparison.OrdinalIgnoreCase))
                return Usage("The script must be a .ps1 file.");

            string fullScriptPath;
            try
            {
                fullScriptPath = Path.GetFullPath(scriptPath);
            }
            catch (Exception ex)
            {
                WriteLog("Invalid script path: " + ex.Message);
                return ExitScriptNotFound;
            }

            if (!File.Exists(fullScriptPath))
            {
                WriteLog("Script not found: " + fullScriptPath);
                return ExitScriptNotFound;
            }

            // Use the absolute script path to make execution independent of the
            // current directory after the launcher has started.
            forwarded[fileIndex + 1] = fullScriptPath;

            string executable = ResolvePowerShell(engineVersion);
            if (executable == null)
            {
                WriteLog("PowerShell engine not found. Requested engine: " + engineVersion);
                return ExitEngineNotFound;
            }

            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = executable;
            startInfo.Arguments = BuildArgumentString(forwarded);
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.WindowStyle = ProcessWindowStyle.Hidden;
            startInfo.WorkingDirectory = Environment.CurrentDirectory;

            try
            {
                using (Process process = new Process())
                {
                    process.StartInfo = startInfo;
                    if (!process.Start())
                    {
                        WriteLog("Process.Start returned false.");
                        return ExitStartFailed;
                    }

                    try
                    {
                        process.WaitForExit();
                        return process.ExitCode;
                    }
                    catch (Exception ex)
                    {
                        WriteLog("Waiting for PowerShell failed: " + ex);
                        return ExitWaitFailed;
                    }
                }
            }
            catch (Exception ex)
            {
                WriteLog("Could not start PowerShell: " + ex);
                return ExitStartFailed;
            }
        }

        private static string ResolvePowerShell(string version)
        {
            if (version == "5.1")
            {
                string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string candidate = Path.Combine(system, @"WindowsPowerShell\v1.0\powershell.exe");

                // A 32-bit launcher on 64-bit Windows is redirected away from
                // System32; Sysnative provides access to the native 64-bit binary.
                if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
                {
                    string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    string nativeCandidate = Path.Combine(windows, @"Sysnative\WindowsPowerShell\v1.0\powershell.exe");
                    if (File.Exists(nativeCandidate))
                        candidate = nativeCandidate;
                }

                return File.Exists(candidate) ? candidate : null;
            }

            // First honor an explicitly available pwsh.exe (for example a
            // per-user App Execution Alias or a configured installation on PATH).
            string fromPath = FindOnPath("pwsh.exe");
            if (fromPath != null)
                return fromPath;

            // PowerShell 7.7+ may be installed as MSIX. Its package directory is
            // versioned and must therefore be discovered from package metadata.
            string fromMsix = FindPowerShell7FromMsix();
            if (fromMsix != null)
                return fromMsix;

            // Retain support for classic/non-MSIX installations.
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] candidates = new string[]
            {
                Path.Combine(programFiles, @"PowerShell\7\pwsh.exe"),
                Path.Combine(programFiles, @"PowerShell\7-preview\pwsh.exe")
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                    return candidates[i];
            }

            return null;
        }

        private static string FindPowerShell7FromMsix()
        {
            // Use inbox Windows PowerShell 5.1 to query AppX package metadata.
            // This works in the SYSTEM context and avoids hard-coding the
            // versioned WindowsApps package directory.
            string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string bootstrap = Path.Combine(system, @"WindowsPowerShell\v1.0\powershell.exe");

            if (!File.Exists(bootstrap))
                return null;

            const string command = "$ErrorActionPreference='SilentlyContinue'; " +
                "Get-AppxPackage -AllUsers -Name 'Microsoft.PowerShell' | " +
                "Sort-Object { [version]$_.Version } -Descending | " +
                "ForEach-Object { $_.InstallLocation }";

            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = bootstrap;
            startInfo.Arguments = BuildArgumentString(new string[]
            {
                "-NoLogo",
                "-NoProfile",
                "-NonInteractive",
                "-Command",
                command
            });
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.WindowStyle = ProcessWindowStyle.Hidden;
            startInfo.RedirectStandardOutput = true;

            try
            {
                using (Process process = new Process())
                {
                    process.StartInfo = startInfo;
                    if (!process.Start())
                        return null;

                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();

                    if (process.ExitCode != 0 || String.IsNullOrWhiteSpace(output))
                        return null;

                    string[] locations = output.Split(new char[] { '\r', '\n' },
                        StringSplitOptions.RemoveEmptyEntries);

                    for (int i = 0; i < locations.Length; i++)
                    {
                        string location = locations[i].Trim().Trim('"');
                        if (location.Length == 0)
                            continue;

                        string candidate = Path.Combine(location, "pwsh.exe");
                        if (File.Exists(candidate))
                            return candidate;
                    }
                }
            }
            catch (Exception ex)
            {
                WriteLog("MSIX PowerShell 7 discovery failed: " + ex.Message);
            }

            return null;
        }

        private static string FindOnPath(string fileName)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? String.Empty;
            string[] directories = path.Split(Path.PathSeparator);
            for (int i = 0; i < directories.Length; i++)
            {
                string directory = directories[i].Trim().Trim('"');
                if (directory.Length == 0)
                    continue;

                try
                {
                    string candidate = Path.Combine(directory, fileName);
                    if (File.Exists(candidate))
                        return candidate;
                }
                catch
                {
                    // Ignore malformed PATH entries.
                }
            }
            return null;
        }

        private static int FindSwitch(IList<string> values, string name)
        {
            for (int i = 0; i < values.Count; i++)
            {
                if (EqualsSwitch(values[i], name))
                    return i;
            }
            return -1;
        }

        private static bool EqualsSwitch(string value, string name)
        {
            return String.Equals(value, name, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsCommandModeSwitch(string value)
        {
            string v = (value ?? String.Empty).ToLowerInvariant();
            return v == "-command" || v == "-encodedcommand" || v == "-commandwithargs" ||
                   v == "-c" || v == "-enc" || v == "-encodedarguments";
        }

        // Quotes one argument according to the Windows command-line parsing rules
        // used by the Microsoft C runtime and .NET Framework ProcessStartInfo.
        private static string QuoteArgument(string argument)
        {
            if (argument == null)
                argument = String.Empty;

            if (argument.Length > 0 && argument.IndexOfAny(new char[] { ' ', '\t', '\n', '\v', '"' }) < 0)
                return argument;

            StringBuilder result = new StringBuilder();
            result.Append('"');
            int backslashes = 0;

            for (int i = 0; i < argument.Length; i++)
            {
                char c = argument[i];
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }

                if (c == '"')
                {
                    result.Append('\\', backslashes * 2 + 1);
                    result.Append('"');
                    backslashes = 0;
                    continue;
                }

                if (backslashes > 0)
                {
                    result.Append('\\', backslashes);
                    backslashes = 0;
                }
                result.Append(c);
            }

            if (backslashes > 0)
                result.Append('\\', backslashes * 2);

            result.Append('"');
            return result.ToString();
        }

        private static string BuildArgumentString(IList<string> arguments)
        {
            StringBuilder result = new StringBuilder();
            for (int i = 0; i < arguments.Count; i++)
            {
                if (i > 0)
                    result.Append(' ');
                result.Append(QuoteArgument(arguments[i]));
            }
            return result.ToString();
        }

        private static int Usage(string message)
        {
            WriteLog(message);
            WriteLog("Usage: PSRun.exe [-PSVersion 5.1|7] -NoProfile -File <script.ps1> [script arguments...]");
            return ExitUsage;
        }

        private static void WriteLog(string message)
        {
            try
            {
                string temp = Environment.GetEnvironmentVariable("TEMP");
                if (String.IsNullOrEmpty(temp))
                    temp = Path.GetTempPath();
                string path = Path.Combine(temp, "PSRun.log");
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" +
                              Assembly.GetExecutingAssembly().GetName().Version + "] " + message +
                              Environment.NewLine;
                File.AppendAllText(path, line, new UTF8Encoding(false));
            }
            catch
            {
                // Logging must never prevent the launcher from returning an exit code.
            }
        }
    }
}
