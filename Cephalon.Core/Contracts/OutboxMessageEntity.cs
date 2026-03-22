using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Contracts;

[ExcludeRecordHistory]
public class OutboxMessageEntity
{
    public Guid Id { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string Type { get; set; } = default!;
    public string Payload { get; set; } = default!;
    public string? CorrelationId { get; set; }
    public string? TenantId { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public string? Error { get; set; }
}
