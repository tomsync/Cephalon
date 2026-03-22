using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Contracts;

public sealed class RedisOutboxOptions
{
    public string StreamKey { get; set; } = "outbox:stream";
    public string ConsumerGroup { get; set; } = "outbox-group";
    public string ConsumerName { get; set; } = Environment.MachineName;
    public bool AppendInstanceIdToConsumerName { get; set; } = true;
    public string KeyPrefix { get; set; } = "";
}
