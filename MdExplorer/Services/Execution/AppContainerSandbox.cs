using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using MdExplorer.Features.Services;

namespace MdExplorer.Services.Execution
{
    /// <summary>
    /// Windows con AppContainer (sprint «Lo step programma», F3): il programma gira in un contenitore che vede del disco solo
    /// quello che gli si concede — la copia dello step in scrittura, la cartella dell'interprete in lettura se è fuori da
    /// <c>Program Files</c> e da Windows (che i contenitori leggono già) — e la rete solo con <c>network</c>.
    /// <para>
    /// <c>Process</c> di .NET non crea un processo in un AppContainer: lo fa il servizio stesso, rilanciato con
    /// <see cref="AppContainerLauncher.Verb"/>. Il lanciatore passa al programma la propria uscita, lo lega a un job che lo
    /// chiude se il lanciatore viene fermato («Ferma», tempo massimo) e torna il suo codice di uscita: per chi esegue è un
    /// processo come un altro.
    /// </para>
    /// </summary>
    public sealed class AppContainerSandbox : IProcessSandbox
    {
        public void Check()
        {
            if (!OperatingSystem.IsWindowsVersionAtLeast(10))
                throw new InvalidOperationException(UiText.Say(
                    "L'isolamento dei programmi richiede Windows 10 o successivo: lo step non parte senza.",
                    "Program isolation requires Windows 10 or later: the step does not start without it."));
            if (Launcher().Executable is not { } exe || !File.Exists(exe))
                throw new InvalidOperationException(UiText.Say(
                    "Non si trova l'eseguibile del servizio di MDE con cui isolare il programma: lo step non parte senza.",
                    "The MDE service executable used to isolate the program cannot be found: the step does not start without it."));
        }

