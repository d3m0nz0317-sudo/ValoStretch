using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace ValoStretchHelper
{
    public class MonitorDeviceInfo
    {
        public string InstanceId { get; set; }
        public string FriendlyName { get; set; }
        public string Status { get; set; }
        public bool IsPrimary { get; set; }

        public bool IsEnabled
        {
            get
            {
                return string.Equals(Status, "Started", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(Status, "OK", StringComparison.OrdinalIgnoreCase);
            }
        }

        public string ShortLabel
        {
            get
            {
                string tag = IsPrimary ? I18n.T("[主屏]", "[Primary]") : I18n.T("[副屏]", "[Secondary]");
                string state = IsEnabled ? I18n.T("已启用", "Enabled") : I18n.T("已禁用", "Disabled");
                return string.Format("{0} {1} · {2}", tag, FriendlyName, state);
            }
        }
    }

    /// <summary>
    /// 结合 Win32 EnumDisplayDevicesW（提取主屏完整硬件实例 ID）与 Windows 官方 pnputil.exe，
    /// 过滤历史已断开的幽灵显示器并精确区分同型号双屏中的物理主屏，彻底防禁错屏。
    /// </summary>
    public static class MonitorDeviceHelper
    {
        private const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x00000004;
        private const int EDD_GET_DEVICE_INTERFACE_NAME = 0x00000001;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        private struct PrimaryMonitorIdentity
        {
            public string FullInstanceId;
            public string ModelToken;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        /// <summary>
        /// 获取当前 Windows 主显示器绑定的完整实例 ID（如 DISPLAY\HKM0000\5&amp;2213cf67&amp;5&amp;UID4356）及型号前缀，
        /// 即使双屏使用两台完全同型号的显示器，也能精准识别真正的主屏。
        /// </summary>
        private static PrimaryMonitorIdentity GetPrimaryMonitorIdentity()
        {
            var identity = new PrimaryMonitorIdentity();
            try
            {
                DISPLAY_DEVICE adapter = new DISPLAY_DEVICE();
                adapter.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));

                for (uint i = 0; EnumDisplayDevices(null, i, ref adapter, 0); i++)
                {
                    if ((adapter.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0)
                    {
                        DISPLAY_DEVICE mon = new DISPLAY_DEVICE();
                        mon.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                        if (EnumDisplayDevices(adapter.DeviceName, 0, ref mon, EDD_GET_DEVICE_INTERFACE_NAME))
                        {
                            // 典型格式: \\?\DISPLAY#HKM0000#5&2213cf67&5&UID4356#{e6f07b5f-...}
                            string id = mon.DeviceID ?? "";
                            Match fullMatch = Regex.Match(id, @"DISPLAY#([^#\\]+)#([^#\\]+)", RegexOptions.IgnoreCase);
                            if (fullMatch.Success)
                            {
                                identity.ModelToken = fullMatch.Groups[1].Value;
                                identity.FullInstanceId = "DISPLAY\\" + fullMatch.Groups[1].Value + "\\" + fullMatch.Groups[2].Value;
                                return identity;
                            }
                        }

                        mon = new DISPLAY_DEVICE();
                        mon.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                        if (EnumDisplayDevices(adapter.DeviceName, 0, ref mon, 0))
                        {
                            string id = mon.DeviceID ?? "";
                            Match m = Regex.Match(id, @"(?:DISPLAY|MONITOR)[#\\]([^#\\]+)", RegexOptions.IgnoreCase);
                            if (m.Success) identity.ModelToken = m.Groups[1].Value;
                        }
                        break;
                    }
                }
            }
            catch { }
            return identity;
        }

        public static List<MonitorDeviceInfo> QueryMonitors()
        {
            var list = new List<MonitorDeviceInfo>();
            var primary = GetPrimaryMonitorIdentity();

            // 优先使用 /connected 剔除曾经接过但已拔掉的离线幽灵监视器（同时保留当前在线但已手动 Disabled 的设备）；
            // 若旧系统不支持 /connected，则自动回退并由状态字段过滤 Disconnected / 已断开。
            string output = RunPnputilEnum("/enum-devices /class Monitor /connected");
            if (string.IsNullOrWhiteSpace(output))
            {
                output = RunPnputilEnum("/enum-devices /class Monitor");
            }
            if (string.IsNullOrWhiteSpace(output)) return list;

            string[] blocks = Regex.Split(output, @"\r?\n\r?\n+");
            foreach (string block in blocks)
            {
                string instanceId = null;
                string desc = null;
                string status = null;

                foreach (string rawLine in block.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int colon = rawLine.IndexOf(':');
                    if (colon <= 0) continue;
                    string left = rawLine.Substring(0, colon).Trim();
                    string right = rawLine.Substring(colon + 1).Trim();

                    if (left.IndexOf("Instance ID", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        left.Contains("实例 ID"))
                        instanceId = right;
                    else if (left.IndexOf("Device Description", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             left.Contains("设备描述"))
                        desc = right;
                    else if (left.IndexOf("Status", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             left.Contains("状态"))
                        status = right;
                }

                if (string.IsNullOrEmpty(instanceId) ||
                    !instanceId.StartsWith("DISPLAY\\", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // 跳过已断开连接的历史幽灵设备，避免单屏用户误弹多屏菜单
                if (!string.IsNullOrEmpty(status) &&
                    (status.IndexOf("Disconnected", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     status.Contains("已断开")))
                {
                    continue;
                }

                string normStatus = "Unknown";
                if (!string.IsNullOrEmpty(status))
                {
                    if (status.IndexOf("Started", StringComparison.OrdinalIgnoreCase) >= 0 || status.Contains("已启动"))
                        normStatus = "Started";
                    else if (status.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) >= 0 || status.Contains("已禁用"))
                        normStatus = "Disabled";
                    else
                        normStatus = status;
                }

                bool exactPrimary = !string.IsNullOrEmpty(primary.FullInstanceId) &&
                                    string.Equals(instanceId, primary.FullInstanceId, StringComparison.OrdinalIgnoreCase);

                list.Add(new MonitorDeviceInfo
                {
                    InstanceId = instanceId,
                    FriendlyName = string.IsNullOrEmpty(desc) ? "Generic PnP Monitor" : desc,
                    Status = normStatus,
                    IsPrimary = exactPrimary
                });
            }

            if (list.Count == 1)
            {
                list[0].IsPrimary = true;
            }
            else if (list.Count > 1)
            {
                bool hasExactPrimary = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].IsPrimary) { hasExactPrimary = true; break; }
                }

                // 若接口未匹配到完整实例 ID，按型号前缀仅标记首台匹配项为主屏，避免同型号双屏重复标注
                if (!hasExactPrimary && !string.IsNullOrEmpty(primary.ModelToken))
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i].InstanceId.IndexOf("\\" + primary.ModelToken + "\\", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            list[i].IsPrimary = true;
                            break;
                        }
                    }
                }

                list.Sort((a, b) =>
                {
                    int p = b.IsPrimary.CompareTo(a.IsPrimary);
                    if (p != 0) return p;
                    return b.IsEnabled.CompareTo(a.IsEnabled);
                });
            }

            return list;
        }

        private static string RunPnputilEnum(string args)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "pnputil.exe",
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.Default
                };

                using (var proc = Process.Start(psi))
                {
                    if (proc == null) return null;
                    string output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(4000);
                    return proc.ExitCode == 0 ? output : null;
                }
            }
            catch
            {
                return null;
            }
        }

        private static bool IsRunningAsAdministrator()
        {
            try
            {
                using (var identity = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    var principal = new System.Security.Principal.WindowsPrincipal(identity);
                    return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        public static bool SetMonitorEnabled(string instanceId, bool enable, out string message)
        {
            message = null;
            if (string.IsNullOrWhiteSpace(instanceId) || !instanceId.StartsWith("DISPLAY\\", StringComparison.OrdinalIgnoreCase))
            {
                message = I18n.T("无效的监视器设备 ID", "Invalid monitor device ID");
                return false;
            }

            string verbArg = enable ? "/enable-device" : "/disable-device";
            try
            {
                bool alreadyAdmin = IsRunningAsAdministrator();
                var psi = alreadyAdmin
                    ? new ProcessStartInfo
                    {
                        FileName = "pnputil.exe",
                        Arguments = string.Format("{0} \"{1}\"", verbArg, instanceId),
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                    : new ProcessStartInfo
                    {
                        FileName = "pnputil.exe",
                        Arguments = string.Format("{0} \"{1}\"", verbArg, instanceId),
                        UseShellExecute = true,
                        Verb = "runas",
                        WindowStyle = ProcessWindowStyle.Hidden
                    };

                using (var proc = Process.Start(psi))
                {
                    if (proc == null)
                    {
                        message = I18n.T("未能启动 pnputil.exe", "Failed to launch pnputil.exe");
                        return false;
                    }
                    proc.WaitForExit(10000);
                    if (proc.ExitCode == 0)
                    {
                        message = enable ? I18n.T("已启用监视器", "Monitor enabled") : I18n.T("已禁用监视器", "Monitor disabled");
                        return true;
                    }
                    message = string.Format(I18n.T("操作失败 (错误码 {0})", "Operation failed (code {0})"), proc.ExitCode);
                    return false;
                }
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                message = ex.NativeErrorCode == 1223
                    ? I18n.T("已取消权限授权", "Elevation cancelled")
                    : (I18n.T("执行失败：", "Execution failed: ") + ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                message = "执行失败：" + ex.Message;
                return false;
            }
        }
    }
}
