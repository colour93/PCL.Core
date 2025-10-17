using System.Text.Json.Serialization;

namespace PCL.Core.Link.EasyTier;

// ReSharper disable InconsistentNaming
public record ETPeerInfo
{
    [JsonPropertyName("hostname")] public required string Hostname { get; init; }
    [JsonPropertyName("ipv4")] public required string Ipv4 { get; init; }
    [JsonPropertyName("cost")] public required string Cost { get; init; }
    [JsonPropertyName("lat_ms")] public required string Ping { get; init; }
    [JsonPropertyName("loss_rate")] public required string Loss { get; init; }
    [JsonPropertyName("nat_type")] public required string NatType { get; init; }
    [JsonPropertyName("version")] public required string ETVersion { get; init; }
    [JsonPropertyName("tunnel_proto")] public required string TunnelProto { get; init; }
    [JsonPropertyName("rx_bytes")] public required string RxBytes { get; init; }
    [JsonPropertyName("tx_bytes")] public required string TxBytes { get; init; }
    [JsonPropertyName("cidr")] public required string Cidr { get; init; }
    [JsonPropertyName("id")] public required string Id { get; init; }
}
