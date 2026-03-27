using System.Text.Json.Serialization;

namespace deskOTP.Models;

public sealed class OtpEntry
{
    [JsonPropertyName("secret")]
    public string Secret { get; set; } = "";

    [JsonPropertyName("issuer")]
    public string Issuer { get; set; } = "";

    [JsonPropertyName("label")]
    public string Label { get; set; } = "";

    [JsonPropertyName("digits")]
    public int Digits { get; set; } = 6;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "TOTP";

    [JsonPropertyName("algorithm")]
    public string Algorithm { get; set; } = "SHA1";

    [JsonPropertyName("period")]
    public int Period { get; set; } = 30;

    [JsonPropertyName("counter")]
    public long Counter { get; set; }

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = [];

    [JsonPropertyName("thumbnail")]
    public string Thumbnail { get; set; } = "Default";

    [JsonPropertyName("last_used")]
    public long LastUsed { get; set; }

    [JsonPropertyName("used_frequency")]
    public int UsedFrequency { get; set; }
}
