using System.Data;

namespace Cephalon.Extensions.Behaviors;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = true)]
public sealed class TransactionalAttribute : Attribute
{
    public IsolationLevel IsolationLevel { get; init; } = IsolationLevel.Serializable;
    public bool UseOutbox { get; init; } = false;
}
