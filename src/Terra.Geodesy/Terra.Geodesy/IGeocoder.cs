using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Geodesy;

public interface IGeocoder
{
	Task<IReadOnlyList<GeoPlace>> SearchAsync(string query, CancellationToken ct = default(CancellationToken));
}
