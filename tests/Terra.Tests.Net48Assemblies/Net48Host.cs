using System;
using System.Reflection;
using System.Runtime.CompilerServices;
#pragma warning disable CS0436
using System.Runtime.Loader;

namespace System.Runtime.CompilerServices
{
	// the libraries carry their own (internal, visible to this assembly) copy of the attribute through Polyfill; a local one avoids the ambiguity
	[AttributeUsage(AttributeTargets.Method, Inherited = false)]
	internal sealed class ModuleInitializerAttribute : Attribute
	{
	}
}

namespace Terra.Tests.Net48Host
{

/// <summary>
/// The net48 builds of the libraries were compiled against the NuGet packages that .NET Framework needs (System.Text.Json 8.0.0.5, System.Memory, ...).
/// On the .NET 8 host the same types live in the shared framework under a lower assembly version, and the binder refuses a reference to a higher one.
/// This hook hands such requests to the framework's own assembly (same types, same behaviour), so the net48 libraries run unchanged.
/// </summary>
internal static class HostBinding
{
	[ModuleInitializer]
	internal static void Install()
	{
		AssemblyLoadContext.Default.Resolving += OnResolving;
	}

	private static Assembly OnResolving(AssemblyLoadContext context, AssemblyName name)
	{
		switch (name.Name)
		{
			case "System.Text.Json":
				return typeof(System.Text.Json.JsonDocument).Assembly;
			case "System.Memory":
				return typeof(System.Span<byte>).Assembly.GetName().Name == "System.Memory" ? typeof(System.Span<byte>).Assembly : Assembly.Load("System.Memory");
			case "System.Buffers":
				return Assembly.Load("System.Buffers");
			case "System.Numerics.Vectors":
				return Assembly.Load("System.Numerics.Vectors");
			case "System.Runtime.CompilerServices.Unsafe":
				return Assembly.Load("System.Runtime.CompilerServices.Unsafe");
			case "System.Text.Encodings.Web":
				return typeof(System.Text.Encodings.Web.JavaScriptEncoder).Assembly;
			case "System.Threading.Tasks.Extensions":
				return Assembly.Load("System.Threading.Tasks.Extensions");
			case "System.ValueTuple":
				return Assembly.Load("System.ValueTuple");
			case "Microsoft.Bcl.AsyncInterfaces":
				return Assembly.Load("System.Runtime");
			default:
				return null;
		}
	}
}
}
