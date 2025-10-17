using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

using PCL.Core.IO;
using PCL.Core.Logging;
using PCL.Core.Utils.Exts;

namespace PCL.Core.Link.EasyTier;
// ReSharper disable InconsistentNaming, CompareOfFloatsByEqualityOperator

public enum ETConnectionType
{
    Local,
    P2P,
    Relay,
    Unknown
}

public class ETPlayerInfo
{
    #region 基础属性

    public required bool IsHost { get; init; }
    /// <summary>
    /// EasyTier 设置的原始主机名
    /// </summary>
    public required string Hostname { get; init; }
    /// <summary>
    /// 显示的用户名，依次可能为自定义用户名、NAID 用户名
    /// </summary>
    public string? Username { get; init; }
    /// <summary>
    /// Minecraft 用户名
    /// </summary>
    public string? McName { get; init; }
    /// <summary>
    /// 连接方式
    /// </summary>
    public ETConnectionType Cost { get; init; } = ETConnectionType.Unknown;
    /// <summary>
    /// 延迟 (ms)
    /// </summary>
    public double Ping { get; set; }
    /// <summary>
    /// 丢包率 (%)
    /// </summary>
    public double Loss { get; init; }
    /// <summary>
    /// NAT 类型
    /// </summary>
    public string? NatType { get; init; }
    /// <summary>
    /// 节点的 EasyTier 版本
    /// </summary>
    public string? ETVersion { get; init; }
    /// <summary>
    /// 节点 ID
    /// </summary>
    public string? NodeId { get; init; }
    /// <summary>
    /// 节点 IP 地址
    /// </summary>
    public string? Ipv4 { get; init; }
    /// <summary>
    /// 节点 CIDR
    /// </summary>
    public string? Cidr { get; init; }
    /// <summary>
    /// 隧道协议
    /// </summary>
    public string? TunnelProto { get; init; }
    /// <summary>
    /// 接收字节数
    /// </summary>
    public string? RxBytes { get; init; }
    /// <summary>
    /// 发送字节数
    /// </summary>
    public string? TxBytes { get; init; }

    #endregion

    #region 计算属性

    /// <summary>
    /// 是否为本地节点
    /// </summary>
    public bool IsLocal => Cost == ETConnectionType.Local;

    /// <summary>
    /// 是否为 P2P 连接
    /// </summary>
    public bool IsP2P => Cost == ETConnectionType.P2P;

    /// <summary>
    /// 是否为中继连接
    /// </summary>
    public bool IsRelay => Cost == ETConnectionType.Relay;

    /// <summary>
    /// 是否支持 UDP
    /// </summary>
    public bool SupportsUdp => TunnelProto?.Contains("udp", StringComparison.OrdinalIgnoreCase) ?? false;

    /// <summary>
    /// 是否支持 TCP
    /// </summary>
    public bool SupportsTcp => TunnelProto?.Contains("tcp", StringComparison.OrdinalIgnoreCase) ?? false;

    /// <summary>
    /// 是否支持 IPv6
    /// </summary>
    public bool SupportsIpv6 => TunnelProto?.Contains("tcp6", StringComparison.OrdinalIgnoreCase) ?? false;

    /// <summary>
    /// 连接质量评分 (1-3)
    /// </summary>
    public int ConnectionQuality
    {
        get
        {
            var quality = 3; // 默认最高分

            // NAT 评估
            if ((NatType?.ContainsF("OpenInternet", true) ?? false) || 
                (NatType?.ContainsF("NoPAT", true) ?? false) || 
                (NatType?.ContainsF("FullCone", true) ?? false))
            {
                // 最佳 NAT 类型，不扣分
            }
            else if ((NatType?.ContainsF("Restricted", true) ?? false) || 
                     (NatType?.ContainsF("PortRestricted", true) ?? false))
            {
                quality -= 1;
            }
            else
            {
                quality -= 2;
            }

            // 延迟评估
            if (Ping > 200)
            {
                quality -= 2;
            }
            else if (Ping > 100)
            {
                quality -= 1;
            }

            // 丢包评估
            if (Loss > 0)
            {
                quality -= 1;
            }

            // 确保在有效范围内
            return Math.Max(1, Math.Min(quality, 3));
        }
    }

    /// <summary>
    /// 获取显示名称
    /// </summary>
    public string DisplayName => Username ?? McName ?? Hostname;

    #endregion

    #region 帮助方法

    /// <summary>
    /// 获取连接类型的中文描述
    /// </summary>
    public string GetConnectionTypeDescription()
    {
        return Cost switch
        {
            ETConnectionType.Local => "本地",
            ETConnectionType.P2P => "点对点",
            ETConnectionType.Relay => "中继",
            _ => "未知"
        };
    }

    /// <summary>
    /// 获取详细信息描述
    /// </summary>
    public string GetDetailedDescription()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"节点 ID：{NodeId}");
        sb.AppendLine($"IP 地址：{Ipv4}");
        sb.AppendLine($"延迟：{Ping}ms");
        sb.AppendLine($"丢包率：{Loss}%");
        sb.AppendLine($"连接方式：{GetConnectionTypeDescription()}");
        sb.AppendLine($"NAT 类型：{NatType}");
        sb.AppendLine($"隧道协议：{TunnelProto}");
        sb.AppendLine($"接收：{RxBytes}");
        sb.AppendLine($"发送：{TxBytes}");
        sb.AppendLine($"EasyTier 版本：{ETVersion}");
        return sb.ToString();
    }

    /// <summary>
    /// 获取连接质量描述
    /// </summary>
    public string GetQualityDescription()
    {
        return ConnectionQuality switch
        {
            3 => "优秀",
            2 => "良好",
            1 => "一般",
            _ => "未知"
        };
    }

    #endregion
}

