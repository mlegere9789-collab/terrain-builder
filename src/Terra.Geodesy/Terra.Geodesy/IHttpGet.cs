using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Geodesy;

public interface IHttpGet
{
	Task<HttpResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, CancellationToken ct);
}
