using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Interfaces;

public interface IOutboxTypeMap
{
    bool TryResolve(string typeName, out Type type);
}