public static class ETInfoProvider
{
    public const string ETNetworkNamePrefix = "PCLCELobby";
    public const string ETNetworkSecretPrefix = "PCLCEETLOBBY2025";
    public const string ETVersion = "2.4.5";
    public static readonly string ETPath = Path.Combine(FileService.LocalDataPath, "EasyTier", ETVersion,
        "easytier-windows-" + (RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x86_64"));

    private static ETConnectionType _GetConnectionType(string cost)
    {
        if (IsContains("p2p")) return ETConnectionType.P2P;
        if (IsContains("relay")) return ETConnectionType.Relay;
        if (IsContains("local")) return ETConnectionType.Local;
        return ETConnectionType.Unknown;
        bool IsContains(string str) => cost.Contains(str, StringComparison.InvariantCultureIgnoreCase);
    }

    private static readonly Process _cliProcess = new() { 
        StartInfo = new ProcessStartInfo
        {
            FileName = $"{ETPath}\\easytier-cli.exe",
            WorkingDirectory = ETPath,
            Arguments= $"--rpc-portal 127.0.0.1:{ETController.ETRpcPort} -o json peer",
            ErrorDialog = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        },
        EnableRaisingEvents = true
    };

    /// <summary>
    /// 检查 EasyTier 状态，若状态正常则返回 0。
    /// </summary>
    /// <returns></returns>
    public static async Task<int> CheckETStatusAsync()
    {
        var retryCount = 0;
        var process = ETController.ETProcess;
        while (process == null && retryCount < 10)
        {
            await Task.Delay(1000);
            retryCount++;
        }
        if (process != null)
        {
            while (ETController.Status != ETState.Ready)
            {
                var info = GetPlayerList().Item1?[0];
                if (info == null)
                {
                    await Task.Delay(1000);
                    continue;
                }
                if (info.Ping != 1000) { ETController.Status = ETState.Ready; }
                await Task.Delay(1000);
            }
            return 0;
        }

        return 1;
    }

    /// <summary>
    /// 获取 EasyTier 网络的成员列表和本地信息，若获取失败则均返回 null。
    /// </summary>
    /// <returns>Tuple(玩家列表, 本地信息)</returns>
    public static Tuple<List<ETPlayerInfo>?, ETPlayerInfo?> GetPlayerList()
    {
        try
        {
            _cliProcess.StartInfo.Arguments = $"--rpc-portal 127.0.0.1:{ETController.ETRpcPort} -o json peer";
            _cliProcess.Start();
            _cliProcess.WaitForExit(180);

            var output = _cliProcess.StandardOutput.ReadToEnd() + _cliProcess.StandardError.ReadToEnd();
            if (!_cliProcess.HasExited)
            {
                LogWrapper.Warn("Link", "Cli 获取结果超时(180 ms)，程序状态可能异常！");
                LogWrapper.Warn("Link", "获取到 EasyTier Cli 信息: \r\n" + output);
            }

            var playerList = new List<ETPlayerInfo>();
            ETPlayerInfo? localInfo = null;
            if (JsonNode.Parse(output) is not JsonArray json)
                return new Tuple<List<ETPlayerInfo>?, ETPlayerInfo?>(null, null);
            foreach (var p in json)
            {
                var info = p.Deserialize<ETPeerInfo>();
                if (info == null) { continue; }
                if (info.Hostname.StartsWith("PublicServer")) { continue; } // 服务器
                var hostnameSplit = info.Hostname.Split('|');
                var playerInfo = new ETPlayerInfo
                {
                    IsHost = info.Hostname.StartsWith("H|") || info.Ipv4 == "10.144.144.1",
                    Hostname = info.Hostname,
                    Username = hostnameSplit.Length >= 2 ? hostnameSplit[1] : null,
                    McName = hostnameSplit.Length == 3 ? hostnameSplit[2] : null,
                    Cost = _GetConnectionType(info.Cost),
                    Ping = Math.Round(Convert.ToDouble(info.Ping != "-" ? info.Ping : "0")),
                    Loss = Math.Round(Convert.ToDouble(info.Loss != "-" ? info.Loss.Replace("%", "") : "0")),
                    NatType = info.NatType,
                    ETVersion = info.ETVersion,
                    Ipv4 = info.Ipv4,
                    Cidr = info.Cidr,
                    TunnelProto = info.TunnelProto,
                    RxBytes = info.RxBytes,
                    TxBytes = info.TxBytes,
                    NodeId = info.Id
                };
                    
                if (playerInfo.IsHost)
                {
                    playerList.Insert(0, playerInfo); // 主机信息放在列表首位
                }
                else
                {
                    playerList.Add(playerInfo);
                }
                if (playerInfo.Cost == ETConnectionType.Local)
                {
                    localInfo = playerInfo;
                }
            }
            return new Tuple<List<ETPlayerInfo>?, ETPlayerInfo?>(playerList, localInfo);
        }
        catch (Exception ex)
        {
            LogWrapper.Error(ex,"Link", "获取 EasyTier 网络成员列表失败");
            return new Tuple<List<ETPlayerInfo>?, ETPlayerInfo?>(null, null);
        }
    }
}
