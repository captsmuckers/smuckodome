// netstandard2.1 lacks this type; C# 9 `init` accessors and `record` types need it. Unity and dotnet both pick it up.
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}
