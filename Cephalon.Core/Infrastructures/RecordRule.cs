using Cephalon.Core.Interfaces;
using System;
using System.Linq.Expressions;

namespace Cephalon.Core.Infrastructures;

public abstract class RecordRule<T> : IRecordRule
{
    public Type EntityType => typeof(T);

    public abstract Expression<Func<T, bool>> BuildFilter(IAbacContext context);

    LambdaExpression IRecordRule.BuildFilter(IAbacContext context) => BuildFilter(context);
}