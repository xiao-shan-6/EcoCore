using System;
using Microsoft.Win32;

namespace EcoCore.Core;

/// <summary>
/// 托盘图标的可见性助手。
/// </summary>
/// <remarks>
/// **为什么需要它**：Windows 11 默认把每一个新出现的通知区域图标折叠进任务栏右下角的「^」里，
/// 用户点开程序、缩到托盘之后什么都看不见，第一反应就是"程序没启动"（本项目里已经发生过两次）。
/// 系统把每个图标的状态记在
/// <c>HKCU\Control Panel\NotifyIconSettings\{哈希}</c> 下，其中：
/// <list type="bullet">
/// <item><c>IsPromoted = 1</c>：固定显示在任务栏上，不参与折叠。</item>
/// <item><c>IsHidden = 1</c>：直接隐藏（连「^」里都不显示）。</item>
/// </list>
/// 那个「哈希」是资源管理器自己算的，程序算不出来，所以这里**按 ExecutablePath 反查**已经存在的条目，
/// 把 <c>IsPromoted</c> 改成 1 —— 只要图标曾经出现过一次，条目就一定在。
/// </remarks>
internal static class TrayHelper
{
    private const string NotifyKey = @"Control Panel\NotifyIconSettings";
    private const string ExplorerKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer";

    /// <summary>最近一次失败原因（没有失败则为空），写进 trace 便于现场定位。</summary>
    public static string LastError { get; private set; } = "";

    /// <summary>把自己的托盘图标提升为「常驻显示」，返回是否找到了对应条目。</summary>
    public static bool PromoteSelf()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return false;

            using var root = Registry.CurrentUser.OpenSubKey(NotifyKey, writable: true);
            if (root is null) return false;

            bool touched = false;
            foreach (string sub in root.GetSubKeyNames())
            {
                using var item = root.OpenSubKey(sub, writable: true);
                if (item is null) continue;

                string? path = item.GetValue("ExecutablePath") as string;
                // 同名不同目录（release / dist / bin）都算自己：只要文件名一样
                if (string.IsNullOrEmpty(path) ||
                    !string.Equals(System.IO.Path.GetFileName(path), System.IO.Path.GetFileName(exe),
                                   StringComparison.OrdinalIgnoreCase))
                    continue;

                item.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                item.SetValue("IsHidden", 0, RegistryValueKind.DWord);
                touched = true;
            }
            LastError = touched ? "" : "没有找到本程序的图标条目（资源管理器还没登记）";
            return touched;
        }
        catch (Exception ex)
        {
            LastError = ex.GetType().Name + ": " + ex.Message;
            return false;   // 读不到就算了，不能因为托盘这点事让程序起不来
        }
    }

    /// <summary>
    /// 全局「总是显示所有托盘图标」（等价于在设置里把「^」折叠关掉）。
    /// </summary>
    /// <remarks>
    /// 写的是 <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\EnableAutoTray = 0</c>。
    /// 资源管理器只在自己启动时读这个值，所以改完要重启资源管理器或重新登录才生效 —— 这点必须告诉用户，
    /// 否则又是一次"设了没用"。
    /// </remarks>
    public static bool AlwaysShow
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(ExplorerKey);
                return k?.GetValue("EnableAutoTray") is int v && v == 0;
            }
            catch { return false; }
        }
        set
        {
            try
            {
                using var k = Registry.CurrentUser.CreateSubKey(ExplorerKey, writable: true);
                if (k is null) return;
                if (value) k.SetValue("EnableAutoTray", 0, RegistryValueKind.DWord);
                else k.DeleteValue("EnableAutoTray", throwOnMissingValue: false);
            }
            catch { /* 忽略 */ }
        }
    }
}
