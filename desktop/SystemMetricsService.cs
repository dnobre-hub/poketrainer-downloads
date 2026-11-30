using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace G_Pokefarm;

// Uso do computador: CPU via GetSystemTimes, RAM via GlobalMemoryStatusEx,
// GPU aproximada via contadores "GPU Engine" do Windows (quando disponíveis).
public sealed class SystemMetricsService : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime { public uint Low; public uint High; public ulong Value => ((ulong)High << 32) | Low; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PdhCounterItem
    {
        public IntPtr Name;
        public uint Status;
        public double Value;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW", CharSet = CharSet.Unicode)]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format,
        ref uint bufferSize, out uint itemCount, IntPtr items);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);

    private ulong lastIdle, lastKernel, lastUser;
    private bool hasPreviousCpu;
    private IntPtr gpuQuery, gpuCounter;
    private bool gpuAvailable;

    public SystemMetricsService()
    {
        // Alguns drivers/Windows não disponibilizam estes contadores: nesse caso GPU fica N/D.
        try
        {
            if (PdhOpenQuery(null, IntPtr.Zero, out gpuQuery) == 0 &&
                PdhAddEnglishCounter(gpuQuery, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out gpuCounter) == 0)
            {
                gpuAvailable = PdhCollectQueryData(gpuQuery) == 0;
            }
        }
        catch { gpuAvailable = false; }
    }

    public (double? Cpu, double? Gpu, double? RamUsedGb, double? RamTotalGb) Read()
    {
        double? cpu = null;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            if (hasPreviousCpu)
            {
                ulong idleDiff = idle.Value - lastIdle;
                ulong totalDiff = (kernel.Value - lastKernel) + (user.Value - lastUser);
                if (totalDiff > 0)
                    cpu = Math.Clamp(100.0 * (1.0 - (double)idleDiff / totalDiff), 0.0, 100.0);
            }
            lastIdle = idle.Value;
            lastKernel = kernel.Value;
            lastUser = user.Value;
            hasPreviousCpu = true;
        }

        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        double? used = null, total = null;
        if (GlobalMemoryStatusEx(ref memory) && memory.TotalPhys > 0)
        {
            total = memory.TotalPhys / 1073741824.0;
            used = (memory.TotalPhys - memory.AvailPhys) / 1073741824.0;
        }
        return (cpu, ReadGpu(), used, total);
    }

    private double? ReadGpu()
    {
        if (!gpuAvailable || gpuCounter == IntPtr.Zero || PdhCollectQueryData(gpuQuery) != 0)
            return null;

        // PDH_FMT_DOUBLE=0x200; PDH_MORE_DATA=0x800007D2.
        const uint format = 0x200;
        uint bytes = 0;
        uint count;
        var status = PdhGetFormattedCounterArray(gpuCounter, format, ref bytes, out count, IntPtr.Zero);
        if (status != 0x800007D2 || bytes == 0 || bytes > 8_000_000)
            return null;
        IntPtr buffer = Marshal.AllocHGlobal((int)bytes);
        try
        {
            status = PdhGetFormattedCounterArray(gpuCounter, format, ref bytes, out count, buffer);
            if (status != 0 || count == 0) return null;

            int stride = Marshal.SizeOf<PdhCounterItem>();
            var groupUsage = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            for (uint i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<PdhCounterItem>(IntPtr.Add(buffer, (int)i * stride));
                if (item.Status != 0 || double.IsNaN(item.Value) || item.Value < 0) continue;
                string name = Marshal.PtrToStringUni(item.Name) ?? "";
                int kind = name.IndexOf("engtype_", StringComparison.OrdinalIgnoreCase);
                if (kind < 0) continue;
                string engineType = name[(kind + 8)..];
                // Agrupa os processos de cada tipo de motor. Indicador aproximado,
                // não a métrica exata exibida pelo Gerenciador de Tarefas.
                groupUsage[engineType] = groupUsage.GetValueOrDefault(engineType) + item.Value;
            }
            return groupUsage.Count == 0 ? null : Math.Clamp(groupUsage.Values.Max(), 0.0, 100.0);
        }
        catch { return null; }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Dispose()
    {
        if (gpuQuery != IntPtr.Zero) PdhCloseQuery(gpuQuery);
        gpuQuery = IntPtr.Zero;
    }
}
