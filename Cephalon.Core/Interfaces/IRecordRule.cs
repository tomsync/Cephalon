using System;
using System.Linq.Expressions;

namespace Cephalon.Core.Interfaces;

public interface IRecordRule
{
    Type EntityType { get; }
    LambdaExpression BuildFilter(IAbacContext context);
}