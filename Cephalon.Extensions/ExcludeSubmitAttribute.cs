namespace Cephalon.Extensions;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter, Inherited = true)]
public sealed class ExcludeSubmitAttribute : Attribute
{
}
