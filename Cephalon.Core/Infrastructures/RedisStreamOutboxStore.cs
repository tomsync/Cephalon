using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cephalon.Core.Infrastructures;

public sealed class RedisStreamOutboxStore : IOutboxStore
{
    private readonly IDatabase _db;
    private readonly RedisOutboxOptions _opt;
    private readonly string _stream;

    public RedisStreamOutboxStore(IConnectionMultiplexer mux, IOptions<RedisOutboxOptions> opt)
    {
        _db = mux.GetDatabase();
        _opt = opt.Value;
        _stream = _opt.KeyPrefix + _opt.StreamKey;
    }

    public async Task EnqueueAsync(IEnumerable<OutboxEnvelope> envelopes, CancellationToken ct)
    {
        foreach (var e in envelopes)
        {
            ct.ThrowIfCancellationRequested();

            await _db.StreamAddAsync(_stream, new NameValueEntry[]
            {
                new("id", e.Id.ToString()),
                new("occurredAt", e.OccurredAt.ToUnixTimeMilliseconds()),
                new("type", e.Type),
                new("payload", e.Payload),
                new("correlationId", e.CorrelationId ?? string.Empty),
                new("tenantId", e.TenantId ?? string.Empty)
            });
        }
    }

    public async Task<IReadOnlyList<OutboxEnvelope>> DequeueBatchAsync(int take, CancellationToken ct)
    {
        await EnsureGroupAsync();

        var msgs = await _db.StreamReadGroupAsync(
            _stream, _opt.ConsumerGroup, _opt.ConsumerName, ">", count: take);

        if (msgs.Length == 0)
            return Array.Empty<OutboxEnvelope>();

        var results = new List<OutboxEnvelope>(msgs.Length);

        foreach (var m in msgs)
        {
            ct.ThrowIfCancellationRequested();

            var idText = Get(m.Values, "id");
            var occurredText = Get(m.Values, "occurredAt");
            var type = Get(m.Values, "type");
            var payload = Get(m.Values, "payload");

            if (!Guid.TryParse(idText, out var id))
                continue;

            if (!long.TryParse(occurredText, out var occurredAt))
                continue;

            results.Add(new OutboxEnvelope(
                Id: id,
                OccurredAt: DateTimeOffset.FromUnixTimeMilliseconds(occurredAt),
                Type: type,
                Payload: payload,
                CorrelationId: NullIfEmpty(Get(m.Values, "correlationId")),
                TenantId: NullIfEmpty(Get(m.Values, "tenantId")),
                StorageKey: m.Id // ใช้ ack
            ));
        }

        return results;

        static string Get(NameValueEntry[] values, string key)
        {
            for (var i = 0; i < values.Length; i++)
            {
                if (values[i].Name == key)
                    return values[i].Value;
            }

            return string.Empty;
        }

        static string? NullIfEmpty(string s) => string.IsNullOrEmpty(s) ? null : s;
    }

    public async Task MarkProcessedAsync(IEnumerable<OutboxEnvelope> processed, CancellationToken ct)
    {
        await EnsureGroupAsync();

        var entryIds = processed
            .Select(x => x.StorageKey)
            .Where(x => !string.IsNullOrEmpty(x))
            .Select(x => (RedisValue)x!)
            .ToArray();

        if (entryIds.Length == 0)
            return;

        await _db.StreamAcknowledgeAsync(_stream, _opt.ConsumerGroup, entryIds);
    }

    public Task MarkFailedAsync(OutboxEnvelope failed, string error, CancellationToken ct)
        => Task.CompletedTask; // streams จะจัดการ retry ผ่าน pending ได้

    private async Task EnsureGroupAsync()
    {
        try { await _db.StreamCreateConsumerGroupAsync(_stream, _opt.ConsumerGroup, "$", true); }
        catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP")) { }
    }
}