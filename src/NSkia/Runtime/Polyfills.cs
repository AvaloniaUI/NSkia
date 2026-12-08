#if !NET9_0_OR_GREATER
namespace System.Runtime.CompilerServices;

/// <summary>Overload priority for C# 13 and later compilers; part of the BCL from .NET 9.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
internal sealed class OverloadResolutionPriorityAttribute(int priority) : Attribute
{
    public int Priority { get; } = priority;
}
#endif
