using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System.Collections.Concurrent;

namespace Cephalon.Core.Infrastructures;

public sealed class RedisStreamOutboxStore : IOutboxStore
{
    private static readonly ConcurrentDictionary<string, byte> _knownConsumerGroups = new(StringComparer.Ordinal);
    private readonly IDatabase _db;
    private readonly RedisOutboxOptions _opt;
    private readonly string _consumerName;
    private readonly string _stream;

    public RedisStreamOutboxStore(
        IConnectionMultiplexer mux,
        IOptions<RedisOutboxOptions> opt,
        IApplicationInstance applicationInstance)
    {
        _db = mux.GetDatabase();
        _opt = opt.Value;
        _stream = _opt.KeyPrefix + _opt.StreamKey;
        _consumerName = ResolveConsumerName(_opt, applicationInstance);
    }

    public OutboxCommitMode CommitMode => OutboxCommitMode.AfterWriteCommit;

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

        var messages = await _db.StreamReadGroupAsync(_stream, _opt.ConsumerGroup, _consumerName, ">", count: take);
        if (messages.Length == 0)
            return Array.Empty<OutboxEnvelope>();

        var results = new List<OutboxEnvelope>(messages.Length);
        foreach (var message in messages)
        {
            ct.ThrowIfCancellationRequested();

            var idText = Get(message.Values, "id");
            var occurredText = Get(message.Values, "occurredAt");
            if (!Guid.TryParse(idText, out var id) || !long.TryParse(occurredText, out var occurredAt))
                continue;

            results.Add(new OutboxEnvelope(
                Id: id,
                OccurredAt: DateTimeOffset.FromUnixTimeMilliseconds(occurredAt),
                Type: Get(message.Values, "type"),
                Payload: Get(message.Values, "payload"),
                CorrelationId: NullIfEmpty(Get(message.Values, "correlationId")),
                TenantId: NullIfEmpty(Get(message.Values, "tenantId")),
                StorageKey: message.Id));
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

        static string? NullIfEmpty(string value)
            => string.IsNullOrEmpty(value) ? null : value;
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

    public Task MarkFailedAsync(IEnumerable<OutboxFailure> failed, CancellationToken ct)
        => Task.CompletedTask;

    private async Task EnsureGroupAsync()
    {
        var cacheKey = _stream + "|" + _opt.ConsumerGroup;
        if (_knownConsumerGroups.ContainsKey(cacheKey))
            return;

        try
        {
            await _db.StreamCreateConsumerGroupAsync(_stream, _opt.ConsumerGroup, "$", true);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP"))
        {
        }

        _knownConsumerGroups.TryAdd(cacheKey, 0);
    }

    private static string ResolveConsumerName(RedisOutboxOptions options, IApplicationInstance applicationInstance)
    {
        var configuredName = string.IsNullOrWhiteSpace(options.ConsumerName)
            ? applicationInstance.ApplicationName
            : options.ConsumerName;

        var resolvedName = configuredName
            .Replace("{instance_id}", applicationInstance.InstanceId, StringComparison.OrdinalIgnoreCase)
            .Replace("{app_name}", applicationInstance.ApplicationName, StringComparison.OrdinalIgnoreCase);

        if (!options.AppendInstanceIdToConsumerName || resolvedName.Contains(applicationInstance.InstanceId, StringComparison.OrdinalIgnoreCase))
            return resolvedName;

        return $"{resolvedName}:{applicationInstance.InstanceId}";
    }
}
