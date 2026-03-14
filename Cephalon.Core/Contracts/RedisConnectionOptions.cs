using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Contracts;

public sealed class RedisConnectionOptions
{
    public string? ConnectionString { get; set; }         // ใช้ได้กับ Azure/Upstash ง่ายสุด
    public string[] Endpoints { get; set; } = Array.Empty<string>(); // multi endpoints (ElastiCache/cluster)
    public bool Ssl { get; set; } = false;
    public string? User { get; set; }
    public string? Password { get; set; }
    public int ConnectTimeoutMs { get; set; } = 5000;
    public int SyncTimeoutMs { get; set; } = 5000;
    public int ConnectRetry { get; set; } = 3;
    public bool AbortOnConnectFail { get; set; } = false;
    public string KeyPrefix { get; set; } = "";
}