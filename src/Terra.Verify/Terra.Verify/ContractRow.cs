using System.Collections.Generic;

namespace Terra.Verify;

public sealed record ContractRow(string Id, string Guarantee, string MeasuredBy, string Tolerance, string Status, string Evidence, IReadOnlyList<Metric> Numbers);
