using Cephalon.Core.Infrastructures;
using Cephalon.Extensions.Behaviors;
using FluentAssertions;
using System.Data;

namespace Cephalon.Tests.Infrastructures;

public class MessageTransactionSettingsResolverTests
{
    [Fact]
    public void Resolve_ShouldEnableWriteTransaction_ForAttributeOnlyTransactionalCommand()
    {
        var resolver = new MessageTransactionSettingsResolver();

        var settings = resolver.Resolve(new TransactionalCommand());

        settings.IsTransactional.Should().BeTrue();
        settings.IsolationLevel.Should().Be(IsolationLevel.Serializable);
        settings.UseOutbox.Should().BeTrue();
    }

    [Fact]
    public void Resolve_ShouldSkipWriteTransaction_ForQueryMessage()
    {
        var resolver = new MessageTransactionSettingsResolver();

        var settings = resolver.Resolve(new ReadOnlyQuery());

        settings.IsTransactional.Should().BeFalse();
        settings.UseOutbox.Should().BeFalse();
    }

    [Fact]
    public void Resolve_ShouldRespectInstanceSettings_AfterMetadataIsCached()
    {
        var resolver = new MessageTransactionSettingsResolver();

        var first = resolver.Resolve(new RuntimeTransactionalMessage(IsolationLevel.Serializable, true));
        var second = resolver.Resolve(new RuntimeTransactionalMessage(IsolationLevel.RepeatableRead, false));

        first.IsTransactional.Should().BeTrue();
        first.IsolationLevel.Should().Be(IsolationLevel.Serializable);
        first.UseOutbox.Should().BeTrue();

        second.IsTransactional.Should().BeTrue();
        second.IsolationLevel.Should().Be(IsolationLevel.RepeatableRead);
        second.UseOutbox.Should().BeFalse();
    }

    [Fact]
    public void Resolve_ShouldUseSerializableDefaults_ForRuntimeTransactionalMessage_WhenNotOverridden()
    {
        var resolver = new MessageTransactionSettingsResolver();

        var settings = resolver.Resolve(new DefaultRuntimeTransactionalMessage());

        settings.IsTransactional.Should().BeTrue();
        settings.IsolationLevel.Should().Be(IsolationLevel.Serializable);
        settings.UseOutbox.Should().BeFalse();
    }

    private sealed class RuntimeTransactionalMessage(IsolationLevel isolationLevel, bool useOutbox) : Cephalon.Core.Interfaces.ITransactional
    {
        public IsolationLevel IsolationLevel { get; } = isolationLevel;
        public bool UseOutbox { get; } = useOutbox;
    }

    private sealed class DefaultRuntimeTransactionalMessage : Cephalon.Core.Interfaces.ITransactional;

    [Transactional(UseOutbox = true)]
    private sealed class TransactionalCommand;

    private sealed class ReadOnlyQuery;
}
