<#
.SYNOPSIS
    Counts a process's kernel handles by object type, for leak checks.

.DESCRIPTION
    A development aid, never called by the application. tools/resources.ps1 gives the total
    handle count; this splits it by type (Event, Thread, Desktop, and so on), which is what tells
    a real leak from handles that are only waiting for a finaliser.

    It reads the system handle table with NtQuerySystemInformation(SystemExtendedHandleInformation)
    and names each type with NtQueryObject(ObjectTypeInformation) on a duplicate of one handle of
    that type. Both are declared in winternl.h rather than in the main Windows headers, so this is a
    diagnostic for a development machine, not something to build on. Nothing in the target process
    is changed; each duplicate is closed at once.

.PARAMETER ProcessId
    The process to count, normally traymirror's.

.PARAMETER Save
    Write the counts to this JSON file.

.PARAMETER Compare
    Print only the types whose count changed since a file written with -Save.

.EXAMPLE
    ./tools/handle-census.ps1 -ProcessId (Get-Process traymirror).Id -Save $env:TEMP\before.json
    ./tools/handle-census.ps1 -ProcessId (Get-Process traymirror).Id -Compare $env:TEMP\before.json
#>
param([Parameter(Mandatory)][int]$ProcessId, [string]$Save, [string]$Compare)

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class HandleCensus
{
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buf, int len, out int ret);
    [DllImport("ntdll.dll")] static extern int NtQueryObject(IntPtr h, int cls, IntPtr buf, int len, out int ret);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool DuplicateHandle(IntPtr srcProc, IntPtr src, IntPtr dstProc, out IntPtr dst, int access, bool inherit, int options);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    public static Dictionary<string, int> Count(int pid)
    {
        int size = 1 << 22;
        IntPtr buf = IntPtr.Zero;
        int ret;
        while (true)
        {
            buf = Marshal.AllocHGlobal(size);
            int status = NtQuerySystemInformation(64, buf, size, out ret);
            if (status == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(buf); size *= 2; continue; }
            if (status != 0) { Marshal.FreeHGlobal(buf); throw new Exception("NtQuerySystemInformation 0x" + status.ToString("X")); }
            break;
        }

        var byType = new Dictionary<int, int>();
        var sample = new Dictionary<int, long>();
        long count = Marshal.ReadInt64(buf);
        int entrySize = 40;
        IntPtr first = buf + 16;
        for (long i = 0; i < count; i++)
        {
            IntPtr e = first + (int)(i * entrySize);
            long owner = Marshal.ReadInt64(e + 8);
            if (owner != pid) continue;
            long value = Marshal.ReadInt64(e + 16);
            int type = (ushort)Marshal.ReadInt16(e + 30);
            int n; byType.TryGetValue(type, out n); byType[type] = n + 1;
            if (!sample.ContainsKey(type)) sample[type] = value;
        }
        Marshal.FreeHGlobal(buf);

        var result = new Dictionary<string, int>();
        IntPtr proc = OpenProcess(0x0040, false, pid);
        foreach (var kv in byType)
        {
            string name = "type " + kv.Key;
            IntPtr dup;
            if (proc != IntPtr.Zero && DuplicateHandle(proc, new IntPtr(sample[kv.Key]), GetCurrentProcess(), out dup, 0, false, 2))
            {
                IntPtr ti = Marshal.AllocHGlobal(4096);
                int r2;
                if (NtQueryObject(dup, 2, ti, 4096, out r2) == 0)
                {
                    short len = Marshal.ReadInt16(ti);
                    IntPtr str = Marshal.ReadIntPtr(ti + 8);
                    name = Marshal.PtrToStringUni(str, len / 2);
                }
                Marshal.FreeHGlobal(ti);
                CloseHandle(dup);
            }
            result[name] = kv.Value;
        }
        if (proc != IntPtr.Zero) CloseHandle(proc);
        return result;
    }
}
'@

$now = [HandleCensus]::Count($ProcessId)
if ($Save) { $now | ConvertTo-Json | Set-Content -LiteralPath $Save -Encoding utf8 }
if ($Compare) {
    $then = Get-Content -LiteralPath $Compare -Raw | ConvertFrom-Json
    $names = @($now.Keys) + @($then.PSObject.Properties.Name) | Sort-Object -Unique
    foreach ($n in $names) {
        $a = [int]($then.$n); $b = [int]($now[$n])
        if ($a -ne $b) { "{0,-24} {1,5} -> {2,5}  ({3:+0;-0})" -f $n, $a, $b, ($b - $a) }
    }
}
else {
    $now.GetEnumerator() | Sort-Object Value -Descending | ForEach-Object { "{0,-24} {1,5}" -f $_.Key, $_.Value }
}

