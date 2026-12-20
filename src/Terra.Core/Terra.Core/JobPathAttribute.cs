using System;

namespace Terra.Core;

/// <summary>
/// Marks a property of the job (a text, a list of texts or a dictionary of texts) that names a file or a folder the program will read or write.
/// <c>terra serve --root</c> checks every marked property against the allowed folder; a guard test walks the types of the whole job and fails when a text
/// property is neither marked nor named in its list of properties that are not paths, so a new path cannot be forgotten.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class JobPathAttribute : Attribute
{
	/// <summary>True when the property may also hold a bare registry name (for example the name of a bundled height grid): a value with no folder part that is not a file is then not a path.</summary>
	public bool NameOrPath { get; set; }
}
