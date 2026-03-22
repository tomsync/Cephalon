using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Extensions.Behaviors;
using System.Collections.Concurrent;
using System.Data;

namespace Cephalon.Core.Infrastructures;

public sealed class MessageTransactionSettingsResolver : IMessageTransactionSettingsResolver
{
    private static readonly MessageTransactionSettings _defaultSettings = new(false, IsolationLevel.ReadCommitted, false);
    private static readonly ConcurrentDictionary<Type, CachedResolverMetadata> _metadataCache = new();

    public MessageTransactionSettings Resolve(object message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var messageType = message.GetType();
        var metadata = _metadataCache.GetOrAdd(messageType, static type =>
        {
            var attribute = type.GetCustomAttributes(typeof(TransactionalAttribute), true)
                .OfType<TransactionalAttribute>()
                .FirstOrDefault();

            return new CachedResolverMetadata(attribute, typeof(ITransactional).IsAssignableFrom(type));
        });

        if (metadata.Attribute is null && !metadata.ImplementsTransactional)
            return _defaultSettings;

        if (metadata.Attribute is not null)
            return new MessageTransactionSettings(true, metadata.Attribute.IsolationLevel, metadata.Attribute.UseOutbox);

        var transactional = (ITransactional?)message;
        if (transactional is null)
            return _defaultSettings;

        var isolationLevel = transactional.IsolationLevel;
        var useOutbox = transactional.UseOutbox;

        return new MessageTransactionSettings(true, isolationLevel, useOutbox);
    }

    private readonly record struct CachedResolverMetadata(TransactionalAttribute? Attribute, bool ImplementsTransactional);
}
