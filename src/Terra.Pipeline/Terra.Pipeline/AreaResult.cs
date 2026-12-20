using Terra.Core;

namespace Terra.Pipeline;

public sealed class AreaResult
{
	public string Name { get; init; } = "";


	public AreaSpec Spec { get; init; }

	public PipelineResult Result { get; init; }
}