        public SandboxedCommand Wrap(SandboxRequest request)
        {
            Check();
            var executable = Path.GetFullPath(request.Executable);
            if (executable.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(UiText.Say(
                    $"{Path.GetFileName(executable)} è quello della Microsoft Store, che non si può isolare: installare l'interprete da python.org (o dal sito del linguaggio) e riavviare MDE.",
                    $"{Path.GetFileName(executable)} is the Microsoft Store one, which cannot be isolated: install the interpreter from python.org (or the language's site) and restart MDE."));
            var (exe, prefix) = Launcher();
            var args = new List<string>(prefix)
            {
                AppContainerLauncher.Verb, Path.GetFullPath(request.WritableDirectory), request.Network ? "network" : "strict",
                InterpreterFolder(executable) ?? "-",
            };
            foreach (var kv in request.Environment ?? new Dictionary<string, string>()) args.Add("env:" + kv.Key + "=" + kv.Value);
            args.Add("--");
            args.Add(executable);
            args.AddRange(request.Arguments ?? Array.Empty<string>());
            return new SandboxedCommand(exe, args, new Dictionary<string, string>());
        }

        /// <summary>Un argomento per la riga di comando di Windows, come lo rilegge CommandLineToArgvW (e il C runtime).</summary>
        public static string Quote(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return a;
            var sb = new StringBuilder("\"");
            for (var i = 0; ; i++)
            {
                var backslashes = 0;
                while (i < a.Length && a[i] == '\\') { backslashes++; i++; }
                if (i == a.Length) { sb.Append('\\', backslashes * 2); break; }
                if (a[i] == '"') { sb.Append('\\', backslashes * 2 + 1); sb.Append('"'); }
                else { sb.Append('\\', backslashes); sb.Append(a[i]); }
            }
            return sb.Append('"').ToString();
        }

        /// <summary>Il servizio stesso: l'apphost (MdExplorer.Service.exe), o <c>dotnet</c> con la dll se è partito così.</summary>
        private static (string Executable, IReadOnlyList<string> Prefix) Launcher()
        {
            var path = Environment.ProcessPath;
            if (path != null && string.Equals(Path.GetFileNameWithoutExtension(path), "dotnet", StringComparison.OrdinalIgnoreCase))
                return (path, new[] { Assembly.GetEntryAssembly()!.Location });
            return (path, Array.Empty<string>());
        }

        /// <summary>La cartella da concedere in lettura all'interprete, o null se i contenitori la leggono già.</summary>
        private static string InterpreterFolder(string executable)
        {
            var dir = Path.GetDirectoryName(executable);
            if (dir == null) return null;
            foreach (var readable in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Windows })
            {
                var root = Environment.GetFolderPath(readable);
                if (root.Length > 0 && (dir + @"\").StartsWith(root.TrimEnd('\\') + @"\", StringComparison.OrdinalIgnoreCase)) return null;
            }
            return Path.GetFileName(dir).Equals("bin", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(dir).Equals("Scripts", StringComparison.OrdinalIgnoreCase)
                ? Path.GetDirectoryName(dir) : dir;
        }
    }

    /// <summary>
    /// Il lanciatore: <c>MdExplorer.Service.exe --mde-sandbox-launch &lt;copia&gt; strict|network &lt;cartella interprete|-&gt;
    /// [env:NOME=valore…] -- &lt;eseguibile&gt; &lt;argomenti…&gt;</c>. Torna il codice di uscita del programma; 125 se non è
    /// riuscito a lanciarlo (il motivo sull'errore standard).
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class AppContainerLauncher
    {
        public const string Verb = "--mde-sandbox-launch";
        private const string ProfileName = "MdExplorer.ProgramStep";
        private const int LaunchFailed = 125;

        public static int Run(string[] args)
        {
            try
            {
                var writable = args[1];
                var network = args[2] == "network";
                var interpreter = args[3] == "-" ? null : args[3];
                var separator = Array.IndexOf(args, "--", 4);
                if (separator < 0 || separator + 1 >= args.Length) throw new ArgumentException("command missing after --");
                var extra = args.Skip(4).Take(separator - 4).Where(a => a.StartsWith("env:", StringComparison.Ordinal))
                    .Select(a => a.Substring(4)).Select(a => (Name: a.Substring(0, a.IndexOf('=')), Value: a.Substring(a.IndexOf('=') + 1)));
                var executable = args[separator + 1];
                var arguments = args.Skip(separator + 2).ToArray();

                var sid = ProfileSid();
                try
                {
                    var appContainer = new SecurityIdentifier(sid);
                    Grant(writable, appContainer, FileSystemRights.FullControl);
                    if (interpreter != null) Grant(interpreter, appContainer, FileSystemRights.ReadAndExecute);
                    var temp = Path.Combine(writable, ".mde-tmp");
                    Directory.CreateDirectory(temp);
                    return Launch(sid, network, executable, arguments, writable, Environment(temp, extra));
                }
                finally { FreeSid(sid); }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("MDE: " + UiText.Say($"il programma non si avvia isolato: {ex.Message}", $"the program cannot start isolated: {ex.Message}"));
                return LaunchFailed;
            }
        }

        /// <summary>Il profilo AppContainer di MDE: creato la prima volta, poi ritrovato.</summary>
        private static IntPtr ProfileSid()
        {
            var hr = CreateAppContainerProfile(ProfileName, "MdExplorer program step", "Programs run by MdExplorer workflow steps", IntPtr.Zero, 0, out var sid);
            if (hr == unchecked((int)0x800700B7)) hr = DeriveAppContainerSidFromAppContainerProfile(ProfileName, out sid);   // ERROR_ALREADY_EXISTS
            if (hr != 0) throw new Win32Exception(hr, $"AppContainer profile (0x{hr:X8})");
            return sid;
        }

        /// <summary>Concede al contenitore una cartella e quello che contiene; se il permesso c'è già non lo riscrive.</summary>
        private static void Grant(string folder, SecurityIdentifier sid, FileSystemRights rights)
        {
            var dir = new DirectoryInfo(folder);
            var acl = dir.GetAccessControl();
            var has = acl.GetAccessRules(true, false, typeof(SecurityIdentifier)).OfType<FileSystemAccessRule>()
                .Any(r => r.IdentityReference.Equals(sid) && r.AccessControlType == AccessControlType.Allow && (r.FileSystemRights & rights) == rights);
            if (has) return;
            acl.AddAccessRule(new FileSystemAccessRule(sid, rights, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            dir.SetAccessControl(acl);
        }

        /// <summary>
        /// L'ambiente del programma: quello che serve a Windows e agli interpreti, la cartella temporanea dentro la copia al
        /// posto di TEMP, del profilo e dei dati dell'utente (che il contenitore non vede), e le variabili dell'interprete.
        /// </summary>
        private static string Environment(string temp, IEnumerable<(string Name, string Value)> extra)
        {
            var env = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in new[] { "PATH", "PATHEXT", "SystemRoot", "windir", "SystemDrive", "ComSpec", "OS", "NUMBER_OF_PROCESSORS",
                                         "PROCESSOR_ARCHITECTURE", "PROCESSOR_IDENTIFIER", "ProgramFiles", "ProgramFiles(x86)", "ProgramData", "CommonProgramFiles" })
                if (System.Environment.GetEnvironmentVariable(name) is string value) env[name] = value;
            foreach (var name in new[] { "TEMP", "TMP", "USERPROFILE", "HOME", "APPDATA", "LOCALAPPDATA" }) env[name] = temp;
            foreach (var (name, value) in extra) env[name] = value;
            return string.Concat(env.Select(kv => kv.Key + "=" + kv.Value + "\0")) + "\0";
        }

        private static int Launch(IntPtr appContainerSid, bool network, string executable, string[] arguments, string workingDirectory, string environment)
        {
            var capabilities = new List<IntPtr>();
            var capabilityArray = IntPtr.Zero;
            var securityCapabilities = IntPtr.Zero;
            var attributes = IntPtr.Zero;
            var handleArray = IntPtr.Zero;
            var envBlock = IntPtr.Zero;
            var job = IntPtr.Zero;
            var pi = new PROCESS_INFORMATION();
            try
            {
                // internetClient e privateNetworkClientServer solo con «network»
                if (network)
                    foreach (var s in new[] { "S-1-15-3-1", "S-1-15-3-3" })
                    {
                        if (!ConvertStringSidToSid(s, out var c)) throw new Win32Exception();
                        capabilities.Add(c);
                    }
                var entry = Marshal.SizeOf<SID_AND_ATTRIBUTES>();
                if (capabilities.Count > 0)
                {
                    capabilityArray = Marshal.AllocHGlobal(entry * capabilities.Count);
                    for (var i = 0; i < capabilities.Count; i++)
                        Marshal.StructureToPtr(new SID_AND_ATTRIBUTES { Sid = capabilities[i], Attributes = SE_GROUP_ENABLED }, capabilityArray + i * entry, false);
                }
                securityCapabilities = Marshal.AllocHGlobal(Marshal.SizeOf<SECURITY_CAPABILITIES>());
                Marshal.StructureToPtr(new SECURITY_CAPABILITIES { AppContainerSid = appContainerSid, Capabilities = capabilityArray, CapabilityCount = (uint)capabilities.Count }, securityCapabilities, false);

                // l'uscita del lanciatore (le pipe di chi esegue) passa al programma, e solo quella
                var stdin = GetStdHandle(STD_INPUT_HANDLE);
                var stdout = GetStdHandle(STD_OUTPUT_HANDLE);
                var stderr = GetStdHandle(STD_ERROR_HANDLE);
                var inherited = new[] { stdin, stdout, stderr }.Where(Valid).Distinct().ToArray();
                foreach (var h in inherited) SetHandleInformation(h, HANDLE_FLAG_INHERIT, HANDLE_FLAG_INHERIT);
                handleArray = Marshal.AllocHGlobal(IntPtr.Size * Math.Max(1, inherited.Length));
                for (var i = 0; i < inherited.Length; i++) Marshal.WriteIntPtr(handleArray, i * IntPtr.Size, inherited[i]);

                var count = inherited.Length > 0 ? 2 : 1;
                var size = IntPtr.Zero;
                InitializeProcThreadAttributeList(IntPtr.Zero, count, 0, ref size);
                attributes = Marshal.AllocHGlobal(size);
                if (!InitializeProcThreadAttributeList(attributes, count, 0, ref size)) throw new Win32Exception();
                if (!UpdateProcThreadAttribute(attributes, 0, PROC_THREAD_ATTRIBUTE_SECURITY_CAPABILITIES, securityCapabilities, (IntPtr)Marshal.SizeOf<SECURITY_CAPABILITIES>(), IntPtr.Zero, IntPtr.Zero))
                    throw new Win32Exception();
                if (inherited.Length > 0 && !UpdateProcThreadAttribute(attributes, 0, PROC_THREAD_ATTRIBUTE_HANDLE_LIST, handleArray, (IntPtr)(IntPtr.Size * inherited.Length), IntPtr.Zero, IntPtr.Zero))
                    throw new Win32Exception();

                var si = new STARTUPINFOEX();
                si.StartupInfo.cb = Marshal.SizeOf<STARTUPINFOEX>();
                si.StartupInfo.dwFlags = STARTF_USESTDHANDLES;
                si.StartupInfo.hStdInput = Valid(stdin) ? stdin : IntPtr.Zero;
                si.StartupInfo.hStdOutput = stdout;
                si.StartupInfo.hStdError = stderr;
                si.lpAttributeList = attributes;

                envBlock = Marshal.StringToHGlobalUni(environment);
                var commandLine = new StringBuilder(string.Join(" ", new[] { executable }.Concat(arguments).Select(AppContainerSandbox.Quote)));
                if (!CreateProcess(null, commandLine, IntPtr.Zero, IntPtr.Zero, true,
                        EXTENDED_STARTUPINFO_PRESENT | CREATE_SUSPENDED | CREATE_UNICODE_ENVIRONMENT | CREATE_NO_WINDOW,
                        envBlock, workingDirectory, ref si, out pi))
                    throw new Win32Exception();

                // un job che chiude il programma (e i suoi figli) quando il lanciatore finisce o viene fermato
                job = CreateJobObject(IntPtr.Zero, null);
                if (job == IntPtr.Zero) throw new Win32Exception();
                var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION { BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION { LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE } };
                var limitsSize = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
                var limitsPtr = Marshal.AllocHGlobal(limitsSize);
                try
                {
                    Marshal.StructureToPtr(limits, limitsPtr, false);
                    if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, limitsPtr, (uint)limitsSize)) throw new Win32Exception();
                }
                finally { Marshal.FreeHGlobal(limitsPtr); }
                if (!AssignProcessToJobObject(job, pi.hProcess))
                {
                    var error = new Win32Exception();
                    TerminateProcess(pi.hProcess, LaunchFailed);
                    throw error;
                }
                ResumeThread(pi.hThread);
                WaitForSingleObject(pi.hProcess, INFINITE);
                if (!GetExitCodeProcess(pi.hProcess, out var code)) throw new Win32Exception();
                return unchecked((int)code);
            }
            finally
            {
                if (pi.hThread != IntPtr.Zero) CloseHandle(pi.hThread);
                if (pi.hProcess != IntPtr.Zero) CloseHandle(pi.hProcess);
                if (job != IntPtr.Zero) CloseHandle(job);
                if (attributes != IntPtr.Zero) { DeleteProcThreadAttributeList(attributes); Marshal.FreeHGlobal(attributes); }
                if (handleArray != IntPtr.Zero) Marshal.FreeHGlobal(handleArray);
                if (securityCapabilities != IntPtr.Zero) Marshal.FreeHGlobal(securityCapabilities);
                if (capabilityArray != IntPtr.Zero) Marshal.FreeHGlobal(capabilityArray);
                if (envBlock != IntPtr.Zero) Marshal.FreeHGlobal(envBlock);
                foreach (var c in capabilities) LocalFree(c);
            }
        }

        private static bool Valid(IntPtr h) => h != IntPtr.Zero && h != new IntPtr(-1);

        // ---- Win32

        private const int STD_INPUT_HANDLE = -10, STD_OUTPUT_HANDLE = -11, STD_ERROR_HANDLE = -12;
        private const uint HANDLE_FLAG_INHERIT = 1, SE_GROUP_ENABLED = 0x4, STARTF_USESTDHANDLES = 0x100, INFINITE = 0xFFFFFFFF;
        private const uint EXTENDED_STARTUPINFO_PRESENT = 0x80000, CREATE_SUSPENDED = 0x4, CREATE_UNICODE_ENVIRONMENT = 0x400, CREATE_NO_WINDOW = 0x08000000;
        private static readonly IntPtr PROC_THREAD_ATTRIBUTE_SECURITY_CAPABILITIES = (IntPtr)0x20009, PROC_THREAD_ATTRIBUTE_HANDLE_LIST = (IntPtr)0x20002;
        private const int JobObjectExtendedLimitInformation = 9;
        private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

        [StructLayout(LayoutKind.Sequential)] private struct SID_AND_ATTRIBUTES { public IntPtr Sid; public uint Attributes; }
        [StructLayout(LayoutKind.Sequential)] private struct SECURITY_CAPABILITIES { public IntPtr AppContainerSid; public IntPtr Capabilities; public uint CapabilityCount; public uint Reserved; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
            public uint dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)] private struct STARTUPINFOEX { public STARTUPINFO StartupInfo; public IntPtr lpAttributeList; }
        [StructLayout(LayoutKind.Sequential)] private struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public uint dwProcessId, dwThreadId; }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit;
            public UIntPtr Affinity; public uint PriorityClass, SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)] private struct IO_COUNTERS { public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount; }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation; public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }

        [DllImport("userenv.dll", CharSet = CharSet.Unicode)] private static extern int CreateAppContainerProfile(string name, string displayName, string description, IntPtr capabilities, uint count, out IntPtr sid);
        [DllImport("userenv.dll", CharSet = CharSet.Unicode)] private static extern int DeriveAppContainerSidFromAppContainerProfile(string name, out IntPtr sid);
        [DllImport("advapi32.dll")] private static extern IntPtr FreeSid(IntPtr sid);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool ConvertStringSidToSid(string sid, out IntPtr result);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr mem);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GetStdHandle(int which);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetHandleInformation(IntPtr h, uint mask, uint flags);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returnSize);
        [DllImport("kernel32.dll")] private static extern void DeleteProcThreadAttributeList(IntPtr list);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcess(string application, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles,
            uint flags, IntPtr environment, string currentDirectory, ref STARTUPINFOEX startupInfo, out PROCESS_INFORMATION processInformation);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateProcess(IntPtr process, int exitCode);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint ResumeThread(IntPtr thread);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
    }
}
