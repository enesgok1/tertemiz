using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Tertemiz.SmokeTest;

/// <summary>Kullanıcının görmediği ayrı bir Windows masaüstü.</summary>
internal static unsafe partial class HiddenDesktop
{
    private const string Name = "TertemizDeneme";

    /// <summary>Programı görünmeyen masaüstünde çalıştırıp çıkış kodunu verir. Süre dolarsa onu ve onun açtıklarını durdurur.</summary>
    /// <param name="user">Programın çalışacağı kimlik; null ise bu programınki.</param>
    public static int Run(string program, IEnumerable<string> arguments, TimeSpan timeout, SafeAccessTokenHandle? user)
    {
        const uint GENERIC_ALL = 0x10000000;
        const uint CREATE_NO_WINDOW = 0x08000000;

        nint desktop = CreateDesktop(Name, 0, 0, 0, GENERIC_ALL, 0);
        if (desktop == 0)
        {
            throw new Win32Exception();
        }

        try
        {
            string line = string.Join(' ', arguments.Prepend(program).Select(part => $"\"{part}\""));
            fixed (char* desktopName = @"WinSta0\" + Name)
            fixed (char* command = (line + '\0').ToCharArray())
            {
                var start = new STARTUPINFOW { Size = (uint)sizeof(STARTUPINFOW), Desktop = desktopName };
                PROCESS_INFORMATION created;
                bool started = user is null
                    ? CreateProcess(null, command, 0, 0, false, CREATE_NO_WINDOW, 0, null, &start, &created)
                    : CreateProcessAsUser(user, null, command, 0, 0, false, CREATE_NO_WINDOW, 0, null, &start, &created);
                if (!started)
                {
                    throw new Win32Exception();
                }

                CloseHandle(created.Thread);
                using var handle = new SafeProcessHandle(created.Process, ownsHandle: true);
                using Process process = Process.GetProcessById(created.ProcessId);
                if (!process.WaitForExit(timeout))
                {
                    process.Kill(entireProcessTree: true);
                    Console.WriteLine("✗ Deneme zamanında bitmedi, durduruldu.");
                    return 1;
                }

                return GetExitCodeProcess(handle, out int code) ? code : throw new Win32Exception();
            }
        }
        finally
        {
            CloseDesktop(desktop);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STARTUPINFOW
    {
        public uint Size;
        public char* Reserved;
        public char* Desktop;
        public char* Title;
        public fixed uint Placement[8];
        public ushort ShowWindow;
        public ushort Reserved2Size;
        public byte* Reserved2;
        public nint Input;
        public nint Output;
        public nint Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public nint Process;
        public nint Thread;
        public int ProcessId;
        public int ThreadId;
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateDesktopW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateDesktop(string name, nint device, nint mode, uint flags, uint access, nint security);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseDesktop(nint desktop);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateProcessW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcess(
        string? application, char* command, nint processSecurity, nint threadSecurity, [MarshalAs(UnmanagedType.Bool)] bool inherit,
        uint flags, nint environment, string? folder, STARTUPINFOW* start, PROCESS_INFORMATION* created);

    [LibraryImport("advapi32.dll", EntryPoint = "CreateProcessAsUserW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcessAsUser(
        SafeAccessTokenHandle user, string? application, char* command, nint processSecurity, nint threadSecurity,
        [MarshalAs(UnmanagedType.Bool)] bool inherit, uint flags, nint environment, string? folder, STARTUPINFOW* start, PROCESS_INFORMATION* created);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(SafeProcessHandle process, out int code);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
