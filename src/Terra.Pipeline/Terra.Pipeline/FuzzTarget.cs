using System;

namespace Terra.Pipeline;

public sealed record FuzzTarget(string Name, string Extension, Action<string> Read, string[] SeedExtensions);
