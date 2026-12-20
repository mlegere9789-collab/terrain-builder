using System.Collections.Generic;
using Terra.Core;
using Terra.IO.Download;

namespace Terra.Pipeline;

public sealed class ImageryOutcome
{
	public ImageryResult Result { get; init; }

	public List<JobImage> Images { get; } = new List<JobImage>();

}
