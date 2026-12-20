using System.Collections.Generic;

namespace Terra.Core;

public sealed record OriginResult(ModelTransform Transform, IReadOnlyList<Msg> Messages, string Description);
