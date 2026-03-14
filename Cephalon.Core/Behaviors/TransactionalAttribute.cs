using System;
using System.Collections.Generic;
using System.Data;
using System.Text;

namespace Cephalon.Core.Behaviors;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = true)]
public sealed class TransactionalAttribute : Attribute
{
    public IsolationLevel IsolationLevel { get; init; } = IsolationLevel.ReadCommitted;
    public bool UseOutbox { get; init; } = false; // force ให้เก็บทุก event ลง outbox
}