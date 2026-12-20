using System.Collections.Generic;

namespace Terra.Plugin;

public sealed record SelfTestReport(List<string> Lines, bool Passed);
