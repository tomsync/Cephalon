using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Contracts;

public sealed record OutboxEnvelope(
    Guid Id,
    DateTimeOffset OccurredAt,
    string Type,
    string Payload,
    string? CorrelationId = null,
    string? TenantId = null,
    string? StorageKey = null // ใช้กับ Redis Streams ack
);