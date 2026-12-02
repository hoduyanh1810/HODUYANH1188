namespace MvcMovie.Services;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class DynamicPermissionExemptAttribute : Attribute
{
}
