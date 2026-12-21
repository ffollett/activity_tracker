using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ActivityTracker.Core;

public sealed class Win32WindowProbe : IWindowProbe
{
    private const uint ProcessQueryLimitedInformation = 0x1000;

    public WindowSnapshot Capture()
    {
        var hwnd = GetForegroundWindow();
        var title = GetWindowTitle(hwnd);
        var windowClass = GetWindowClass(hwnd);
        GetWindowThreadProcessId(hwnd, out var pid);
        var exe = GetExecutableName((int)pid);
        return new WindowSnapshot(title, windowClass, (int)pid, exe);
    }

    private static string GetWindowTitle(IntPtr hwnd)
    {
        var length = GetWindowTextLength(hwnd);
        if (length <= 0)
        {
            return "blank";
        }

        var buffer = new StringBuilder(length + 1);
        GetWindowText(hwnd, buffer, buffer.Capacity);
        var value = buffer.ToString();
        return string.IsNullOrEmpty(value) ? "blank" : value;
    }

    private static string GetWindowClass(IntPtr hwnd)
    {
        var buffer = new StringBuilder(256);
        GetClassName(hwnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    private static string GetExecutableName(int pid)
    {
        if (pid <= 0)
        {
            return "unknown";
        }

        var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                return string.IsNullOrEmpty(process.ProcessName) ? "unknown" : process.ProcessName;
            }
            catch
            {
                return "unknown";
            }
        }

        try
        {
            var size = 1024;
            var buffer = new StringBuilder(size);
            if (QueryFullProcessImageName(handle, 0, buffer, ref size) && size > 0)
            {
                return Path.GetFileName(buffer.ToString());
            }
        }
        finally
        {
            CloseHandle(handle);
        }

        return "unknown";
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);
}
