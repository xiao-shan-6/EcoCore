using System;
using System.Runtime.InteropServices;

namespace EcoCore.Native;

/// <summary>
/// 直接用 Shell_NotifyIcon 操作托盘图标，绕开 WinForms 的 NotifyIcon 包装。
/// </summary>
/// <remarks>
/// 为什么不用 <c>System.Windows.Forms.NotifyIcon</c>：它把 Shell_NotifyIcon 的返回值吞掉了，
/// 图标没出现时既没有异常也没有日志，只能靠猜。这里自己调，把
/// <c>Shell_NotifyIcon</c> 的 BOOL 和 <c>GetLastWin32Error()</c> 都记下来 ——
/// 「图标没出现」到底是注册失败（有错误码）还是注册成功但系统不显示，一眼可辨。
/// </remarks>
internal static class TrayIcon
{
    public const int WM_TRAYICON = 0x0400 + 1024;   // WM_APP + 1024，自定义回调消息

    private const int NIM_ADD = 0x00000000;
    private const int NIM_MODIFY = 0x00000001;
    private const int NIM_DELETE = 0x00000002;
    private const int NIM_SETVERSION = 0x00000004;

    private const int NIF_MESSAGE = 0x00000001;
    private const int NIF_ICON = 0x00000002;
    private const int NIF_TIP = 0x00000004;
    private const int NIF_SHOWTIP = 0x00000080;
    private const int NIF_INFO = 0x00000010;

    private const int NOTIFYICON_VERSION_4 = 4;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Shell_NotifyIconW(int dwMessage, ref NOTIFYICONDATA lpData);

    /// <summary>最近一次操作的结果说明，供 trace.log 记录。</summary>
    public static string LastResult { get; private set; } = "";

    public static bool Add(IntPtr hwnd, int id, IntPtr hIcon, string tip)
    {
        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = hwnd,
            uID = id,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = hIcon,
            szTip = tip ?? "",
            szInfo = "",
            szInfoTitle = ""
        };

        bool ok = Shell_NotifyIconW(NIM_ADD, ref data);
        int err = Marshal.GetLastWin32Error();
        LastResult = $"NIM_ADD => {ok} err={err} hwnd=0x{hwnd.ToInt64():X} hIcon=0x{hIcon.ToInt64():X}";
        if (!ok) return false;

        // 要「气泡 + 右键菜单在鼠标位置」这套行为，必须显式声明 v4 版本
        var ver = data;
        ver.uVersion = NOTIFYICON_VERSION_4;
        bool okVer = Shell_NotifyIconW(NIM_SETVERSION, ref ver);
        LastResult += $"；NIM_SETVERSION => {okVer} err={Marshal.GetLastWin32Error()}";
        return true;
    }

    public static bool ModifyIcon(IntPtr hwnd, int id, IntPtr hIcon, string tip)
    {
        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = hwnd,
            uID = id,
            uFlags = NIF_ICON | NIF_TIP,
            hIcon = hIcon,
            szTip = tip ?? "",
            szInfo = "",
            szInfoTitle = ""
        };
        bool ok = Shell_NotifyIconW(NIM_MODIFY, ref data);
        LastResult = $"NIM_MODIFY => {ok} err={Marshal.GetLastWin32Error()}";
        return ok;
    }

    /// <summary>弹一个气泡提示（托盘图标被折叠时用户看不到，得靠这个告知）。</summary>
    public static bool ShowBalloon(IntPtr hwnd, int id, string title, string text)
    {
        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = hwnd,
            uID = id,
            uFlags = NIF_INFO,
            szTip = "",
            szInfo = Trim(text, 255),
            szInfoTitle = Trim(title, 63),
            dwInfoFlags = 0x00000001,               // NIIF_INFO
            uVersion = 0
        };
        bool ok = Shell_NotifyIconW(NIM_MODIFY, ref data);
        LastResult = $"NIM_MODIFY(气泡) => {ok} err={Marshal.GetLastWin32Error()}";
        return ok;
    }

    private static string Trim(string s, int max) => string.IsNullOrEmpty(s) ? "" : (s.Length <= max ? s : s.Substring(0, max));
    public static bool Delete(IntPtr hwnd, int id)
    {
        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = hwnd,
            uID = id
        };
        bool ok = Shell_NotifyIconW(NIM_DELETE, ref data);
        LastResult = $"NIM_DELETE => {ok} err={Marshal.GetLastWin32Error()}";
        return ok;
    }
}
