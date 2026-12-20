using System.Collections.Generic;

namespace Terra.Core;

public sealed record ReportTable(string Title, string Caption, IReadOnlyList<string> Header, IReadOnlyList<IReadOnlyList<string>> Rows);
